namespace CheapHours.Assistant.Api;

/// <summary>What planned charging saved over a period, against charging on arrival.</summary>
[ContractSchema("SavingsDto")]
public sealed record Savings(
    DateTimeOffset From,
    DateTimeOffset To,
    int Sessions,
    decimal PlannedCostEur,
    decimal ArrivalCostEur,
    decimal SavingsEur);
