namespace CheapHours.Assistant.Api;

/// <summary>A changed goal and its new draft plan.</summary>
[ContractSchema("GoalUpdatedResponse")]
public sealed record GoalUpdated(Goal Goal, Plan Plan);
