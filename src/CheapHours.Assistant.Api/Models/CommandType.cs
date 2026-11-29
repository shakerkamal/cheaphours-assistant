namespace CheapHours.Assistant.Api;

/// <summary>What a command asks a device to do. A name the client does not know reads as <see cref="Unknown"/>.</summary>
[ContractSchema("CommandType")]
public enum CommandType
{
    Unknown = 0,
    StartCharging,
    StopCharging,
    SetPowerLimit,
}
