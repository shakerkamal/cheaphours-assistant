namespace CheapHours.Assistant.Api;

/// <summary>A plan version's id, status and expiry.</summary>
[ContractSchema("PlanSummaryDto")]
public sealed record PlanSummary(
    PlanId Id,
    int Version,
    PlanStatus Status,
    DateTimeOffset? ExpiresAt);
