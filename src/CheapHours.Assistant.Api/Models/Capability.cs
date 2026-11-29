namespace CheapHours.Assistant.Api;

/// <summary>What a device can do. A name the client does not know reads as <see cref="Unknown"/>.</summary>
[ContractSchema("Capabilities")]
public enum Capability
{
    Unknown = 0,
    None,
    ReadTelemetry,
    StartStop,
    SetPowerLimit,
    ReadStateOfCharge,
    PushesEvents,
}
