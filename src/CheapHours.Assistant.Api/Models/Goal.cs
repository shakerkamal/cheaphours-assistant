namespace CheapHours.Assistant.Api;

/// <summary>
/// A charging goal: charge the vehicle to a target by its departure. <see cref="CancelledAt"/> is set once the goal
/// was cancelled.
/// </summary>
[ContractSchema("GoalDto")]
public sealed record Goal(
    GoalId Id,
    DeviceId VehicleDeviceId,
    DeviceId ChargerDeviceId,
    int TargetSocPercent,
    DateTimeOffset DepartureAt,
    DateTimeOffset? CancelledAt);
