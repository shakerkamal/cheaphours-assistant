namespace CheapHours.Assistant.Api;

/// <summary>The contract's id syntax: <c>^{prefix}[A-Za-z0-9_-]{1,64}$</c>.</summary>
internal static class TypedIds
{
    public const int MaxBodyLength = 64;

    public static bool IsValid(string? s, string prefix)
    {
        if (s is null || !s.StartsWith(prefix, StringComparison.Ordinal))
        {
            return false;
        }

        var body = s.AsSpan(prefix.Length);
        if (body.Length is 0 or > MaxBodyLength)
        {
            return false;
        }

        foreach (var c in body)
        {
            if (!char.IsAsciiLetterOrDigit(c) && c != '_' && c != '-')
            {
                return false;
            }
        }

        return true;
    }

    public static string Expected(string what, string prefix) =>
        $"Expected a {what} id: '{prefix}' followed by 1 to {MaxBodyLength} of A-Z, a-z, 0-9, '_' or '-'.";

    /// <summary>The id's value; a default (never parsed) id is a bug in the caller.</summary>
    public static string Require<TId>(TId id, string paramName)
        where TId : struct, ITypedId<TId> =>
        id.Value ?? throw new ArgumentException($"{typeof(TId).Name} was not parsed.", paramName);
}
