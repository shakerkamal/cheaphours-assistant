using CheapHours.Assistant.Api;
using CheapHours.Assistant.McpServer.Tools;

namespace CheapHours.Assistant.Tests.Tools;

/// <summary>The price summary: range of prices, non-overlapping windows, gaps; all in UTC.</summary>
public sealed class PriceOutlookTests
{
    private static readonly DateTimeOffset Day = new(2026, 12, 2, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void A_day_with_one_cheap_hour_names_it_as_the_cheapest_window()
    {
        var slots = Prices(Day, 96, i => i is >= 8 and < 12 ? 20m : 100m);

        var outlook = PriceOutlook.From(slots, Day, Day.AddDays(1), windowHours: 1);

        Assert.Equal(96, outlook.PricedSlots);
        Assert.Equal(new PriceWindow(Day.AddHours(2), Day.AddHours(3), 20m), outlook.Cheapest[0]);
        Assert.Equal(20m, outlook.LowEurPerMwh);
        Assert.Equal(100m, outlook.HighEurPerMwh);
        Assert.Equal(0, outlook.MissingSlots);
        Assert.Null(outlook.FirstMissingStart);
    }

    [Fact]
    public void Windows_that_overlap_a_picked_window_are_skipped()
    {
        // 02:00–03:00 at 20, then 03:00–03:15 at 25: 02:15–03:15 (21.25) is the second-best average but overlaps.
        var slots = Prices(Day, 96, i => i switch
        {
            >= 8 and < 12 => 20m,
            12 => 25m,
            >= 40 and < 44 => 50m,
            _ => 100m,
        });

        var outlook = PriceOutlook.From(slots, Day, Day.AddDays(1), windowHours: 1);

        Assert.Equal(3, outlook.Cheapest.Count);
        Assert.Equal(Day.AddHours(2), outlook.Cheapest[0].Start);
        Assert.Equal(Day.AddHours(10), outlook.Cheapest[1].Start);
        Assert.All(Pairs(outlook.Cheapest), p => Assert.True(p.A.End <= p.B.Start || p.A.Start >= p.B.End, $"{p.A} overlaps {p.B}"));
        Assert.All(Pairs(outlook.Dearest), p => Assert.True(p.A.End <= p.B.Start || p.A.Start >= p.B.End, $"{p.A} overlaps {p.B}"));
    }

    [Fact]
    public void A_tie_goes_to_the_earlier_window()
    {
        var slots = Prices(Day, 96, i => i is (>= 8 and < 12) or (>= 60 and < 64) ? 20m : 100m);

        var outlook = PriceOutlook.From(slots, Day, Day.AddDays(1), windowHours: 1);

        Assert.Equal(Day.AddHours(2), outlook.Cheapest[0].Start);
        Assert.Equal(Day.AddHours(15), outlook.Cheapest[1].Start);
    }

    [Fact]
    public void A_gap_is_counted_with_its_first_start_and_no_window_spans_it()
    {
        // 10:00 and 10:15 are missing; around them the prices are the lowest of the day.
        var slots = Prices(Day, 96, i => i is >= 38 and < 44 ? 1m : 100m).Where(s => s.Start != Day.AddHours(10) && s.Start != Day.AddHours(10.25));

        var outlook = PriceOutlook.From(slots, Day, Day.AddDays(1), windowHours: 1);

        Assert.Equal(94, outlook.PricedSlots);
        Assert.Equal(2, outlook.MissingSlots);
        Assert.Equal(Day.AddHours(10), outlook.FirstMissingStart);
        Assert.All(outlook.Cheapest.Concat(outlook.Dearest), w =>
            Assert.False(w.Start < Day.AddHours(10.5) && w.End > Day.AddHours(10), $"{w} spans the gap"));
    }

    [Fact]
    public void Slots_not_published_yet_count_as_missing_from_the_first_one_on()
    {
        var outlook = PriceOutlook.From(Prices(Day, 96, _ => 80m), Day, Day.AddHours(36), windowHours: 1);

        Assert.Equal(48, outlook.MissingSlots);
        Assert.Equal(Day.AddDays(1), outlook.FirstMissingStart);
    }

    [Fact]
    public void Negative_prices_are_the_lowest_and_the_cheapest()
    {
        var slots = Prices(Day, 96, i => i is >= 48 and < 52 ? -15m : 60m);

        var outlook = PriceOutlook.From(slots, Day, Day.AddDays(1), windowHours: 1);

        Assert.Equal(-15m, outlook.LowEurPerMwh);
        Assert.Equal(new PriceWindow(Day.AddHours(12), Day.AddHours(13), -15m), outlook.Cheapest[0]);
    }

    [Fact]
    public void The_23_hour_Berlin_day_of_the_spring_change_is_92_slots_without_gaps()
    {
        // Sunday 29 March 2026 in Berlin: 00:00 CET is 2026-03-28T23:00Z and the next midnight (CEST) is 22:00Z.
        var start = new DateTimeOffset(2026, 3, 28, 23, 0, 0, TimeSpan.Zero);
        var end = new DateTimeOffset(2026, 3, 29, 22, 0, 0, TimeSpan.Zero);
        var slots = Prices(start, 92, i => 50m + i);

        var outlook = PriceOutlook.From(slots, start, end, windowHours: 2);

        Assert.Equal(92, outlook.PricedSlots);
        Assert.Equal(0, outlook.MissingSlots);
        Assert.Equal(new PriceWindow(start, start.AddHours(2), 53.5m), outlook.Cheapest[0]);
        Assert.Equal(new PriceWindow(end.AddHours(-2), end, 50m + 87.5m), outlook.Dearest[0]);
    }

    [Fact]
    public void Fewer_slots_than_a_window_give_no_windows_but_still_the_range_of_prices()
    {
        var outlook = PriceOutlook.From(Prices(Day, 3, _ => 70m), Day, Day.AddHours(1), windowHours: 1);

        Assert.Empty(outlook.Cheapest);
        Assert.Equal(70m, outlook.AverageEurPerMwh);
        Assert.Equal(1, outlook.MissingSlots);
    }

    [Fact]
    public void No_slots_give_no_prices()
    {
        var outlook = PriceOutlook.From([], Day, Day.AddHours(2), windowHours: 1);

        Assert.Equal(0, outlook.PricedSlots);
        Assert.Null(outlook.AverageEurPerMwh);
        Assert.Equal(8, outlook.MissingSlots);
    }

    [Fact]
    public void Floor_goes_to_the_start_of_the_quarter_hour_in_UTC()
    {
        Assert.Equal(Day.AddMinutes(600), PriceOutlook.Floor(new DateTimeOffset(2026, 12, 2, 11, 7, 42, TimeSpan.FromHours(1))));
    }

    internal static List<PriceSlot> Prices(DateTimeOffset start, int count, Func<int, decimal> price) =>
        Enumerable.Range(0, count)
            .Select(i => new PriceSlot("DE-LU", start.AddMinutes(15 * i), start.AddMinutes(15 * (i + 1)), price(i)))
            .ToList();

    private static IEnumerable<(PriceWindow A, PriceWindow B)> Pairs(IReadOnlyList<PriceWindow> windows) =>
        windows.SelectMany((a, i) => windows.Skip(i + 1).Select(b => (a, b)));
}
