namespace CheapHours.Assistant.Api;

/// <summary>The body of sending a device command.</summary>
[ContractSchema("CreateCommandRequest")]
public sealed record CreateCommandRequest(CommandType Type, CommandParameters? Parameters);
