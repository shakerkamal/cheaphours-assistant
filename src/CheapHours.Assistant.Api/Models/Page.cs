namespace CheapHours.Assistant.Api;

/// <summary>One page of a list; <see cref="NextCursor"/> is null on the last page.</summary>
[ContractSchema("PageOf{T}")]
public sealed record Page<T>(IReadOnlyList<T> Data, string? NextCursor);
