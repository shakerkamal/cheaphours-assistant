using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CheapHours.Assistant.Api;

/// <summary>One enum by name; see <see cref="TolerantEnumConverterFactory"/>.</summary>
[SuppressMessage("Performance", "CA1812", Justification = "Created by TolerantEnumConverterFactory.")]
internal sealed class TolerantEnumConverter<TEnum> : JsonConverter<TEnum>
    where TEnum : struct, Enum
{
    private static readonly FrozenDictionary<string, TEnum> ByName = CreateByName();

    public override TEnum Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException($"Expected a {typeof(TEnum).Name} name.");
        }

        return ByName.TryGetValue(reader.GetString()!, out var value) ? value : default;
    }

    public override void Write(Utf8JsonWriter writer, TEnum value, JsonSerializerOptions options)
    {
        if (EqualityComparer<TEnum>.Default.Equals(value, default) || !Enum.IsDefined(value))
        {
            throw new JsonException($"{typeof(TEnum).Name} '{value}' cannot be sent to CheapHours.");
        }

        writer.WriteStringValue(value.ToString());
    }

    private static FrozenDictionary<string, TEnum> CreateByName()
    {
        if (!Enum.IsDefined(default(TEnum)) || default(TEnum).ToString() != "Unknown")
        {
            throw new InvalidOperationException($"{typeof(TEnum).Name} needs an 'Unknown' member with value 0.");
        }

        return Enum.GetValues<TEnum>().ToFrozenDictionary(v => v.ToString(), StringComparer.Ordinal);
    }
}
