namespace CheapHours.Assistant.Api;

/// <summary>One zone's day-ahead price for one 15-minute slot (it may be negative).</summary>
[ContractSchema("PriceSlotDto")]
public sealed record PriceSlot(
    string Zone,
    DateTimeOffset Start,
    DateTimeOffset End,
    decimal PriceEurPerMwh);
