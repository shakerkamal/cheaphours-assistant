using CheapHours.Assistant.Tests.Api;

namespace CheapHours.Assistant.Tests.Tools;

/// <summary>
/// The write tools refuse without confirmation and send nothing, even with both keys configured and a CheapHours that
/// would accept the request.
/// </summary>
public sealed class ConfirmationToolsTests : IDisposable
{
    private readonly CheapHoursFake _fake = new CheapHoursFake()
        .Answer("POST", "/v1/plans/plan_8812/confirm", 202, "plan-confirmed")
        .Answer("POST", "/v1/goals/goal_7/cancel", 202, "goal-cancelled");

    [Fact]
    public async Task Confirming_is_refused_saying_confirmation_is_needed_and_nothing_is_sent()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var harness = await McpToolHarness.StartAsync(_fake, cancellationToken: ct);

        var result = await harness.CallAsync("confirm_charging_plan", new Dictionary<string, object?> { ["planId"] = "plan_8812" }, ct);

        Assert.True(result.IsError);
        Assert.StartsWith("Plan plan_8812 was not confirmed.", result.Text, StringComparison.Ordinal);
        Assert.Contains("needs the user's confirmation", result.Text, StringComparison.Ordinal);
        Assert.Contains("Nothing was sent to CheapHours", result.Text, StringComparison.Ordinal);
        Assert.Empty(harness.Requests);
    }

    [Fact]
    public async Task Cancelling_is_refused_saying_confirmation_is_needed_and_nothing_is_sent()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var harness = await McpToolHarness.StartAsync(_fake, cancellationToken: ct);

        var result = await harness.CallAsync("cancel_charging", new Dictionary<string, object?> { ["goalId"] = "goal_7" }, ct);

        Assert.True(result.IsError);
        Assert.StartsWith("Goal goal_7 was not cancelled.", result.Text, StringComparison.Ordinal);
        Assert.Contains("needs the user's confirmation", result.Text, StringComparison.Ordinal);
        Assert.Contains("Nothing was sent to CheapHours", result.Text, StringComparison.Ordinal);
        Assert.Empty(harness.Requests);
    }

    [Fact]
    public async Task A_goal_id_given_as_the_plan_id_is_refused_naming_plan_()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var harness = await McpToolHarness.StartAsync(_fake, cancellationToken: ct);

        var result = await harness.CallAsync("confirm_charging_plan", new Dictionary<string, object?> { ["planId"] = "goal_123" }, ct);

        Assert.True(result.IsError);
        Assert.Contains("'planId'", result.Text, StringComparison.Ordinal);
        Assert.Contains("must start with 'plan_'", result.Text, StringComparison.Ordinal);
        Assert.Empty(harness.Requests);
    }

    [Fact]
    public async Task A_plan_id_given_as_the_goal_id_is_refused_naming_goal_()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var harness = await McpToolHarness.StartAsync(_fake, cancellationToken: ct);

        var result = await harness.CallAsync("cancel_charging", new Dictionary<string, object?> { ["goalId"] = "plan_8812" }, ct);

        Assert.True(result.IsError);
        Assert.Contains("must start with 'goal_'", result.Text, StringComparison.Ordinal);
        Assert.Empty(harness.Requests);
    }

    [Fact]
    public async Task Both_descriptions_say_the_tool_is_not_available_yet()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var harness = await McpToolHarness.StartAsync(_fake, cancellationToken: ct);

        var tools = await harness.Client.ListToolsAsync(cancellationToken: ct);

        Assert.All(
            tools.Where(t => t.Name is "confirm_charging_plan" or "cancel_charging"),
            t => Assert.Contains("Not available in this version: the tool refuses and sends nothing.", t.Description, StringComparison.Ordinal));
        Assert.Equal(2, tools.Count(t => t.Name is "confirm_charging_plan" or "cancel_charging"));
    }

    public void Dispose() => _fake.Dispose();
}
