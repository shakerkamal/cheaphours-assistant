using System.Text.Json;
using CheapHours.Assistant.Api;
using CheapHours.Assistant.Tests.Api;

namespace CheapHours.Assistant.Tests.Tools;

/// <summary><c>get_price_outlook</c> through a real MCP client against the faked CheapHours.</summary>
public sealed class PriceToolsTests : IDisposable
{
    private static readonly DateTimeOffset Day = new(2026, 12, 2, 0, 0, 0, TimeSpan.Zero);
    private readonly CheapHoursFake _fake = new();

    [Fact]
    public async Task A_day_of_prices_names_the_cheapest_hour_with_Berlin_time_in_less_text_than_the_slots()
    {
        var ct = TestContext.Current.CancellationToken;
        var body = PricesJson(PriceOutlookTests.Prices(Day, 96, i => i is >= 8 and < 12 ? 20m : 100m + i));
        _fake.AnswerBody("GET", "/v1/prices", 200, "application/json", body);
        await using var harness = await McpToolHarness.StartAsync(_fake, cancellationToken: ct);

        var result = await harness.CallAsync(
            "get_price_outlook", new Dictionary<string, object?> { ["from"] = "2026-12-02T00:00:00Z", ["to"] = "2026-12-03T00:00:00Z" }, ct);

        Assert.False(result.IsError, result.Text);
        Assert.Contains("96 priced 15-minute slots", result.Text, StringComparison.Ordinal);
        Assert.Contains(
            "Cheapest 1-hour windows:\n1. 2026-12-02T02:00:00Z–2026-12-02T03:00:00Z (Berlin 03:00–04:00, Wed 2 Dec): average 2.00 ct/kWh",
            result.Text,
            StringComparison.Ordinal);
        Assert.Contains("Lowest 2.00 ct/kWh, highest 19.50 ct/kWh", result.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("no price yet", result.Text, StringComparison.Ordinal);
        Assert.True(result.Text.Length < body.Length / 5, $"{result.Text.Length} characters for {body.Length} of slots.");

        var request = Assert.Single(harness.Requests);
        Assert.Equal("DE-LU", request.Query["zone"]);
        Assert.Equal("2026-12-02T00:00:00Z", request.Query["from"]);
        Assert.Equal("2026-12-03T00:00:00Z", request.Query["to"]);
        Assert.Equal(harness.ReadKey, request.Header("X-Api-Key"));
    }

    [Fact]
    public async Task By_default_the_range_is_from_now_floored_to_15_minutes_for_36_hours()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.AnswerBody("GET", "/v1/prices", 200, "application/json", PricesJson(PriceOutlookTests.Prices(Day.AddHours(10), 56, _ => 90m)));
        await using var harness = await McpToolHarness.StartAsync(_fake, now: Day.AddHours(10).AddMinutes(7), cancellationToken: ct);

        var result = await harness.CallAsync("get_price_outlook", cancellationToken: ct);

        Assert.False(result.IsError, result.Text);
        var request = Assert.Single(harness.Requests);
        Assert.Equal("2026-12-02T10:00:00Z", request.Query["from"]);
        Assert.Equal("2026-12-03T22:00:00Z", request.Query["to"]);
        Assert.Contains("88 slots of the range have no price yet, the first from 2026-12-03T00:00:00Z", result.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Prices_over_two_pages_are_all_read()
    {
        var ct = TestContext.Current.CancellationToken;
        var all = PriceOutlookTests.Prices(Day, 96 * 3, _ => 80m);
        _fake.AnswerBody("GET", "/v1/prices", 200, "application/json", PricesJson(all.Take(200), "p2"))
            .AnswerWithQueryBody("GET", "/v1/prices", "cursor", "p2", PricesJson(all.Skip(200)));
        await using var harness = await McpToolHarness.StartAsync(_fake, cancellationToken: ct);

        var result = await harness.CallAsync(
            "get_price_outlook", new Dictionary<string, object?> { ["from"] = "2026-12-02T00:00:00Z", ["to"] = "2026-12-05T00:00:00Z", ["windowHours"] = 3 }, ct);

        Assert.Contains("288 priced 15-minute slots", result.Text, StringComparison.Ordinal);
        Assert.Contains("Cheapest 3-hour windows:", result.Text, StringComparison.Ordinal);
        Assert.Equal(2, harness.Requests.Count);
    }

    [Fact]
    public async Task No_published_prices_are_said_plainly_and_are_not_an_error()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.AnswerBody("GET", "/v1/prices", 200, "application/json", """{"data":[],"nextCursor":null}""");
        await using var harness = await McpToolHarness.StartAsync(_fake, cancellationToken: ct);

        var result = await harness.CallAsync(
            "get_price_outlook", new Dictionary<string, object?> { ["from"] = "2026-12-02T00:00:00Z" }, ct);

        Assert.False(result.IsError);
        Assert.StartsWith("No day-ahead prices are published for DE-LU from 2026-12-02T00:00:00Z", result.Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("2026-12-02T00:00:00Z", "2026-12-09T00:15:00Z", 1, "to")]
    [InlineData("2026-12-02T00:00:00Z", "2026-12-02T00:00:00Z", 1, "to")]
    [InlineData("2026-12-02T00:00:00Z", "2026-12-01T00:00:00Z", 1, "to")]
    [InlineData("2026-12-02T00:00", null, 1, "from")]
    [InlineData("2026-12-02T00:00:00Z", null, 13, "windowHours")]
    [InlineData("2026-12-02T00:00:00Z", null, 0, "windowHours")]
    public async Task A_bad_range_or_window_is_refused_naming_the_argument_and_nothing_is_sent(string from, string? to, int windowHours, string argument)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var harness = await McpToolHarness.StartAsync(_fake, cancellationToken: ct);

        var result = await harness.CallAsync(
            "get_price_outlook", new Dictionary<string, object?> { ["from"] = from, ["to"] = to, ["windowHours"] = windowHours }, ct);

        Assert.True(result.IsError);
        Assert.Contains($"'{argument}'", result.Text, StringComparison.Ordinal);
        Assert.Empty(harness.Requests);
    }

    [Fact]
    public async Task Exactly_seven_days_is_allowed()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.AnswerBody("GET", "/v1/prices", 200, "application/json", """{"data":[],"nextCursor":null}""");
        await using var harness = await McpToolHarness.StartAsync(_fake, cancellationToken: ct);

        var result = await harness.CallAsync(
            "get_price_outlook", new Dictionary<string, object?> { ["from"] = "2026-12-02T00:00:00Z", ["to"] = "2026-12-09T00:00:00Z" }, ct);

        Assert.False(result.IsError, result.Text);
    }

    public void Dispose() => _fake.Dispose();

    private static string PricesJson(IEnumerable<PriceSlot> slots, string? nextCursor = null) =>
        JsonSerializer.Serialize(new Page<PriceSlot>([.. slots], nextCursor), CheapHoursJson.Options);
}
