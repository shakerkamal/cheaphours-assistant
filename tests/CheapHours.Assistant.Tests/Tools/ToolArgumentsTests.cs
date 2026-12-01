using CheapHours.Assistant.McpServer.Tools;

namespace CheapHours.Assistant.Tests.Tools;

/// <summary>Arguments are checked before any request, and a refusal names the argument.</summary>
public sealed class ToolArgumentsTests
{
    [Fact]
    public void An_id_with_its_prefix_parses()
    {
        Assert.True(ToolArguments.TryPlanId("plan_8812", "planId", out var id, out _));
        Assert.Equal("plan_8812", id.Value);
    }

    [Fact]
    public void An_id_with_another_prefix_is_refused_naming_the_argument_and_the_prefix()
    {
        Assert.False(ToolArguments.TryPlanId("goal_123", "planId", out _, out var error));

        var text = ToolResultsTests.TextOf(error);
        Assert.True(error.IsError);
        Assert.Contains("'planId'", text, StringComparison.Ordinal);
        Assert.Contains("must start with 'plan_'", text, StringComparison.Ordinal);
    }

    [Fact]
    public void A_missing_id_is_refused_as_missing()
    {
        Assert.False(ToolArguments.TryDeviceId(null, "chargerDeviceId", out _, out var error));

        Assert.Contains("'chargerDeviceId'", ToolResultsTests.TextOf(error), StringComparison.Ordinal);
        Assert.Contains("required", ToolResultsTests.TextOf(error), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("2026-12-02T06:00:00Z")]
    [InlineData("2026-12-02T07:00:00+01:00")]
    [InlineData("2026-12-02T07:00+01:00")]
    [InlineData("2026-12-02T06:00:00.000Z")]
    public void A_time_with_Z_or_an_offset_parses_as_UTC(string value)
    {
        Assert.True(ToolArguments.TryUtcTime(value, "departureAt", out var time, out _));

        Assert.Equal(new DateTimeOffset(2026, 12, 2, 6, 0, 0, TimeSpan.Zero), time);
        Assert.Equal(TimeSpan.Zero, time.Offset);
    }

    [Theory]
    [InlineData("2026-12-02T07:00")]
    [InlineData("2026-12-02T07:00:00")]
    [InlineData("2026-12-02")]
    [InlineData("tomorrow 7am")]
    [InlineData("2026-13-02T07:00:00Z")]
    public void A_time_without_an_offset_or_not_ISO_is_refused_naming_the_argument(string value)
    {
        Assert.False(ToolArguments.TryUtcTime(value, "departureAt", out _, out var error));

        Assert.Contains("'departureAt'", ToolResultsTests.TextOf(error), StringComparison.Ordinal);
    }

    [Fact]
    public void An_optional_time_may_be_missing()
    {
        Assert.True(ToolArguments.TryOptionalUtcTime(null, "from", out var time, out _));
        Assert.Null(time);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(100, true)]
    [InlineData(120, false)]
    public void The_target_is_1_to_100(int value, bool valid)
    {
        Assert.Equal(valid, ToolArguments.TryTargetSocPercent(value, "targetSocPercent", out var error));
        if (!valid)
        {
            Assert.Contains("'targetSocPercent'", ToolResultsTests.TextOf(error!), StringComparison.Ordinal);
        }
    }
}
