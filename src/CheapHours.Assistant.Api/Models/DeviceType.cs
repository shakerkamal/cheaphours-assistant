namespace CheapHours.Assistant.Api;

/// <summary>The kind of device. A name the client does not know reads as <see cref="Unknown"/>.</summary>
[ContractSchema("DeviceType")]
public enum DeviceType
{
    Unknown = 0,
    Charger,
    Vehicle,
    HeatPump,
}
