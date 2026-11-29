using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CheapHours.Assistant.Api;

/// <summary>Times are UTC on the wire (ISO 8601 with <c>Z</c>) and read into offset zero.</summary>
internal sealed class UtcDateTimeOffsetConverter : JsonConverter<DateTimeOffset>
{
    /// <summary>Whole seconds print without a fraction: <c>2026-11-28T06:00:00Z</c>.</summary>
    public const string WireFormat = "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'";

    public static string ToWire(DateTimeOffset value) =>
        value.ToUniversalTime().ToString(WireFormat, CultureInfo.InvariantCulture);

    public override DateTimeOffset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.String && reader.TryGetDateTimeOffset(out var value)
            ? value.ToUniversalTime()
            : throw new JsonException("Expected an ISO 8601 time.");

    public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options) =>
        writer.WriteStringValue(ToWire(value));
}
