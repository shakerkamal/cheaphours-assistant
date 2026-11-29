namespace CheapHours.Assistant.Api;

/// <summary>A confirmed plan and the commands it created.</summary>
[ContractSchema("PlanConfirmedResponse")]
public sealed record PlanConfirmed(Plan Plan, IReadOnlyList<CommandAccepted> Commands);
