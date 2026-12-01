namespace CheapHours.Assistant.Api;

/// <summary>A goal with its current plan, as listed; <see cref="CancelledAt"/> is set once the goal was cancelled.</summary>
[ContractSchema("GoalSummaryDto")]
public sealed record GoalSummary(
    GoalId Id,
    DeviceId VehicleDeviceId,
    DeviceId ChargerDeviceId,
    int TargetSocPercent,
    DateTimeOffset DepartureAt,
    DateTimeOffset? CancelledAt,
    PlanSummary CurrentPlan);
