namespace CheapHours.Assistant.Api;

/// <summary>Energy and average power in one 15-minute slot.</summary>
[ContractSchema("TelemetryBucketDto")]
public sealed record TelemetryBucket(
    DateTimeOffset Start,
    DateTimeOffset End,
    int AvgPowerW,
    long EnergyWh,
    decimal? SocPercent);
