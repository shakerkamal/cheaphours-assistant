namespace CheapHours.Assistant.Api;

/// <summary>A request path relative to the base URL, each segment escaped, with an optional query.</summary>
internal static class ApiPath
{
    public static Uri For(QueryBuilder? query, params ReadOnlySpan<string> segments)
    {
        var escaped = new string[segments.Length];
        for (var i = 0; i < segments.Length; i++)
        {
            escaped[i] = Uri.EscapeDataString(segments[i]);
        }

        return new Uri(string.Join('/', escaped) + (query?.ToString() ?? ""), UriKind.Relative);
    }

    public static Uri For(params ReadOnlySpan<string> segments) => For(null, segments);
}
