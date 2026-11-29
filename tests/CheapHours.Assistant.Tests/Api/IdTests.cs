using CheapHours.Assistant.Api;

namespace CheapHours.Assistant.Tests.Api;

public sealed class IdTests
{
    [Theory]
    [InlineData("dev_charger1")]
    [InlineData("dev_A-b_9")]
    [InlineData("dev_1234567890123456789012345678901234567890123456789012345678901234")]
    public void A_device_id_with_its_prefix_and_the_contract_characters_parses(string value)
    {
        Assert.True(DeviceId.TryParse(value, out var id));
        Assert.Equal(value, id.Value);
        Assert.Equal(value, DeviceId.Parse(value).ToString());
    }

    [Theory]
    [InlineData("goal_7")] // a wrong prefix
    [InlineData("DEV_1")]
    [InlineData("dev_")] // no body
    [InlineData("dev_a b")] // a space
    [InlineData("dev_a/b")] // a path separator
    [InlineData("dev_\u00e4")] // not ASCII
    [InlineData("dev_12345678901234567890123456789012345678901234567890123456789012345")] // 65 characters
    [InlineData("")]
    [InlineData(null)]
    public void A_device_id_without_its_syntax_is_refused(string? value)
    {
        Assert.False(DeviceId.TryParse(value, out var id));
        Assert.Null(id.Value);
        Assert.Throws<FormatException>(() => DeviceId.Parse(value!));
    }

    [Fact]
    public void Each_id_type_needs_its_own_prefix()
    {
        Assert.True(GoalId.TryParse("goal_7", out _));
        Assert.True(PlanId.TryParse("plan_8812", out _));
        Assert.True(CommandId.TryParse("cmd_42", out _));

        Assert.False(GoalId.TryParse("plan_8812", out _));
        Assert.False(PlanId.TryParse("goal_7", out _));
        Assert.False(CommandId.TryParse("dev_1", out _));
        Assert.False(DeviceId.TryParse("cmd_42", out _));
    }

    [Fact]
    public void A_refusal_names_the_expected_syntax_without_echoing_the_input()
    {
        var error = Assert.Throws<FormatException>(() => GoalId.Parse("goal_<script>"));

        Assert.Contains("goal_", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("<script>", error.Message, StringComparison.Ordinal);
    }
}
