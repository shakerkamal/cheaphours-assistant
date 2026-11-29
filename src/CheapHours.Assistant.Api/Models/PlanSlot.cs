namespace CheapHours.Assistant.Api;

/// <summary>One slot of a plan, charged at a fixed power.</summary>
[ContractSchema("PlanSlotDto")]
public sealed record PlanSlot(
    DateTimeOffset Start,
    DateTimeOffset End,
    int PowerW);
