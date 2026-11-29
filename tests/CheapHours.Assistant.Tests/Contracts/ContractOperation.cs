namespace CheapHours.Assistant.Tests.Contracts;

/// <summary>One documented operation: its id, method, path template and the key scope it needs.</summary>
internal sealed record ContractOperation(string OperationId, string Method, string PathTemplate, string Scope)
{
    /// <summary>Whether a request matches: same method, and the path matches the template (<c>{id}</c> = one segment).</summary>
    public bool Matches(string method, string path)
    {
        if (!string.Equals(method, Method, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var template = PathTemplate.Trim('/').Split('/');
        var actual = path.Trim('/').Split('/');
        return template.Length == actual.Length
            && template.Zip(actual).All(p =>
                p.First.StartsWith('{') ? p.Second.Length > 0 : string.Equals(p.First, p.Second, StringComparison.Ordinal));
    }
}
