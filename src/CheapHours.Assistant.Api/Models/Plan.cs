namespace CheapHours.Assistant.Api;

/// <summary>A plan version: the slots to charge in and what it costs. A change draft carries the proposed values.</summary>
[ContractSchema("PlanDto")]
public sealed record Plan(
    PlanId Id,
    GoalId GoalId,
    int Version,
    PlanStatus Status,
    IReadOnlyList<PlanSlot> Slots,
    decimal ExpectedCostEur,
    decimal ArrivalCostEur,
    decimal SavingsEur,
    bool TargetMissed,
    bool PricesComplete,
    DateTimeOffset? ExpiresAt,
    int? ProposedTargetSocPercent = null,
    DateTimeOffset? ProposedDepartureAt = null);
