namespace CheapHours.Assistant.McpServer.Tools;

/// <summary>The items of every page read; <see cref="Cut"/> is true when the page cap stopped the reading early.</summary>
internal sealed record AllPages<T>(IReadOnlyList<T> Items, bool Cut);
