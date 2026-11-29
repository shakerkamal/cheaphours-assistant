using System.Text.Json;
using System.Text.Json.Serialization;

namespace CheapHours.Assistant.Api;

/// <summary>Reads and writes a typed id as its string; a string without the id's syntax fails the read.</summary>
internal sealed class TypedIdConverter<TId> : JsonConverter<TId>
    where TId : struct, ITypedId<TId>
{
    public override TId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.String && TId.TryParse(reader.GetString(), out var id)
            ? id
            : throw new JsonException($"Expected a {typeof(TId).Name}.");

    public override void Write(Utf8JsonWriter writer, TId value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.Value ?? throw new JsonException($"A default {typeof(TId).Name} cannot be sent."));
}
