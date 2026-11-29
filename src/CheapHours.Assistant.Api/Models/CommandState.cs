namespace CheapHours.Assistant.Api;

/// <summary>Where a command is in its lifecycle. A name the client does not know reads as <see cref="Unknown"/>.</summary>
[ContractSchema("CommandState")]
public enum CommandState
{
    Unknown = 0,
    Pending,
    Published,
    Sent,
    Confirmed,
    Reconciling,
    Rejected,
    DeadLettered,
    Cancelled,
}
