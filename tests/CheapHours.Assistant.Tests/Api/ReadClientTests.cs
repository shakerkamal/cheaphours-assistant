using CheapHours.Assistant.Api;

namespace CheapHours.Assistant.Tests.Api;

/// <summary>Each read call sends its documented request and parses its documented answer.</summary>
public sealed class ReadClientTests : IDisposable
{
    private static readonly DateTimeOffset BerlinMorning = new(2026, 11, 28, 7, 0, 0, TimeSpan.FromHours(1));
    private readonly CheapHoursFake _fake = new();

    [Fact]
    public async Task Devices_are_listed_one_page_at_a_time()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.Answer("GET", "/v1/devices", 200, "devices-page1")
            .AnswerWithQuery("GET", "/v1/devices", "cursor", "c2", 200, "devices-page2");
        using var api = ApiHarness.For(_fake);

        var first = (await api.Read.ListDevicesAsync(limit: 1, cancellationToken: ct)).Value();
        var second = (await api.Read.ListDevicesAsync(first.NextCursor, 1, ct)).Value();

        Assert.Equal("c2", first.NextCursor);
        Assert.Equal("dev_charger1", Assert.Single(first.Data).Id.Value);
        Assert.Null(second.NextCursor);
        var car = Assert.Single(second.Data);
        Assert.Equal(DeviceType.Vehicle, car.Type);
        Assert.Equal(60000, car.BatteryCapacityWh);
        Assert.Null(car.LastReading);
        Assert.Equal("c2", _fake.Requests[1].Query["cursor"]);
        Assert.Equal("1", _fake.Requests[1].Query["limit"]);
        Assert.False(_fake.Requests[0].Query.ContainsKey("cursor"));
    }

    [Fact]
    public async Task A_device_is_read()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.Answer("GET", "/v1/devices/dev_charger1", 200, "device");
        using var api = ApiHarness.For(_fake);

        var device = (await api.Read.GetDeviceAsync(DeviceId.Parse("dev_charger1"), ct)).Value();

        Assert.Equal(DeviceStatus.Available, device.Status);
        Assert.Equal<Capability>([Capability.ReadTelemetry, Capability.StartStop, Capability.SetPowerLimit], device.Capabilities);
        Assert.Equal(11000, device.MaxPowerW);
        Assert.Null(device.LastReading!.PowerW);
        Assert.Equal(123456, device.LastReading.EnergyWh);
    }

    [Fact]
    public async Task Telemetry_is_requested_in_UTC()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.Answer("GET", "/v1/devices/dev_car1/telemetry", 200, "telemetry");
        using var api = ApiHarness.For(_fake);

        var page = (await api.Read.GetDeviceTelemetryAsync(DeviceId.Parse("dev_car1"), BerlinMorning, BerlinMorning.AddHours(1), cancellationToken: ct)).Value();

        Assert.Equal(41.5m, Assert.Single(page.Data).SocPercent);
        Assert.Equal("2026-11-28T06:00:00Z", _fake.Requests[0].Query["from"]);
        Assert.Equal("2026-11-28T07:00:00Z", _fake.Requests[0].Query["to"]);
    }

    [Fact]
    public async Task Prices_from_a_Berlin_time_are_requested_from_its_UTC_instant()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.Answer("GET", "/v1/prices", 200, "prices");
        using var api = ApiHarness.For(_fake);

        var page = (await api.Read.ListPricesAsync("DE-LU", BerlinMorning, BerlinMorning.AddDays(1), cancellationToken: ct)).Value();

        Assert.Equal<decimal>([87.31m, -4.2m], page.Data.Select(p => p.PriceEurPerMwh));
        Assert.Equal(TimeSpan.Zero, page.Data[0].Start.Offset);
        Assert.Equal("DE-LU", _fake.Requests[0].Query["zone"]);
        Assert.Equal("2026-11-28T06:00:00Z", _fake.Requests[0].Query["from"]);
        Assert.Equal("2026-11-29T06:00:00Z", _fake.Requests[0].Query["to"]);
    }

    [Fact]
    public async Task Goals_are_listed_with_their_current_plan()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.Answer("GET", "/v1/goals", 200, "goals");
        using var api = ApiHarness.For(_fake);

        var goals = (await api.Read.ListGoalsAsync(cancellationToken: ct)).Value().Data;

        Assert.Equal(["goal_7", "goal_6"], goals.Select(g => g.Id.Value));
        var open = goals[0];
        Assert.Equal(PlanStatus.Draft, open.CurrentPlan.Status);
        Assert.Null(open.CancelledAt);
    }

    [Fact]
    public async Task Creating_a_goal_returns_the_goal_and_its_draft()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.Answer("POST", "/v1/goals", 201, "goal-created");
        using var api = ApiHarness.For(_fake);

        var created = (await api.Read.CreateGoalAsync(NewGoal(), IdempotencyKey.New(), ct)).Value();

        Assert.Equal("plan_8812", created.Plan.Id.Value);
        Assert.Equal(new DateTimeOffset(2026, 11, 29, 6, 0, 0, TimeSpan.Zero), created.Goal.DepartureAt);
        Assert.Equal(2, created.Plan.Slots.Count);
        Assert.Equal(3.12m, created.Plan.ExpectedCostEur);
        var body = _fake.Requests[0].Body!;
        Assert.Contains("\"vehicleDeviceId\":\"dev_car1\"", body, StringComparison.Ordinal);
        Assert.Contains("\"departureAt\":\"2026-11-29T06:00:00Z\"", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_repeated_create_sends_the_same_idempotency_key()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.Answer("POST", "/v1/goals", 201, "goal-created");
        using var api = ApiHarness.For(_fake);
        var key = IdempotencyKey.New();

        await api.Read.CreateGoalAsync(NewGoal(), key, ct);
        await api.Read.CreateGoalAsync(NewGoal(), key, ct);

        Assert.All(_fake.Requests, r => Assert.Equal(key.Value, r.Header("Idempotency-Key")));
        Assert.Equal(2, _fake.Requests.Count);
        Assert.Equal(_fake.Requests[0].Body, _fake.Requests[1].Body);
    }

    [Fact]
    public async Task Changing_a_goal_sends_only_what_changes()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.Answer("PATCH", "/v1/goals/goal_7", 200, "goal-updated");
        using var api = ApiHarness.For(_fake);

        var updated = (await api.Read.UpdateGoalAsync(GoalId.Parse("goal_7"), new UpdateGoalRequest(TargetSocPercent: 90), ct)).Value();

        Assert.Equal(90, updated.Plan.ProposedTargetSocPercent);
        Assert.Equal("""{"targetSocPercent":90}""", _fake.Requests[0].Body);
        Assert.Null(_fake.Requests[0].Header("Idempotency-Key"));
    }

    [Fact]
    public async Task A_goals_plan_is_read_from_its_path()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.Answer("GET", "/v1/goals/goal_7/plan", 200, "plan");
        using var api = ApiHarness.For(_fake);

        var plan = (await api.Read.GetGoalPlanAsync(GoalId.Parse("goal_7"), ct)).Value();

        Assert.Equal("/v1/goals/goal_7/plan", _fake.Requests[0].Path);
        Assert.Equal(PlanStatus.Draft, plan.Status);
        Assert.True(plan.PricesComplete);
        Assert.Null(plan.ProposedDepartureAt);
    }

    [Fact]
    public async Task A_command_is_read_with_its_history()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.Answer("GET", "/v1/commands/cmd_42", 200, "command");
        using var api = ApiHarness.For(_fake);

        var command = (await api.Read.GetCommandAsync(CommandId.Parse("cmd_42"), ct)).Value();

        Assert.Equal(CommandType.SetPowerLimit, command.Type);
        Assert.Equal(7400, command.Parameters!.MaxPowerW);
        Assert.Equal<CommandState>([CommandState.Pending, CommandState.Confirmed], command.History.Select(h => h.State));
        Assert.Equal("ocpp-17", command.History[1].VendorRef);
    }

    [Fact]
    public async Task Savings_are_read_for_a_range()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.Answer("GET", "/v1/savings", 200, "savings");
        using var api = ApiHarness.For(_fake);

        var savings = (await api.Read.GetSavingsAsync(BerlinMorning.AddDays(-27), BerlinMorning, ct)).Value();

        Assert.Equal(12, savings.Sessions);
        Assert.Equal(17.55m, savings.SavingsEur);
        Assert.Equal("2026-11-01T06:00:00Z", _fake.Requests[0].Query["from"]);
    }

    [Fact]
    public async Task A_refused_read_key_names_its_setting_and_not_the_key()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.AnswerProblem("GET", "/v1/devices", 401, "unauthorized", "A valid API key is required.");
        using var api = ApiHarness.For(_fake);

        var problem = (await api.Read.ListDevicesAsync(cancellationToken: ct)).Problem();

        Assert.Equal(ProblemKind.Unauthorized, problem.Kind);
        Assert.Equal(CheapHoursApiOptions.ReadApiKeySetting, problem.KeySetting);
        Assert.DoesNotContain(api.ReadKey, problem.ToString(), StringComparison.Ordinal);
    }

    public void Dispose() => _fake.Dispose();

    private static CreateGoalRequest NewGoal() =>
        new(DeviceId.Parse("dev_car1"), DeviceId.Parse("dev_charger1"), 80, new DateTimeOffset(2026, 11, 29, 7, 0, 0, TimeSpan.FromHours(1)));
}
