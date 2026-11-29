using System.Globalization;
using System.Text;

namespace CheapHours.Assistant.Api;

/// <summary>Query parameters, escaped; null values are left out and times are sent as UTC with <c>Z</c>.</summary>
internal sealed class QueryBuilder
{
    private readonly StringBuilder _query = new();

    public QueryBuilder Add(string name, string? value)
    {
        if (value is not null)
        {
            _query.Append(_query.Length == 0 ? '?' : '&')
                .Append(Uri.EscapeDataString(name))
                .Append('=')
                .Append(Uri.EscapeDataString(value));
        }

        return this;
    }

    public QueryBuilder Add(string name, int? value) => Add(name, value?.ToString(CultureInfo.InvariantCulture));

    public QueryBuilder Add(string name, DateTimeOffset value) => Add(name, UtcDateTimeOffsetConverter.ToWire(value));

    public override string ToString() => _query.ToString();
}
