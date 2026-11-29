namespace CheapHours.Assistant.Api;

/// <summary>One state a command reached, with the vendor's reference and the reason.</summary>
[ContractSchema("CommandHistoryEntryDto")]
public sealed record CommandHistoryEntry(
    CommandState State,
    DateTimeOffset At,
    string? VendorRef,
    string? Reason);
