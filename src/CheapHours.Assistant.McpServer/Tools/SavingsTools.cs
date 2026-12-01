using System.ComponentModel;
using System.Globalization;
using CheapHours.Assistant.Api;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace CheapHours.Assistant.McpServer.Tools;

/// <summary><c>explain_savings</c>: read-only, on the read key.</summary>
[McpServerToolType]
internal static class SavingsTools
{
    /// <summary>The period when <c>from</c> is not given.</summary>
    public static readonly TimeSpan DefaultPeriod = TimeSpan.FromDays(30);

    public const string Baseline =
        "Savings are measured against charging on arrival: charging straight away instead of in the planned slots.";

    [McpServerTool(Name = "explain_savings", Title = "Explain savings", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description(
        "Reports what planned charging saved over a period, counting goals whose departure falls in it: the number of " +
        "charging sessions, the planned cost, the cost of charging on arrival and the savings in euros. By default the " +
        "last 30 days. Reads only; changes nothing.")]
    public static async Task<CallToolResult> ExplainSavings(
        CheapHoursReadClient cheapHours,
        TimeProvider timeProvider,
        CancellationToken cancellationToken,
        [Description("Start of the period: ISO 8601 with 'Z' or an offset. Default: 30 days before 'to'.")] string? from = null,
        [Description("End of the period: ISO 8601 with 'Z' or an offset. Default: now.")] string? to = null)
    {
        if (!ToolArguments.TryOptionalUtcTime(from, nameof(from), out var fromTime, out var error)
            || !ToolArguments.TryOptionalUtcTime(to, nameof(to), out var toTime, out error))
        {
            return error;
        }

        var end = toTime ?? timeProvider.GetUtcNow().ToUniversalTime();
        var start = fromTime ?? end - DefaultPeriod;
        if (end <= start)
        {
            return ToolResults.InvalidArgument(nameof(to), $"must be after 'from' ({ToolText.Utc(start)}); got {ToolText.Utc(end)}.");
        }

        return await cheapHours.GetSavingsAsync(start, end, cancellationToken).ConfigureAwait(false) switch
        {
            ApiResult<Savings>.Ok ok => ToolResults.Success(Lines(ok.Value)),
            ApiResult<Savings>.Failed failed => ToolResults.Problem(failed.Problem),
            _ => throw new InvalidOperationException("Unknown result."),
        };
    }

    private static IEnumerable<string> Lines(Savings savings)
    {
        var period = $"from {ToolText.When(savings.From)} to {ToolText.When(savings.To)}";
        if (savings.Sessions == 0)
        {
            yield return $"No confirmed charging departed {period}, so there are no savings to count.";
            yield break;
        }

        yield return string.Create(
            CultureInfo.InvariantCulture,
            $"{savings.Sessions} charging {(savings.Sessions == 1 ? "session" : "sessions")} departed {period}.");
        yield return $"Planned cost {ToolText.Euros(savings.PlannedCostEur)}; charging on arrival would have cost " +
            $"{ToolText.Euros(savings.ArrivalCostEur)}; saved {ToolText.Euros(savings.SavingsEur)}.";
        yield return Baseline;
    }
}
