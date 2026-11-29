namespace CheapHours.Assistant.Api;

/// <summary>
/// The <c>CheapHours</c> settings. A class, not a record, so that <see cref="object.ToString"/> never lists the keys.
/// </summary>
public sealed class CheapHoursApiOptions
{
    public const string SectionName = "CheapHours";
    public const string BaseUrlSetting = SectionName + ":" + nameof(BaseUrl);
    public const string ReadApiKeySetting = SectionName + ":" + nameof(ReadApiKey);
    public const string ExecuteApiKeySetting = SectionName + ":" + nameof(ExecuteApiKey);
    public const string TimeoutSetting = SectionName + ":" + nameof(Timeout);

    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(10);
    public static readonly TimeSpan MinTimeout = TimeSpan.FromSeconds(1);
    public static readonly TimeSpan MaxTimeout = TimeSpan.FromSeconds(60);

    /// <summary>The API's base URL: https, or http only to a loopback host.</summary>
    public Uri? BaseUrl { get; set; }

    /// <summary>A key with the <c>read</c> scope.</summary>
    public string? ReadApiKey { get; set; }

    /// <summary>A key with the <c>execute</c> scope; without it, execute calls return a not-configured problem.</summary>
    public string? ExecuteApiKey { get; set; }

    /// <summary>How long one call may take, 1 to 60 seconds.</summary>
    public TimeSpan Timeout { get; set; } = DefaultTimeout;
}
