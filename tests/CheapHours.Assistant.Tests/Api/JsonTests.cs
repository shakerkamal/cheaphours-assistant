using System.Text.Json;
using CheapHours.Assistant.Api;

namespace CheapHours.Assistant.Tests.Api;

/// <summary>The shared JSON options: tolerant enums, UTC times, strict required members.</summary>
public sealed class JsonTests
{
    [Fact]
    public void An_enum_name_the_client_does_not_know_reads_as_Unknown()
    {
        var json = CheapHoursFake.Sample("device").Replace("\"Available\"", "\"Sleeping\"", StringComparison.Ordinal);

        var device = JsonSerializer.Deserialize<Device>(json, CheapHoursJson.Options)!;

        Assert.Equal(DeviceStatus.Unknown, device.Status);
        Assert.Equal("dev_charger1", device.Id.Value);
    }

    [Fact]
    public void Unknown_is_never_written()
    {
        var error = Assert.Throws<JsonException>(() =>
            JsonSerializer.Serialize(new CreateCommandRequest(CommandType.Unknown, null), CheapHoursJson.Options));

        Assert.Contains("CommandType", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Known_enum_names_round_trip()
    {
        var json = JsonSerializer.Serialize(new CreateCommandRequest(CommandType.SetPowerLimit, new CommandParameters(7400)), CheapHoursJson.Options);

        Assert.Equal("""{"type":"SetPowerLimit","parameters":{"maxPowerW":7400}}""", json);
    }

    [Fact]
    public void A_time_with_an_offset_reads_as_the_same_instant_at_offset_zero()
    {
        var json = CheapHoursFake.Sample("goal-created").Replace("2026-11-29T06:00:00Z", "2026-11-29T07:00:00+01:00", StringComparison.Ordinal);

        var created = JsonSerializer.Deserialize<GoalCreated>(json, CheapHoursJson.Options)!;

        Assert.Equal(TimeSpan.Zero, created.Goal.DepartureAt.Offset);
        Assert.Equal(new DateTimeOffset(2026, 11, 29, 6, 0, 0, TimeSpan.Zero), created.Goal.DepartureAt);
    }

    [Fact]
    public void Times_are_written_as_UTC_with_Z()
    {
        var request = new CreateGoalRequest(
            DeviceId.Parse("dev_car1"), DeviceId.Parse("dev_charger1"), 80, new DateTimeOffset(2026, 11, 29, 7, 0, 0, TimeSpan.FromHours(1)));

        var json = JsonSerializer.Serialize(request, CheapHoursJson.Options);

        Assert.Contains("\"departureAt\":\"2026-11-29T06:00:00Z\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public void A_listed_goal_that_was_cancelled_reads_its_cancel_time_in_UTC_and_its_Cancelled_plan()
    {
        var page = JsonSerializer.Deserialize<Page<GoalSummary>>(CheapHoursFake.Sample("goals"), CheapHoursJson.Options)!;

        var cancelled = page.Data.Single(g => g.Id.Value == "goal_6");

        Assert.Equal(new DateTimeOffset(2026, 11, 26, 22, 40, 0, TimeSpan.Zero), cancelled.CancelledAt);
        Assert.Equal(TimeSpan.Zero, cancelled.CancelledAt!.Value.Offset);
        Assert.Equal(PlanStatus.Cancelled, cancelled.CurrentPlan.Status);
    }

    [Fact]
    public void A_goal_without_a_cancel_time_has_none()
    {
        var created = JsonSerializer.Deserialize<GoalCreated>(CheapHoursFake.Sample("goal-created"), CheapHoursJson.Options)!;

        Assert.Null(created.Goal.CancelledAt);
    }

    [Fact]
    public void A_goal_without_the_cancelledAt_member_fails_the_read()
    {
        var json = CheapHoursFake.Sample("goal-created").Replace("\"cancelledAt\": null", "\"addedLater\": 1", StringComparison.Ordinal);

        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<GoalCreated>(json, CheapHoursJson.Options));
    }

    [Fact]
    public void A_missing_required_member_fails_the_read()
    {
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Device>("""{"id":"dev_1"}""", CheapHoursJson.Options));
    }

    [Fact]
    public void Null_in_a_member_the_contract_never_sends_null_fails_the_read()
    {
        var json = CheapHoursFake.Sample("device").Replace("\"providerId\": \"ocpp\"", "\"providerId\": null", StringComparison.Ordinal);

        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Device>(json, CheapHoursJson.Options));
    }

    [Fact]
    public void A_member_CheapHours_adds_later_is_skipped()
    {
        var json = CheapHoursFake.Sample("command-accepted").Replace("{", "{\"addedLater\": 1,", StringComparison.Ordinal);

        Assert.Equal("cmd_44", JsonSerializer.Deserialize<CommandAccepted>(json, CheapHoursJson.Options)!.Id.Value);
    }

    [Fact]
    public void Only_the_members_of_a_goal_change_that_are_set_are_sent()
    {
        Assert.Equal("""{"targetSocPercent":90}""", JsonSerializer.Serialize(new UpdateGoalRequest(TargetSocPercent: 90), CheapHoursJson.Options));
    }
}
