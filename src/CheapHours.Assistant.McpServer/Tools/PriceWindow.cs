namespace CheapHours.Assistant.McpServer.Tools;

/// <summary>A run of consecutive priced slots and their average price.</summary>
internal sealed record PriceWindow(DateTimeOffset Start, DateTimeOffset End, decimal AverageEurPerMwh);
