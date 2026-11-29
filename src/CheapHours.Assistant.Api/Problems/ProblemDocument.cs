namespace CheapHours.Assistant.Api;

/// <summary>An RFC 9457 Problem Details body as CheapHours sends it.</summary>
[ContractSchema("ProblemDetails")]
internal sealed record ProblemDocument(
    string? Type = null,
    string? Title = null,
    int? Status = null,
    string? Detail = null,
    string? Instance = null,
    string? TraceId = null,
    IReadOnlyDictionary<string, IReadOnlyList<string>>? Errors = null);
