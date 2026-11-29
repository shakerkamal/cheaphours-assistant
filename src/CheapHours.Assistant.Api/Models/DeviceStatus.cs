namespace CheapHours.Assistant.Api;

/// <summary>A device's status (CheapHours sends <c>Unknown</c> too). A name the client does not know reads as <see cref="Unknown"/>.</summary>
[ContractSchema("DeviceStatus")]
public enum DeviceStatus
{
    Unknown = 0,
    Available,
    Charging,
    Faulted,
    Offline,
}
