using System.Text.Json;
using System.Text.Json.Serialization;

namespace CheapHours.Assistant.Api;

/// <summary>
/// Enums by name. A name the client does not know reads as the enum's <c>Unknown</c> member (value 0), so a value
/// CheapHours adds later does not fail a call; <c>Unknown</c> itself is never written.
/// </summary>
internal sealed class TolerantEnumConverterFactory : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert) => typeToConvert.IsEnum;

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
        (JsonConverter)Activator.CreateInstance(typeof(TolerantEnumConverter<>).MakeGenericType(typeToConvert))!;
}
