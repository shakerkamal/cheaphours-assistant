namespace CheapHours.Assistant.Api;

/// <summary>A device command and its history.</summary>
[ContractSchema("CommandDto")]
public sealed record Command(
    CommandId Id,
    DeviceId DeviceId,
    CommandType Type,
    CommandParameters? Parameters,
    CommandState State,
    int Attempts,
    IReadOnlyList<CommandHistoryEntry> History);
