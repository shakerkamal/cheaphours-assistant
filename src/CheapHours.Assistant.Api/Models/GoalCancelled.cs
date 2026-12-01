namespace CheapHours.Assistant.Api;

/// <summary>A cancelled goal, its plan's <see cref="PlanStatus.Cancelled"/> version and the commands the cancel created.</summary>
[ContractSchema("GoalCancelledResponse")]
public sealed record GoalCancelled(Goal Goal, Plan Plan, IReadOnlyList<CommandAccepted> Commands);
