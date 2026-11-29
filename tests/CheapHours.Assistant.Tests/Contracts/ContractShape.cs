using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using CheapHours.Assistant.Api;

namespace CheapHours.Assistant.Tests.Contracts;

/// <summary>
/// Compares a record with its contract schema: JSON member names both ways for required members, nullability,
/// optional members and compatible JSON types.
/// </summary>
internal static class ContractShape
{
    private static readonly NullabilityInfoContext Nullability = new();

    public static string SchemaName(Type type)
    {
        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Page<>))
        {
            return "PageOf" + SchemaName(type.GetGenericArguments()[0]);
        }

        return type.GetCustomAttribute<ContractSchemaAttribute>()?.Name ?? type.Name;
    }

    /// <summary>One message per mismatch, each naming the type, the schema and the member.</summary>
    public static IReadOnlyList<string> Problems(Type type, OpenApiContract contract)
    {
        var schemaName = SchemaName(type);
        var where = $"{TypeName(type)} ({schemaName})";
        if (!contract.TryGetSchema(schemaName, out var schema))
        {
            return [$"{where}: the contract has no schema '{schemaName}'."];
        }

        var contractMembers = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        if (schema.TryGetProperty("properties", out var properties))
        {
            foreach (var property in properties.EnumerateObject())
            {
                contractMembers[property.Name] = property.Value;
            }
        }

        var required = new HashSet<string>(StringComparer.Ordinal);
        if (schema.TryGetProperty("required", out var requiredNames))
        {
            required.UnionWith(requiredNames.EnumerateArray().Select(r => r.GetString()!));
        }

        var members = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .ToDictionary(JsonName, p => p, StringComparer.Ordinal);
        var parameters = type.GetConstructors().MaxBy(c => c.GetParameters().Length)?.GetParameters() ?? [];
        var problems = new List<string>();

        foreach (var (name, property) in members)
        {
            if (!contractMembers.TryGetValue(name, out var memberSchema))
            {
                problems.Add($"{where}: member '{name}' is not in the contract, which has {string.Join(", ", contractMembers.Keys.Select(k => $"'{k}'"))}.");
                continue;
            }

            var contractNullable = AllowsNull(memberSchema);
            var clrNullable = IsNullable(property);
            if (contractNullable && !clrNullable)
            {
                problems.Add($"{where}: member '{name}' may be null in the contract but is not nullable.");
            }
            else if (clrNullable && !contractNullable && required.Contains(name))
            {
                problems.Add($"{where}: member '{name}' is nullable but the contract requires it and never sends null.");
            }

            var parameter = parameters.FirstOrDefault(p => string.Equals(p.Name, property.Name, StringComparison.Ordinal));
            if (!required.Contains(name) && parameter is { HasDefaultValue: false })
            {
                problems.Add($"{where}: member '{name}' is optional in the contract but required by the constructor.");
            }

            if (TypeMismatch(property.PropertyType, memberSchema) is { } mismatch)
            {
                problems.Add($"{where}: member '{name}' {mismatch}");
            }
        }

        problems.AddRange(required
            .Where(r => !members.ContainsKey(r))
            .Select(r => $"{where}: required member '{r}' is missing."));
        return problems;
    }

    /// <summary>Contract enum values against the enum's members; <c>Unknown</c> is the client's own.</summary>
    public static IReadOnlyList<string> EnumProblems(Type enumType, OpenApiContract contract)
    {
        var schemaName = SchemaName(enumType);
        if (!contract.TryGetSchema(schemaName, out var schema) || !schema.TryGetProperty("enum", out var values))
        {
            return [$"{enumType.Name}: the contract has no enum schema '{schemaName}'."];
        }

        var documented = values.EnumerateArray().Select(v => v.GetString()!).ToHashSet(StringComparer.Ordinal);
        var members = Enum.GetNames(enumType).ToHashSet(StringComparer.Ordinal);
        return documented.Where(v => !members.Contains(v)).Select(v => $"{enumType.Name} ({schemaName}): no member for '{v}'.")
            .Concat(members.Where(m => m != "Unknown" && !documented.Contains(m)).Select(m => $"{enumType.Name} ({schemaName}): '{m}' is not in the contract."))
            .ToList();
    }

    private static string JsonName(PropertyInfo property) =>
        property.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name ?? JsonNamingPolicy.CamelCase.ConvertName(property.Name);

    private static bool IsNullable(PropertyInfo property) =>
        property.PropertyType.IsValueType
            ? Nullable.GetUnderlyingType(property.PropertyType) is not null
            : Nullability.Create(property).ReadState == NullabilityState.Nullable;

    private static bool IsNullType(JsonElement schema) =>
        schema.TryGetProperty("type", out var type) && type.ValueKind == JsonValueKind.String && type.GetString() == "null";

    private static bool AllowsNull(JsonElement schema) =>
        (schema.TryGetProperty("type", out var type) && type.ValueKind == JsonValueKind.Array
            && type.EnumerateArray().Any(t => t.GetString() == "null"))
        || (schema.TryGetProperty("oneOf", out var oneOf) && oneOf.EnumerateArray().Any(IsNullType));

    private static string? TypeMismatch(Type clr, JsonElement schema)
    {
        clr = Nullable.GetUnderlyingType(clr) ?? clr;

        if (schema.TryGetProperty("oneOf", out var oneOf))
        {
            schema = oneOf.EnumerateArray().Single(o => !IsNullType(o));
        }

        if (schema.TryGetProperty("$ref", out var reference))
        {
            var target = reference.GetString()!.Split('/')[^1];
            return SchemaName(clr) == target ? null : $"is {TypeName(clr)} but the contract refers to '{target}'.";
        }

        string? jsonType = null;
        if (schema.TryGetProperty("type", out var type))
        {
            jsonType = type.ValueKind == JsonValueKind.Array
                ? type.EnumerateArray().Select(t => t.GetString()).First(t => t != "null")
                : type.GetString();
        }

        var format = schema.TryGetProperty("format", out var f) ? f.GetString() : null;
        var compatible = jsonType switch
        {
            "integer" => format == "int64" ? clr == typeof(long) : clr == typeof(int),
            "number" => clr == typeof(decimal) || clr == typeof(double),
            "boolean" => clr == typeof(bool),
            "string" => format == "date-time" ? clr == typeof(DateTimeOffset) : clr == typeof(string),
            "array" => IsGeneric(clr, typeof(IReadOnlyList<>))
                && TypeMismatch(clr.GetGenericArguments()[0], schema.GetProperty("items")) is null,
            "object" when schema.TryGetProperty("additionalProperties", out var values) => IsGeneric(clr, typeof(IReadOnlyDictionary<,>))
                && clr.GetGenericArguments()[0] == typeof(string)
                && TypeMismatch(clr.GetGenericArguments()[1], values) is null,
            _ => false,
        };
        return compatible ? null : $"is {TypeName(clr)} but the contract has {jsonType}{(format is null ? "" : $" ({format})")}.";
    }

    private static bool IsGeneric(Type type, Type definition) => type.IsGenericType && type.GetGenericTypeDefinition() == definition;

    private static string TypeName(Type type) =>
        type.IsGenericType
            ? $"{type.Name[..type.Name.IndexOf('`', StringComparison.Ordinal)]}<{string.Join(", ", type.GetGenericArguments().Select(TypeName))}>"
            : type.Name;
}
