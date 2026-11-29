namespace CheapHours.Assistant.Tests.Api;

/// <summary>A request the fake received; header names are case-insensitive and query values decoded.</summary>
internal sealed record LoggedRequest(
    string Method,
    string Path,
    IReadOnlyDictionary<string, string> Headers,
    IReadOnlyDictionary<string, string> Query,
    string? Body)
{
    public string? Header(string name) => Headers.TryGetValue(name, out var value) ? value : null;
}
