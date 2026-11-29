namespace CheapHours.Assistant.Api;

/// <summary>One documented problem type: its URI, the kind it maps to and the status CheapHours answers with.</summary>
internal sealed record ProblemType(string Uri, ProblemKind Kind, int Status);
