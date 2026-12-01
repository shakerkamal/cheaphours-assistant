using CheapHours.Assistant.Api;
using CheapHours.Assistant.McpServer.Tools;
using CheapHours.Assistant.Tests.Api;

namespace CheapHours.Assistant.Tests.Tools;

/// <summary><c>explain_savings</c> through a real MCP client against the faked CheapHours.</summary>
public sealed class SavingsToolsTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private readonly CheapHoursFake _fake = new();

    [Fact]
    public async Task Savings_in_a_month_give_sessions_the_three_amounts_and_the_comparison()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.AnswerBody("GET", "/v1/savings", 200, "application/json", Savings(sessions: 4, 6.2m, 9.8m, 3.6m));
        await using var harness = await McpToolHarness.StartAsync(_fake, now: Now, cancellationToken: ct);

        var result = await harness.CallAsync("explain_savings", cancellationToken: ct);

        Assert.False(result.IsError, result.Text);
        Assert.Equal(
            """
            4 charging sessions departed from 2026-11-01T12:00:00Z (Berlin 13:00, Sun 1 Nov) to 2026-12-01T12:00:00Z (Berlin 13:00, Tue 1 Dec).
            Planned cost 6.20 EUR; charging on arrival would have cost 9.80 EUR; saved 3.60 EUR.
            Savings are measured against charging on arrival: charging straight away instead of in the planned slots.
            """.ReplaceLineEndings("\n"),
            result.Text);
    }

    [Fact]
    public async Task By_default_the_period_is_the_30_days_before_now_on_the_read_key()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.AnswerBody("GET", "/v1/savings", 200, "application/json", Savings(sessions: 4, 6.2m, 9.8m, 3.6m));
        await using var harness = await McpToolHarness.StartAsync(_fake, now: Now, cancellationToken: ct);

        await harness.CallAsync("explain_savings", cancellationToken: ct);

        var request = Assert.Single(harness.Requests);
        Assert.Equal("2026-11-01T12:00:00Z", request.Query["from"]);
        Assert.Equal("2026-12-01T12:00:00Z", request.Query["to"]);
        Assert.Equal(harness.ReadKey, request.Header("X-Api-Key"));
        Assert.DoesNotContain(harness.ExecuteKey, string.Join('\n', request.Headers.Values), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_given_period_is_sent_in_UTC()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.AnswerBody("GET", "/v1/savings", 200, "application/json", Savings(sessions: 1, 1m, 2m, 1m));
        await using var harness = await McpToolHarness.StartAsync(_fake, now: Now, cancellationToken: ct);

        var result = await harness.CallAsync(
            "explain_savings", new Dictionary<string, object?> { ["from"] = "2026-11-01T00:00:00+01:00", ["to"] = "2026-11-08T00:00:00+01:00" }, ct);

        Assert.Contains("1 charging session departed", result.Text, StringComparison.Ordinal);
        var request = Assert.Single(harness.Requests);
        Assert.Equal("2026-10-31T23:00:00Z", request.Query["from"]);
        Assert.Equal("2026-11-07T23:00:00Z", request.Query["to"]);
    }

    [Fact]
    public async Task No_sessions_are_said_plainly_and_are_not_an_error()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.AnswerBody("GET", "/v1/savings", 200, "application/json", Savings(sessions: 0, 0m, 0m, 0m));
        await using var harness = await McpToolHarness.StartAsync(_fake, now: Now, cancellationToken: ct);

        var result = await harness.CallAsync("explain_savings", cancellationToken: ct);

        Assert.False(result.IsError);
        Assert.StartsWith("No confirmed charging departed from 2026-11-01T12:00:00Z", result.Text, StringComparison.Ordinal);
        Assert.DoesNotContain(SavingsTools.Baseline, result.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_rejected_key_is_a_tool_error_naming_the_read_keys_setting_and_containing_no_key()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.AnswerProblem("GET", "/v1/savings", 401, "unauthorized", "A valid API key is required.");
        await using var harness = await McpToolHarness.StartAsync(_fake, now: Now, cancellationToken: ct);

        var result = await harness.CallAsync("explain_savings", cancellationToken: ct);

        Assert.True(result.IsError);
        Assert.Contains(CheapHoursApiOptions.ReadApiKeySetting, result.Text, StringComparison.Ordinal);
        Assert.DoesNotContain(harness.ReadKey, result.Text, StringComparison.Ordinal);
        Assert.DoesNotContain(harness.ExecuteKey, result.Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("2026-11-08T00:00:00Z", "2026-11-01T00:00:00Z", "to")]
    [InlineData("2026-11-01", null, "from")]
    public async Task A_bad_period_is_refused_naming_the_argument_and_nothing_is_sent(string from, string? to, string named)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var harness = await McpToolHarness.StartAsync(_fake, now: Now, cancellationToken: ct);

        var result = await harness.CallAsync("explain_savings", new Dictionary<string, object?> { ["from"] = from, ["to"] = to }, ct);

        Assert.True(result.IsError);
        Assert.Contains($"'{named}'", result.Text, StringComparison.Ordinal);
        Assert.Empty(harness.Requests);
    }

    public void Dispose() => _fake.Dispose();

    private static string Savings(int sessions, decimal planned, decimal arrival, decimal saved) =>
        System.Text.Json.JsonSerializer.Serialize(
            new Savings(Now.AddDays(-30), Now, sessions, planned, arrival, saved), CheapHoursJson.Options);
}
