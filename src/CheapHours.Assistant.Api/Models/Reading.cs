namespace CheapHours.Assistant.Api;

/// <summary>A device's reading; power is null when the device did not report it.</summary>
[ContractSchema("ReadingDto")]
public sealed record Reading(
    DateTimeOffset Ts,
    int? PowerW,
    long EnergyWh,
    decimal? SocPercent);
