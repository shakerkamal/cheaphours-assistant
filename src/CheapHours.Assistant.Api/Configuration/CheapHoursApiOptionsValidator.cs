using Microsoft.Extensions.Options;

namespace CheapHours.Assistant.Api;

/// <summary>Checks the settings at startup. Every message names the setting and never contains its value.</summary>
internal sealed class CheapHoursApiOptionsValidator : IValidateOptions<CheapHoursApiOptions>
{
    public ValidateOptionsResult Validate(string? name, CheapHoursApiOptions options)
    {
        var failures = new List<string>();

        if (options.BaseUrl is null)
        {
            failures.Add($"{CheapHoursApiOptions.BaseUrlSetting} is required: the CheapHours API's base URL.");
        }
        else if (!IsAllowedBaseUrl(options.BaseUrl))
        {
            failures.Add(
                $"{CheapHoursApiOptions.BaseUrlSetting} must be an absolute URL without credentials, query or fragment, " +
                "and https is required off loopback (plain http only to localhost or a loopback address).");
        }

        if (string.IsNullOrEmpty(options.ReadApiKey))
        {
            failures.Add($"{CheapHoursApiOptions.ReadApiKeySetting} is required: a CheapHours API key with the read scope.");
        }
        else if (!IdempotencyKey.IsVisibleAscii(options.ReadApiKey))
        {
            failures.Add($"{CheapHoursApiOptions.ReadApiKeySetting} must be 1 to 255 visible ASCII characters.");
        }

        if (!string.IsNullOrEmpty(options.ExecuteApiKey) && !IdempotencyKey.IsVisibleAscii(options.ExecuteApiKey))
        {
            failures.Add($"{CheapHoursApiOptions.ExecuteApiKeySetting} must be 1 to 255 visible ASCII characters.");
        }

        if (options.Timeout < CheapHoursApiOptions.MinTimeout || options.Timeout > CheapHoursApiOptions.MaxTimeout)
        {
            failures.Add($"{CheapHoursApiOptions.TimeoutSetting} must be between 1 and 60 seconds.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static bool IsAllowedBaseUrl(Uri url) =>
        url.IsAbsoluteUri
        && (url.Scheme == Uri.UriSchemeHttps || (url.Scheme == Uri.UriSchemeHttp && url.IsLoopback))
        && url.UserInfo.Length == 0
        && url.Query.Length == 0
        && url.Fragment.Length == 0;
}
