using CheapHours.Assistant.Api;

namespace CheapHours.Assistant.McpServer.Tools;

/// <summary>
/// A summary of day-ahead prices over a range, instead of the slots themselves: the lowest, highest and average price,
/// the cheapest and dearest windows that do not overlap, and the slots without a price. Pure: all in UTC.
/// </summary>
internal sealed record PriceOutlook(
    int PricedSlots,
    decimal? LowEurPerMwh,
    decimal? HighEurPerMwh,
    decimal? AverageEurPerMwh,
    IReadOnlyList<PriceWindow> Cheapest,
    IReadOnlyList<PriceWindow> Dearest,
    int MissingSlots,
    DateTimeOffset? FirstMissingStart)
{
    /// <summary>The length of one price slot.</summary>
    public static readonly TimeSpan Slot = TimeSpan.FromMinutes(15);

    /// <summary>How many windows of each kind are picked.</summary>
    public const int WindowsPerKind = 3;

    /// <summary>
    /// Summarises <paramref name="slots"/> for <paramref name="from"/> to <paramref name="to"/>. A window is
    /// <paramref name="windowHours"/> × 4 consecutive priced slots; windows are picked greedily by average, skipping
    /// any that overlaps one already picked, and ties go to the earlier window.
    /// </summary>
    public static PriceOutlook From(IEnumerable<PriceSlot> slots, DateTimeOffset from, DateTimeOffset to, int windowHours)
    {
        ArgumentNullException.ThrowIfNull(slots);
        ArgumentOutOfRangeException.ThrowIfLessThan(windowHours, 1);

        var priced = slots
            .Where(s => s.Start < to && s.End > from)
            .DistinctBy(s => s.Start)
            .OrderBy(s => s.Start)
            .ToList();

        var (missing, firstMissing) = Missing(priced, from, to);
        if (priced.Count == 0)
        {
            return new PriceOutlook(0, null, null, null, [], [], missing, firstMissing);
        }

        var windows = Windows(priced, windowHours * 4);
        return new PriceOutlook(
            priced.Count,
            priced.Min(s => s.PriceEurPerMwh),
            priced.Max(s => s.PriceEurPerMwh),
            priced.Average(s => s.PriceEurPerMwh),
            Pick(windows.OrderBy(w => w.AverageEurPerMwh).ThenBy(w => w.Start)),
            Pick(windows.OrderByDescending(w => w.AverageEurPerMwh).ThenBy(w => w.Start)),
            missing,
            firstMissing);
    }

    private static List<PriceWindow> Windows(List<PriceSlot> priced, int length)
    {
        var windows = new List<PriceWindow>();
        for (var i = 0; i + length <= priced.Count; i++)
        {
            var consecutive = true;
            for (var j = i + 1; j < i + length && consecutive; j++)
            {
                consecutive = priced[j].Start == priced[j - 1].Start + Slot;
            }

            if (consecutive)
            {
                var run = priced.GetRange(i, length);
                windows.Add(new PriceWindow(run[0].Start, run[^1].Start + Slot, run.Average(s => s.PriceEurPerMwh)));
            }
        }

        return windows;
    }

    private static List<PriceWindow> Pick(IEnumerable<PriceWindow> ordered)
    {
        var picked = new List<PriceWindow>(WindowsPerKind);
        foreach (var window in ordered)
        {
            if (picked.All(p => window.End <= p.Start || window.Start >= p.End))
            {
                picked.Add(window);
                if (picked.Count == WindowsPerKind)
                {
                    break;
                }
            }
        }

        return picked;
    }

    private static (int Count, DateTimeOffset? First) Missing(List<PriceSlot> priced, DateTimeOffset from, DateTimeOffset to)
    {
        var starts = priced.Select(s => s.Start).ToHashSet();
        var count = 0;
        DateTimeOffset? first = null;
        for (var t = Floor(from); t < to; t += Slot)
        {
            if (!starts.Contains(t))
            {
                count++;
                first ??= t;
            }
        }

        return (count, first);
    }

    /// <summary>The start of the 15-minute slot that holds <paramref name="time"/>, in UTC.</summary>
    public static DateTimeOffset Floor(DateTimeOffset time)
    {
        var utc = time.ToUniversalTime();
        return new DateTimeOffset(utc.Ticks - (utc.Ticks % Slot.Ticks), TimeSpan.Zero);
    }
}
