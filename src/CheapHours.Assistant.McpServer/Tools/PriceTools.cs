using System.ComponentModel;
using System.Globalization;
using CheapHours.Assistant.Api;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace CheapHours.Assistant.McpServer.Tools;

/// <summary><c>get_price_outlook</c>: read-only, on the read key.</summary>
[McpServerToolType]
internal static class PriceTools
{
    /// <summary>The bidding zone CheapHours plans in.</summary>
    public const string Zone = "DE-LU";

    /// <summary>The longest range one call summarises.</summary>
    public static readonly TimeSpan MaxRange = TimeSpan.FromDays(7);

    /// <summary>The range when <c>to</c> is not given: today and tomorrow once tomorrow is published.</summary>
    public static readonly TimeSpan DefaultRange = TimeSpan.FromHours(36);

    /// <summary>Seven days are 672 slots, 4 pages of 200; one more page is margin.</summary>
    public const int MaxPages = 5;

    [McpServerTool(Name = "get_price_outlook", Title = "Get price outlook", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description(
        "Summarises the day-ahead electricity prices of zone DE-LU over a range of at most 7 days: the lowest, highest " +
        "and average price in ct/kWh, the three cheapest and the three dearest windows of windowHours hours (they do not " +
        "overlap) and any 15-minute slots without a price yet. By default from now for 36 hours. Times are UTC with " +
        "Berlin time. Reads only; changes nothing.")]
    public static async Task<CallToolResult> GetPriceOutlook(
        CheapHoursReadClient cheapHours,
        TimeProvider timeProvider,
        CancellationToken cancellationToken,
        [Description("Start of the range: ISO 8601 with 'Z' or an offset, for example 2026-12-02T00:00:00Z. Default: now.")] string? from = null,
        [Description("End of the range (exclusive): ISO 8601 with 'Z' or an offset. Default: 36 hours after 'from'. At most 7 days after 'from'.")] string? to = null,
        [Description("Length of the cheapest and dearest windows in whole hours, 1 to 12. Default: 1.")] int windowHours = 1)
    {
        if (!ToolArguments.TryInRange(windowHours, 1, 12, nameof(windowHours), out var error)
            || !ToolArguments.TryOptionalUtcTime(from, nameof(from), out var fromTime, out error)
            || !ToolArguments.TryOptionalUtcTime(to, nameof(to), out var toTime, out error))
        {
            return error;
        }

        var start = fromTime ?? PriceOutlook.Floor(timeProvider.GetUtcNow());
        var end = toTime ?? start + DefaultRange;
        if (end <= start)
        {
            return ToolResults.InvalidArgument(nameof(to), $"must be after 'from' ({ToolText.Utc(start)}); got {ToolText.Utc(end)}.");
        }

        if (end - start > MaxRange)
        {
            return ToolResults.InvalidArgument(
                nameof(to),
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"the range may be at most 7 days; {ToolText.Utc(start)} to {ToolText.Utc(end)} is {(end - start).TotalDays:0.#} days."));
        }

        var result = await Paging.ReadAllAsync<PriceSlot>(
            cursor => cheapHours.ListPricesAsync(Zone, start, end, cursor, Paging.PageSize, cancellationToken), MaxPages).ConfigureAwait(false);
        if (result is ApiResult<AllPages<PriceSlot>>.Failed failed)
        {
            return ToolResults.Problem(failed.Problem);
        }

        var (slots, cut) = ((ApiResult<AllPages<PriceSlot>>.Ok)result).Value;
        var range = $"{ToolText.When(start)} to {ToolText.When(end)}";
        if (slots.Count == 0)
        {
            return ToolResults.Success([$"No day-ahead prices are published for {Zone} from {range} yet."]);
        }

        return ToolResults.Success(Lines(PriceOutlook.From(slots, start, end, windowHours), range, windowHours, cut));
    }

    private static IEnumerable<string> Lines(PriceOutlook outlook, string range, int windowHours, bool cut)
    {
        var invariant = CultureInfo.InvariantCulture;
        yield return string.Create(invariant, $"Day-ahead prices for {Zone} from {range}: {outlook.PricedSlots} priced 15-minute slots.");
        yield return $"Lowest {ToolText.CtPerKwh(outlook.LowEurPerMwh!.Value)}, highest {ToolText.CtPerKwh(outlook.HighEurPerMwh!.Value)}, " +
            $"average {ToolText.CtPerKwh(outlook.AverageEurPerMwh!.Value)}.";

        var label = string.Create(invariant, $"{windowHours}-hour");
        if (outlook.Cheapest.Count == 0)
        {
            yield return $"No {label} window has a price for every one of its slots.";
        }
        else
        {
            yield return $"Cheapest {label} windows:";
            foreach (var line in Numbered(outlook.Cheapest))
            {
                yield return line;
            }

            yield return $"Dearest {label} windows:";
            foreach (var line in Numbered(outlook.Dearest))
            {
                yield return line;
            }
        }

        if (outlook.MissingSlots > 0 && outlook.FirstMissingStart is { } firstMissing)
        {
            yield return string.Create(
                invariant,
                $"{outlook.MissingSlots} slots of the range have no price yet, the first from {ToolText.When(firstMissing)}.");
        }

        if (cut)
        {
            yield return string.Create(invariant, $"Only the first {MaxPages} pages of prices were read; the summary may miss later slots.");
        }
    }

    private static IEnumerable<string> Numbered(IReadOnlyList<PriceWindow> windows) =>
        windows.Select((w, i) => string.Create(
            CultureInfo.InvariantCulture,
            $"{i + 1}. {ToolText.Span(w.Start, w.End)}: average {ToolText.CtPerKwh(w.AverageEurPerMwh)}"));
}
