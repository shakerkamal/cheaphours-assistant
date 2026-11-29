namespace CheapHours.Assistant.Api;

/// <summary>A charging goal: charge the vehicle to a target by its departure.</summary>
[ContractSchema("GoalDto")]
public sealed record Goal(
    GoalId Id,
    DeviceId VehicleDeviceId,
    DeviceId ChargerDeviceId,
    int TargetSocPercent,
    DateTimeOffset DepartureAt);
