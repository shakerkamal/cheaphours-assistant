using System.Globalization;

namespace CheapHours.Assistant.McpServer.Tools;

/// <summary>
/// How tools write times, money, prices and power: times in UTC ISO 8601 with <c>Z</c>, followed by the
/// Europe/Berlin local time; amounts with two decimals.
/// </summary>
internal static class ToolText
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    /// <summary>Europe/Berlin, or null when this machine has no such zone (times are then shown in UTC only).</summary>
    public static TimeZoneInfo? Berlin { get; } = FindBerlin();

    /// <summary><c>2026-12-02T06:00:00Z (Berlin 07:00, Wed 2 Dec)</c>.</summary>
    public static string When(DateTimeOffset time) => When(time, Berlin);

    internal static string When(DateTimeOffset time, TimeZoneInfo? zone)
    {
        if (zone is null)
        {
            return $"{Utc(time)} (Berlin time unavailable)";
        }

        var local = TimeZoneInfo.ConvertTime(time, zone);
        return string.Create(Invariant, $"{Utc(time)} (Berlin {local:HH:mm}, {local:ddd d MMM})");
    }

    /// <summary><c>2026-12-02T02:00:00Z–2026-12-02T03:00:00Z (Berlin 03:00–04:00, Wed 2 Dec)</c>.</summary>
    public static string Span(DateTimeOffset start, DateTimeOffset end) => Span(start, end, Berlin);

    internal static string Span(DateTimeOffset start, DateTimeOffset end, TimeZoneInfo? zone)
    {
        var utc = $"{Utc(start)}–{Utc(end)}";
        if (zone is null)
        {
            return $"{utc} (Berlin time unavailable)";
        }

        var from = TimeZoneInfo.ConvertTime(start, zone);
        var to = TimeZoneInfo.ConvertTime(end, zone);
        var sameDay = from.Date == to.Date || (to.TimeOfDay == TimeSpan.Zero && to.Date == from.Date.AddDays(1));
        return sameDay
            ? string.Create(Invariant, $"{utc} (Berlin {from:HH:mm}–{to:HH:mm}, {from:ddd d MMM})")
            : string.Create(Invariant, $"{utc} (Berlin {from:ddd d MMM HH:mm} – {to:ddd d MMM HH:mm})");
    }

    /// <summary><c>2026-12-02T06:00:00Z</c>.</summary>
    public static string Utc(DateTimeOffset time) => time.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", Invariant);

    /// <summary><c>3.60 EUR</c>.</summary>
    public static string Euros(decimal euros) =>
        Math.Round(euros, 2, MidpointRounding.AwayFromZero).ToString("0.00", Invariant) + " EUR";

    /// <summary>A price in EUR/MWh shown as ct/kWh (÷ 10): <c>8.73 ct/kWh</c>.</summary>
    public static string CtPerKwh(decimal eurPerMwh) =>
        Math.Round(eurPerMwh / 10m, 2, MidpointRounding.AwayFromZero).ToString("0.00", Invariant) + " ct/kWh";

    /// <summary><c>11 kW</c>, <c>7.4 kW</c>.</summary>
    public static string Kw(long watts) => (watts / 1000m).ToString("0.##", Invariant) + " kW";

    /// <summary><c>77 kWh</c>, <c>123.46 kWh</c>.</summary>
    public static string Kwh(long wattHours) =>
        Math.Round(wattHours / 1000m, 2, MidpointRounding.AwayFromZero).ToString("0.##", Invariant) + " kWh";

    /// <summary><c>40 %</c>, <c>40.5 %</c>.</summary>
    public static string Percent(decimal percent) => percent.ToString("0.#", Invariant) + " %";

    private static TimeZoneInfo? FindBerlin()
    {
        // The IANA id works on Linux and macOS. On Windows the build runs with invariant globalization (no ICU), so
        // only the Windows id resolves there.
        foreach (var id in (string[])["Europe/Berlin", "W. Europe Standard Time"])
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (TimeZoneNotFoundException)
            {
            }
            catch (InvalidTimeZoneException)
            {
            }
        }

        return null;
    }
}
