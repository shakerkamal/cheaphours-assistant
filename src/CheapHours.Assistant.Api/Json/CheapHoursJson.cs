using System.Text.Json;

namespace CheapHours.Assistant.Api;

/// <summary>
/// The one set of JSON options for the API: camelCase members, enums by name (tolerant), UTC times, and strict
/// reading of what the contract requires (required members present, non-nullable members not null). Members the
/// client does not know are skipped, because CheapHours may add members inside <c>/v1</c>.
/// </summary>
internal static class CheapHoursJson
{
    public static JsonSerializerOptions Options { get; } = Create();

    private static JsonSerializerOptions Create()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            RespectNullableAnnotations = true,
            RespectRequiredConstructorParameters = true,
        };
        options.Converters.Add(new TolerantEnumConverterFactory());
        options.Converters.Add(new UtcDateTimeOffsetConverter());
        options.MakeReadOnly(populateMissingResolver: true);
        return options;
    }
}
