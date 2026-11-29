namespace CheapHours.Assistant.Api;

/// <summary>A device as CheapHours last saw it.</summary>
[ContractSchema("DeviceDto")]
public sealed record Device(
    DeviceId Id,
    string ProviderId,
    DeviceType Type,
    IReadOnlyList<Capability> Capabilities,
    DeviceStatus Status,
    DateTimeOffset? LastSeenAt,
    Reading? LastReading,
    long? BatteryCapacityWh,
    int? MaxPowerW);
