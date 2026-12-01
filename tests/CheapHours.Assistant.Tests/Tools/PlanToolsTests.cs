using System.Text.Json;
using CheapHours.Assistant.Api;
using CheapHours.Assistant.McpServer.Tools;
using CheapHours.Assistant.Tests.Api;

namespace CheapHours.Assistant.Tests.Tools;

/// <summary><c>propose_charging_plan</c> through a real MCP client against the faked CheapHours.</summary>
public sealed class PlanToolsTests : IDisposable
{
    private static readonly DateTimeOffset Departure = new(2026, 12, 2, 6, 0, 0, TimeSpan.Zero);
    private readonly CheapHoursFake _fake = new();

    [Fact]
    public async Task A_new_goal_is_posted_once_with_its_body_and_an_idempotency_key_on_the_read_key()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.AnswerBody("POST", "/v1/goals", 201, "application/json", Created(TwoRuns()));
        await using var harness = await McpToolHarness.StartAsync(_fake, cancellationToken: ct);

        var result = await harness.CallAsync("propose_charging_plan", NewGoal(departureAt: "2026-12-02T07:00:00+01:00"), ct);

        Assert.False(result.IsError, result.Text);
        var request = Assert.Single(harness.Requests);
        Assert.Equal("POST", request.Method);
        Assert.Equal("/v1/goals", request.Path);
        Assert.Equal(
            """{"vehicleDeviceId":"dev_car1","chargerDeviceId":"dev_charger1","targetSocPercent":80,"departureAt":"2026-12-02T06:00:00Z"}""",
            request.Body);
        Assert.False(string.IsNullOrEmpty(request.Header("Idempotency-Key")));
        Assert.Equal(harness.ReadKey, request.Header("X-Api-Key"));
        Assert.DoesNotContain(harness.ExecuteKey, string.Join('\n', request.Headers.Values), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_draft_for_a_new_goal_gives_ids_expiry_runs_costs_and_savings_and_says_nothing_changes_yet()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.AnswerBody("POST", "/v1/goals", 201, "application/json", Created(TwoRuns()));
        await using var harness = await McpToolHarness.StartAsync(_fake, cancellationToken: ct);

        var result = await harness.CallAsync("propose_charging_plan", NewGoal(), ct);

        Assert.Equal(
            """
            Draft plan plan_8812, version 1, for goal goal_7: status Draft, expires 2026-12-01T20:10:00Z (Berlin 21:10, Tue 1 Dec).
            Goal: charge dev_car1 on dev_charger1 to 80 % by 2026-12-02T06:00:00Z (Berlin 07:00, Wed 2 Dec).
            Charging runs (2):
            - 2026-12-02T01:00:00Z–2026-12-02T02:00:00Z (Berlin 02:00–03:00, Wed 2 Dec) at 11 kW, about 11 kWh
            - 2026-12-02T03:30:00Z–2026-12-02T04:00:00Z (Berlin 04:30–05:00, Wed 2 Dec) at 7.4 kW, about 3.7 kWh
            Expected cost 3.12 EUR; charging on arrival would cost 5.40 EUR; savings 2.28 EUR.
            Nothing changes on any device until the user confirms this plan before it expires.
            """.ReplaceLineEndings("\n"),
            result.Text);
    }

    [Fact]
    public async Task Changing_a_goal_patches_only_the_target_and_gives_the_new_version()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.Answer("PATCH", "/v1/goals/goal_7", 200, "goal-updated");
        await using var harness = await McpToolHarness.StartAsync(_fake, cancellationToken: ct);

        var result = await harness.CallAsync(
            "propose_charging_plan", new Dictionary<string, object?> { ["goalId"] = "goal_7", ["targetSocPercent"] = 90 }, ct);

        Assert.False(result.IsError, result.Text);
        var request = Assert.Single(harness.Requests);
        Assert.Equal("PATCH", request.Method);
        Assert.Equal("/v1/goals/goal_7", request.Path);
        Assert.Equal("""{"targetSocPercent":90}""", request.Body);
        Assert.Equal(harness.ReadKey, request.Header("X-Api-Key"));
        Assert.StartsWith("Changed draft plan plan_8812, version 2, for goal goal_7", result.Text, StringComparison.Ordinal);
        Assert.Contains("Proposed target: 90 % (now 80 %).", result.Text, StringComparison.Ordinal);
        Assert.Contains(PlanTools.NothingChanges, result.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_draft_that_misses_the_target_with_incomplete_prices_says_both()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.AnswerBody("POST", "/v1/goals", 201, "application/json", Created(TwoRuns() with { TargetMissed = true, PricesComplete = false }));
        await using var harness = await McpToolHarness.StartAsync(_fake, cancellationToken: ct);

        var result = await harness.CallAsync("propose_charging_plan", NewGoal(), ct);

        Assert.Contains("the target cannot be reached by the departure", result.Text, StringComparison.Ordinal);
        Assert.Contains("some slots before the departure have no price yet", result.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CheapHours_refusing_the_goal_is_a_tool_error_with_title_and_detail()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.AnswerProblem(
            "POST", "/v1/goals", 422, "unprocessable", "The request is well formed but cannot be carried out.",
            "The departure is in the past.", "00-goal-01");
        await using var harness = await McpToolHarness.StartAsync(_fake, cancellationToken: ct);

        var result = await harness.CallAsync("propose_charging_plan", NewGoal(), ct);

        Assert.True(result.IsError);
        Assert.Contains("CheapHours answered 422: The request is well formed but cannot be carried out.", result.Text, StringComparison.Ordinal);
        Assert.Contains("The departure is in the past.", result.Text, StringComparison.Ordinal);
        Assert.Contains("Trace id: 00-goal-01", result.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_malformed_field_is_a_tool_error_with_the_field_error_for_departureAt()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.AnswerProblem(
            "POST", "/v1/goals", 400, "validation", "The request is malformed.",
            errors: new Dictionary<string, string[]> { ["departureAt"] = ["Must be a UTC time."] });
        await using var harness = await McpToolHarness.StartAsync(_fake, cancellationToken: ct);

        var result = await harness.CallAsync("propose_charging_plan", NewGoal(), ct);

        Assert.True(result.IsError);
        Assert.Contains("Field errors:\n- departureAt: Must be a UTC time.", result.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Devices_already_claimed_by_an_open_goal_pass_on_the_conflict()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.AnswerProblem(
            "POST", "/v1/goals", 409, "conflict", "The request conflicts with the resource's current state.",
            "The vehicle already has an open goal (goal_6).");
        await using var harness = await McpToolHarness.StartAsync(_fake, cancellationToken: ct);

        var result = await harness.CallAsync("propose_charging_plan", NewGoal(), ct);

        Assert.True(result.IsError);
        Assert.Contains("The vehicle already has an open goal (goal_6).", result.Text, StringComparison.Ordinal);
    }

    public static TheoryData<string, object?, string> BadArguments() => new()
    {
        { "chargerDeviceId", null, "chargerDeviceId" },
        { "departureAt", "2026-12-02T07:00", "departureAt" },
        { "targetSocPercent", 120, "targetSocPercent" },
        { "targetSocPercent", null, "targetSocPercent" },
        { "vehicleDeviceId", "car1", "vehicleDeviceId" },
    };

    [Theory]
    [MemberData(nameof(BadArguments))]
    public async Task A_missing_or_invalid_argument_for_a_new_goal_is_refused_naming_it_and_nothing_is_sent(
        string argument, object? value, string named)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var harness = await McpToolHarness.StartAsync(_fake, cancellationToken: ct);
        var args = NewGoal();
        args[argument] = value;

        var result = await harness.CallAsync("propose_charging_plan", args, ct);

        Assert.True(result.IsError);
        Assert.Contains($"'{named}'", result.Text, StringComparison.Ordinal);
        Assert.Contains(ToolResults.NothingSent, result.Text, StringComparison.Ordinal);
        Assert.Empty(harness.Requests);
    }

    [Theory]
    [InlineData(null, null, "goalId")]
    [InlineData("dev_car1", 90, "vehicleDeviceId")]
    [InlineData(null, 0, "targetSocPercent")]
    public async Task A_change_without_a_new_value_or_with_devices_is_refused_and_nothing_is_sent(string? vehicle, int? target, string named)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var harness = await McpToolHarness.StartAsync(_fake, cancellationToken: ct);

        var result = await harness.CallAsync(
            "propose_charging_plan",
            new Dictionary<string, object?> { ["goalId"] = "goal_7", ["vehicleDeviceId"] = vehicle, ["targetSocPercent"] = target },
            ct);

        Assert.True(result.IsError);
        Assert.Contains($"'{named}'", result.Text, StringComparison.Ordinal);
        Assert.Empty(harness.Requests);
    }

    public void Dispose() => _fake.Dispose();

    private static Dictionary<string, object?> NewGoal(string departureAt = "2026-12-02T06:00:00Z") => new()
    {
        ["vehicleDeviceId"] = "dev_car1",
        ["chargerDeviceId"] = "dev_charger1",
        ["targetSocPercent"] = 80,
        ["departureAt"] = departureAt,
    };

    private static Plan TwoRuns()
    {
        var at = Departure.AddHours(-5);
        return new Plan(
            PlanId.Parse("plan_8812"),
            GoalId.Parse("goal_7"),
            1,
            PlanStatus.Draft,
            [
                new PlanSlot(at, at.AddMinutes(15), 11000),
                new PlanSlot(at.AddMinutes(15), at.AddMinutes(30), 11000),
                new PlanSlot(at.AddMinutes(30), at.AddMinutes(45), 11000),
                new PlanSlot(at.AddMinutes(45), at.AddMinutes(60), 11000),
                new PlanSlot(at.AddMinutes(150), at.AddMinutes(165), 7400),
                new PlanSlot(at.AddMinutes(165), at.AddMinutes(180), 7400),
            ],
            3.12m,
            5.4m,
            2.28m,
            TargetMissed: false,
            PricesComplete: true,
            ExpiresAt: new DateTimeOffset(2026, 12, 1, 20, 10, 0, TimeSpan.Zero));
    }

    private static string Created(Plan plan) => JsonSerializer.Serialize(
        new GoalCreated(
            new Goal(GoalId.Parse("goal_7"), DeviceId.Parse("dev_car1"), DeviceId.Parse("dev_charger1"), 80, Departure, CancelledAt: null),
            plan),
        CheapHoursJson.Options);
}
