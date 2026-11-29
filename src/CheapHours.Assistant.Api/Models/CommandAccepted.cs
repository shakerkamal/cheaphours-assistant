namespace CheapHours.Assistant.Api;

/// <summary>A command CheapHours accepted; follow it by its id.</summary>
[ContractSchema("CommandAcceptedResponse")]
public sealed record CommandAccepted(CommandId Id, CommandState State);
