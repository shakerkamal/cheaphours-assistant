using CheapHours.Assistant.Api;

namespace CheapHours.Assistant.Tests.Api;

/// <summary>The three execute calls, and what happens without the execute key.</summary>
public sealed class ExecuteClientTests : IDisposable
{
    private static readonly PlanId Plan = PlanId.Parse("plan_8812");
    private static readonly DeviceId Charger = DeviceId.Parse("dev_charger1");
    private static readonly GoalId Goal = GoalId.Parse("goal_7");
    private readonly CheapHoursFake _fake = new();

    [Fact]
    public async Task Confirming_a_plan_returns_the_plan_and_its_commands()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.Answer("POST", "/v1/plans/plan_8812/confirm", 202, "plan-confirmed");
        using var api = ApiHarness.For(_fake);
        var key = IdempotencyKey.New();

        var confirmed = (await api.Execute.ConfirmPlanAsync(Plan, key, ct)).Value();

        Assert.Equal(PlanStatus.Confirmed, confirmed.Plan.Status);
        Assert.Equal<string>(["cmd_42", "cmd_43"], confirmed.Commands.Select(c => c.Id.Value));
        Assert.Equal(key.Value, _fake.Requests[0].Header("Idempotency-Key"));
    }

    [Fact]
    public async Task Sending_a_device_command_returns_the_accepted_command()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.Answer("POST", "/v1/devices/dev_charger1/commands", 202, "command-accepted");
        using var api = ApiHarness.For(_fake);

        var accepted = (await api.Execute.SendDeviceCommandAsync(
            Charger, new CreateCommandRequest(CommandType.SetPowerLimit, new CommandParameters(7400)), IdempotencyKey.New(), ct)).Value();

        Assert.Equal("cmd_44", accepted.Id.Value);
        Assert.Equal(CommandState.Pending, accepted.State);
        Assert.Equal("""{"type":"SetPowerLimit","parameters":{"maxPowerW":7400}}""", _fake.Requests[0].Body);
    }

    [Fact]
    public async Task Cancelling_a_goal_returns_the_goal_its_Cancelled_plan_and_the_commands()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.Answer("POST", "/v1/goals/goal_7/cancel", 202, "goal-cancelled");
        using var api = ApiHarness.For(_fake);

        var cancelled = (await api.Execute.CancelGoalAsync(Goal, IdempotencyKey.New(), ct)).Value();

        Assert.Equal(new DateTimeOffset(2026, 11, 29, 1, 20, 0, TimeSpan.Zero), cancelled.Goal.CancelledAt);
        Assert.Equal(PlanStatus.Cancelled, cancelled.Plan.Status);
        var command = Assert.Single(cancelled.Commands);
        Assert.Equal("cmd_45", command.Id.Value);
        Assert.Equal(CommandState.Pending, command.State);
    }

    [Fact]
    public async Task Cancelling_sends_no_body_and_the_callers_idempotency_key_with_the_execute_key_only()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.Answer("POST", "/v1/goals/goal_7/cancel", 202, "goal-cancelled");
        using var api = ApiHarness.For(_fake);
        var key = IdempotencyKey.New();

        (await api.Execute.CancelGoalAsync(Goal, key, ct)).Value();

        var request = Assert.Single(_fake.Requests);
        Assert.Equal("POST", request.Method);
        Assert.Equal("/v1/goals/goal_7/cancel", request.Path);
        Assert.True(string.IsNullOrEmpty(request.Body), $"Expected no body; got '{request.Body}'.");
        Assert.Equal(key.Value, request.Header("Idempotency-Key"));
        Assert.Equal(api.ExecuteKey, request.Header("X-Api-Key"));
        Assert.DoesNotContain(api.ReadKey, string.Join('\n', request.Headers.Values), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Cancelling_a_goal_already_cancelled_returns_the_conflict_with_its_detail()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.AnswerProblem(
            "POST", "/v1/goals/goal_7/cancel", 409, "conflict", "The request conflicts with the resource's current state.",
            "The goal is already cancelled.");
        using var api = ApiHarness.For(_fake);

        var problem = (await api.Execute.CancelGoalAsync(Goal, IdempotencyKey.New(), ct)).Problem();

        Assert.Equal(ProblemKind.Conflict, problem.Kind);
        Assert.Equal(409, problem.Status);
        Assert.Equal("The goal is already cancelled.", problem.Detail);
    }

    [Fact]
    public async Task An_expired_plan_keeps_CheapHours_title_detail_and_trace_id()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.AnswerProblem(
            "POST", "/v1/plans/plan_8812/confirm", 410, "plan-expired", "The draft plan has expired.",
            "Request a new plan for the goal.", "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01");
        using var api = ApiHarness.For(_fake);

        var problem = (await api.Execute.ConfirmPlanAsync(Plan, IdempotencyKey.New(), ct)).Problem();

        Assert.Equal(ProblemKind.PlanExpired, problem.Kind);
        Assert.Equal(410, problem.Status);
        Assert.Equal("The draft plan has expired.", problem.Title);
        Assert.Equal("Request a new plan for the goal.", problem.Detail);
        Assert.Equal("00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01", problem.TraceId);
        Assert.Null(problem.KeySetting);
    }

    [Fact]
    public async Task A_command_the_device_cannot_do_is_recognised()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.AnswerProblem("POST", "/v1/devices/dev_charger1/commands", 422, "capability-not-supported", "The device does not support this command.");
        using var api = ApiHarness.For(_fake);

        var problem = (await api.Execute.SendDeviceCommandAsync(
            Charger, new CreateCommandRequest(CommandType.SetPowerLimit, new CommandParameters(7400)), IdempotencyKey.New(), ct)).Problem();

        Assert.Equal(ProblemKind.CapabilityNotSupported, problem.Kind);
        Assert.Equal(422, problem.Status);
    }

    [Fact]
    public async Task A_refused_execute_key_names_its_setting()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.AnswerProblem("POST", "/v1/plans/plan_8812/confirm", 403, "forbidden", "The API key lacks the required scope.");
        using var api = ApiHarness.For(_fake);

        var problem = (await api.Execute.ConfirmPlanAsync(Plan, IdempotencyKey.New(), ct)).Problem();

        Assert.Equal(ProblemKind.Forbidden, problem.Kind);
        Assert.Equal(CheapHoursApiOptions.ExecuteApiKeySetting, problem.KeySetting);
    }

    [Fact]
    public async Task Without_the_execute_key_nothing_is_sent()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.Answer("POST", "/v1/plans/plan_8812/confirm", 202, "plan-confirmed")
            .Answer("POST", "/v1/devices/dev_charger1/commands", 202, "command-accepted")
            .Answer("POST", "/v1/goals/goal_7/cancel", 202, "goal-cancelled");
        using var api = ApiHarness.For(_fake, withExecuteKey: false);

        var confirm = (await api.Execute.ConfirmPlanAsync(Plan, IdempotencyKey.New(), ct)).Problem();
        var command = (await api.Execute.SendDeviceCommandAsync(
            Charger, new CreateCommandRequest(CommandType.StopCharging, null), IdempotencyKey.New(), ct)).Problem();
        var cancel = (await api.Execute.CancelGoalAsync(Goal, IdempotencyKey.New(), ct)).Problem();

        Assert.Equal(ProblemKind.NotConfigured, confirm.Kind);
        Assert.Equal(ProblemKind.NotConfigured, command.Kind);
        Assert.Equal(ProblemKind.NotConfigured, cancel.Kind);
        Assert.Equal(CheapHoursApiOptions.ExecuteApiKeySetting, cancel.KeySetting);
        Assert.Equal(CheapHoursApiOptions.ExecuteApiKeySetting, confirm.KeySetting);
        Assert.Empty(_fake.Requests);
    }

    public void Dispose() => _fake.Dispose();
}
