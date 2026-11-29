namespace CheapHours.Assistant.Api;

/// <summary>
/// The <c>Idempotency-Key</c> of a POST: 1 to 255 visible ASCII characters, as CheapHours accepts. A caller sends
/// the same key again only when it repeats the same request, so CheapHours replays the first answer.
/// </summary>
public readonly record struct IdempotencyKey
{
    public const int MaxLength = 255;

    private IdempotencyKey(string value) => Value = value;

    public string Value { get; }

    /// <summary>A new key, unique to this request (a UUID v7).</summary>
    public static IdempotencyKey New() => new(Guid.CreateVersion7().ToString());

    public static IdempotencyKey Parse(string s) =>
        TryParse(s, out var key)
            ? key
            : throw new FormatException($"An idempotency key is 1 to {MaxLength} visible ASCII characters, without spaces.");

    public static bool TryParse(string? s, out IdempotencyKey key)
    {
        key = IsVisibleAscii(s) ? new IdempotencyKey(s!) : default;
        return key.Value is not null;
    }

    public override string ToString() => Value ?? "";

    /// <summary>1 to 255 characters from <c>0x21</c> to <c>0x7E</c>: what an HTTP header value can carry as is.</summary>
    internal static bool IsVisibleAscii(string? s)
    {
        if (string.IsNullOrEmpty(s) || s.Length > MaxLength)
        {
            return false;
        }

        foreach (var c in s)
        {
            if (c is < '\x21' or > '\x7E')
            {
                return false;
            }
        }

        return true;
    }
}
