namespace CheapHours.Assistant.Tests.Tools;

/// <summary>A tool's answer as a model sees it: the text, and whether it is a tool error.</summary>
internal sealed record ToolCall(string Text, bool IsError);
