using System.Text.Json;

namespace CheapHours.Assistant.Tests.Contracts;

/// <summary>The committed CheapHours contract, read as JSON: operations, schemas and problem types.</summary>
internal sealed class OpenApiContract
{
    private static readonly string[] Methods = ["get", "put", "post", "delete", "patch"];

    private OpenApiContract(JsonElement root)
    {
        Root = root;
        Operations = ReadOperations(root);
    }

    public static OpenApiContract Committed { get; } = Parse(File.ReadAllText(RepoLayout.ContractPath));

    public JsonElement Root { get; }

    public IReadOnlyList<ContractOperation> Operations { get; }

    public JsonElement Schemas => Root.GetProperty("components").GetProperty("schemas");

    public IEnumerable<(string Type, int Status)> ProblemTypes =>
        Root.GetProperty("x-problem-types").EnumerateArray()
            .Select(t => (t.GetProperty("type").GetString()!, t.GetProperty("status").GetInt32()));

    public static OpenApiContract Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        return new OpenApiContract(document.RootElement.Clone());
    }

    public bool TryGetSchema(string name, out JsonElement schema) => Schemas.TryGetProperty(name, out schema);

    public JsonElement Schema(string name) =>
        TryGetSchema(name, out var schema) ? schema : throw new KeyNotFoundException($"No schema '{name}' in the contract.");

    /// <summary>The operation whose method and path template match a request, or null.</summary>
    public ContractOperation? Match(string method, string path) =>
        Operations.SingleOrDefault(o => o.Matches(method, path));

    private static List<ContractOperation> ReadOperations(JsonElement root)
    {
        var operations = new List<ContractOperation>();
        foreach (var path in root.GetProperty("paths").EnumerateObject())
        {
            foreach (var method in path.Value.EnumerateObject().Where(m => Methods.Contains(m.Name)))
            {
                operations.Add(new ContractOperation(
                    method.Value.GetProperty("operationId").GetString()!,
                    method.Name.ToUpperInvariant(),
                    path.Name,
                    method.Value.TryGetProperty("x-required-scope", out var scope) ? scope.GetString()! : ""));
            }
        }

        return operations;
    }
}
