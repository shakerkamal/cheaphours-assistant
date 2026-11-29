namespace CheapHours.Assistant.Api;

/// <summary>A command's parameters: the power limit for <see cref="CommandType.SetPowerLimit"/>.</summary>
[ContractSchema("CommandParametersDto")]
public sealed record CommandParameters(int? MaxPowerW);
