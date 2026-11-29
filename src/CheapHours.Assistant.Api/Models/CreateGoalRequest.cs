namespace CheapHours.Assistant.Api;

/// <summary>The body of creating a goal.</summary>
[ContractSchema("CreateGoalRequest")]
public sealed record CreateGoalRequest(
    DeviceId VehicleDeviceId,
    DeviceId ChargerDeviceId,
    int TargetSocPercent,
    DateTimeOffset DepartureAt);
