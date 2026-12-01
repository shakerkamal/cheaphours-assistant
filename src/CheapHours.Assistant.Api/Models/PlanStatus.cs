namespace CheapHours.Assistant.Api;

/// <summary>A plan version's status. A name the client does not know reads as <see cref="Unknown"/>.</summary>
[ContractSchema("PlanStatus")]
public enum PlanStatus
{
    Unknown = 0,
    Draft,
    Confirmed,
    Superseded,
    Expired,
    Cancelled,
}
