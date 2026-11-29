namespace CheapHours.Assistant.Api;

/// <summary>
/// Why a call failed, short enough to tell a model. It never holds a response body that is not Problem Details, and
/// never a key: on 401 and 403 <see cref="KeySetting"/> names the setting to check instead.
/// </summary>
public sealed record ApiProblem
{
    internal static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> NoErrors =
        new Dictionary<string, IReadOnlyList<string>>();

    public required ProblemKind Kind { get; init; }

    /// <summary>The HTTP status, when CheapHours answered.</summary>
    public int? Status { get; init; }

    /// <summary>The Problem Details type URI, when CheapHours sent one.</summary>
    public string? Type { get; init; }

    public required string Title { get; init; }

    public string? Detail { get; init; }

    /// <summary>CheapHours's trace id for this request, to quote when reporting a failure.</summary>
    public string? TraceId { get; init; }

    /// <summary>Messages per field or parameter, for validation problems; empty otherwise.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Errors { get; init; } = NoErrors;

    /// <summary>How long to wait before trying again, from <c>Retry-After</c>.</summary>
    public TimeSpan? RetryAfter { get; init; }

    /// <summary>The setting that holds the key CheapHours refused or that is missing, never the key itself.</summary>
    public string? KeySetting { get; init; }
}
