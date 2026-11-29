namespace CheapHours.Assistant.Api;

/// <summary>A new goal and its first draft plan.</summary>
[ContractSchema("GoalCreatedResponse")]
public sealed record GoalCreated(Goal Goal, Plan Plan);
