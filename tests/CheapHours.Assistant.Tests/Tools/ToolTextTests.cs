using CheapHours.Assistant.McpServer.Tools;

namespace CheapHours.Assistant.Tests.Tools;

/// <summary>Times in UTC with Berlin local time; money, prices and power with their units.</summary>
public sealed class ToolTextTests
{
    [Fact]
    public void Berlin_time_resolves_on_this_machine()
    {
        Assert.NotNull(ToolText.Berlin);
    }

    [Fact]
    public void A_winter_time_shows_UTC_and_Berlin_one_hour_later()
    {
        var text = ToolText.When(new DateTimeOffset(2026, 12, 2, 6, 0, 0, TimeSpan.Zero));

        Assert.Equal("2026-12-02T06:00:00Z (Berlin 07:00, Wed 2 Dec)", text);
    }

    [Fact]
    public void A_summer_time_shows_Berlin_two_hours_later()
    {
        var text = ToolText.When(new DateTimeOffset(2026, 7, 2, 6, 0, 0, TimeSpan.Zero));

        Assert.Equal("2026-07-02T06:00:00Z (Berlin 08:00, Thu 2 Jul)", text);
    }

    [Fact]
    public void A_time_with_an_offset_is_shown_in_UTC()
    {
        var text = ToolText.When(new DateTimeOffset(2026, 12, 2, 7, 0, 0, TimeSpan.FromHours(1)));

        Assert.StartsWith("2026-12-02T06:00:00Z ", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Without_the_zone_the_time_is_UTC_only()
    {
        var text = ToolText.When(new DateTimeOffset(2026, 12, 2, 6, 0, 0, TimeSpan.Zero), zone: null);

        Assert.Equal("2026-12-02T06:00:00Z (Berlin time unavailable)", text);
    }

    [Fact]
    public void A_span_within_one_Berlin_day_names_the_day_once()
    {
        var start = new DateTimeOffset(2026, 12, 2, 2, 0, 0, TimeSpan.Zero);

        Assert.Equal(
            "2026-12-02T02:00:00Z–2026-12-02T03:00:00Z (Berlin 03:00–04:00, Wed 2 Dec)",
            ToolText.Span(start, start.AddHours(1)));
    }

    [Fact]
    public void A_span_ending_at_Berlin_midnight_stays_on_its_day()
    {
        var start = new DateTimeOffset(2026, 12, 2, 22, 0, 0, TimeSpan.Zero);

        Assert.Equal(
            "2026-12-02T22:00:00Z–2026-12-02T23:00:00Z (Berlin 23:00–00:00, Wed 2 Dec)",
            ToolText.Span(start, start.AddHours(1)));
    }

    [Fact]
    public void A_span_across_Berlin_midnight_names_both_days()
    {
        var start = new DateTimeOffset(2026, 12, 2, 22, 30, 0, TimeSpan.Zero);

        Assert.Equal(
            "2026-12-02T22:30:00Z–2026-12-02T23:30:00Z (Berlin Wed 2 Dec 23:30 – Thu 3 Dec 00:30)",
            ToolText.Span(start, start.AddHours(1)));
    }

    [Theory]
    [InlineData(3.6, "3.60 EUR")]
    [InlineData(17.555, "17.56 EUR")]
    [InlineData(-0.4, "-0.40 EUR")]
    public void Euros_have_two_decimals(decimal euros, string expected) => Assert.Equal(expected, ToolText.Euros(euros));

    [Theory]
    [InlineData(87.31, "8.73 ct/kWh")]
    [InlineData(-4.2, "-0.42 ct/kWh")]
    [InlineData(120, "12.00 ct/kWh")]
    public void Prices_in_EUR_per_MWh_are_shown_in_ct_per_kWh(decimal eurPerMwh, string expected) =>
        Assert.Equal(expected, ToolText.CtPerKwh(eurPerMwh));

    [Fact]
    public void Power_energy_and_charge_have_their_units()
    {
        Assert.Equal("11 kW", ToolText.Kw(11000));
        Assert.Equal("7.4 kW", ToolText.Kw(7400));
        Assert.Equal("77 kWh", ToolText.Kwh(77000));
        Assert.Equal("123.46 kWh", ToolText.Kwh(123456));
        Assert.Equal("40 %", ToolText.Percent(40m));
        Assert.Equal("40.5 %", ToolText.Percent(40.5m));
    }
}
