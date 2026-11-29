namespace CheapHours.Assistant.Api;

/// <summary>A goal with its current plan, as listed.</summary>
[ContractSchema("GoalSummaryDto")]
public sealed record GoalSummary(
    GoalId Id,
    DeviceId VehicleDeviceId,
    DeviceId ChargerDeviceId,
    int TargetSocPercent,
    DateTimeOffset DepartureAt,
    PlanSummary CurrentPlan);
