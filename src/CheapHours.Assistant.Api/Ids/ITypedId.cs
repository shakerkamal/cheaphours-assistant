namespace CheapHours.Assistant.Api;

/// <summary>A prefixed CheapHours id that parses only with its prefix and the contract's character set.</summary>
internal interface ITypedId<TSelf>
    where TSelf : struct, ITypedId<TSelf>
{
    string Value { get; }

    static abstract bool TryParse(string? s, out TSelf id);
}
