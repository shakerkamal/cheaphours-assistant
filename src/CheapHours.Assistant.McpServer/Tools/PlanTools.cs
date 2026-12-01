using System.ComponentModel;
using System.Globalization;
using CheapHours.Assistant.Api;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace CheapHours.Assistant.McpServer.Tools;

/// <summary>
/// <c>propose_charging_plan</c>: creates a goal and its draft plan, or changes a goal into a new draft. It runs on the
/// read key: CheapHours creates device commands only when a plan is confirmed, so no device changes here.
/// </summary>
[McpServerToolType]
internal static class PlanTools
{
    public const string NothingChanges =
        "Nothing changes on any device until the user confirms this plan before it expires.";

    [McpServerTool(Name = "propose_charging_plan", Title = "Propose charging plan", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description(
        "Proposes a charging plan and returns it as a draft: when and at what power to charge, the expected cost, the " +
        "cost of charging on arrival, the savings and when the draft expires. For a new goal give vehicleDeviceId, " +
        "chargerDeviceId, targetSocPercent and departureAt. To change an existing goal give goalId and a new " +
        "targetSocPercent, departureAt or both. CheapHours checks the charger's power, the departure and the target and " +
        "may refuse. This creates a goal and a draft in CheapHours but changes nothing on any device; a device changes " +
        "only after the user confirms the plan.")]
    public static async Task<CallToolResult> ProposeChargingPlan(
        CheapHoursReadClient cheapHours,
        CancellationToken cancellationToken,
        [Description("The goal to change, for example goal_7. Leave out to create a new goal.")] string? goalId = null,
        [Description("New goal only: the vehicle's device id from list_devices, for example dev_car1.")] string? vehicleDeviceId = null,
        [Description("New goal only: the charger's device id from list_devices, for example dev_charger1.")] string? chargerDeviceId = null,
        [Description("The charge level to reach, 1 to 100 (percent).")] int? targetSocPercent = null,
        [Description("When the vehicle must be charged by: ISO 8601 with 'Z' or an offset, for example 2026-12-02T07:00:00+01:00.")] string? departureAt = null)
    {
        return string.IsNullOrWhiteSpace(goalId)
            ? await CreateAsync(cheapHours, vehicleDeviceId, chargerDeviceId, targetSocPercent, departureAt, cancellationToken).ConfigureAwait(false)
            : await ChangeAsync(cheapHours, goalId, vehicleDeviceId, chargerDeviceId, targetSocPercent, departureAt, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<CallToolResult> CreateAsync(
        CheapHoursReadClient cheapHours,
        string? vehicleDeviceId,
        string? chargerDeviceId,
        int? targetSocPercent,
        string? departureAt,
        CancellationToken cancellationToken)
    {
        if (!ToolArguments.TryDeviceId(vehicleDeviceId, nameof(vehicleDeviceId), out var vehicle, out var error)
            || !ToolArguments.TryDeviceId(chargerDeviceId, nameof(chargerDeviceId), out var charger, out error))
        {
            return error;
        }

        if (targetSocPercent is not { } target)
        {
            return ToolArguments.Missing(nameof(targetSocPercent));
        }

        if (!ToolArguments.TryTargetSocPercent(target, nameof(targetSocPercent), out error)
            || !ToolArguments.TryUtcTime(departureAt, nameof(departureAt), out var departure, out error))
        {
            return error;
        }

        // One key per invocation: the client's own retries reuse it; a new invocation is a new request.
        var request = new CreateGoalRequest(vehicle, charger, target, departure);
        return await cheapHours.CreateGoalAsync(request, IdempotencyKey.New(), cancellationToken).ConfigureAwait(false) switch
        {
            ApiResult<GoalCreated>.Ok ok => ToolResults.Success(Draft(ok.Value.Goal, ok.Value.Plan, isChange: false)),
            ApiResult<GoalCreated>.Failed failed => ToolResults.Problem(failed.Problem),
            _ => throw new InvalidOperationException("Unknown result."),
        };
    }

    private static async Task<CallToolResult> ChangeAsync(
        CheapHoursReadClient cheapHours,
        string goalId,
        string? vehicleDeviceId,
        string? chargerDeviceId,
        int? targetSocPercent,
        string? departureAt,
        CancellationToken cancellationToken)
    {
        if (!ToolArguments.TryGoalId(goalId, nameof(goalId), out var goal, out var error))
        {
            return error;
        }

        foreach (var (argument, value) in (ReadOnlySpan<(string, string?)>)[(nameof(vehicleDeviceId), vehicleDeviceId), (nameof(chargerDeviceId), chargerDeviceId)])
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                return ToolResults.InvalidArgument(
                    argument, "the devices of an existing goal cannot be changed; leave it out to change the goal, or leave out goalId to create a new goal.");
            }
        }

        if (targetSocPercent is null && string.IsNullOrWhiteSpace(departureAt))
        {
            return ToolResults.InvalidArgument(nameof(goalId), "to change a goal, give targetSocPercent, departureAt or both.");
        }

        if (targetSocPercent is { } target && !ToolArguments.TryTargetSocPercent(target, nameof(targetSocPercent), out error))
        {
            return error;
        }

        if (!ToolArguments.TryOptionalUtcTime(departureAt, nameof(departureAt), out var departure, out error))
        {
            return error;
        }

        var request = new UpdateGoalRequest(targetSocPercent, departure);
        return await cheapHours.UpdateGoalAsync(goal, request, cancellationToken).ConfigureAwait(false) switch
        {
            ApiResult<GoalUpdated>.Ok ok => ToolResults.Success(Draft(ok.Value.Goal, ok.Value.Plan, isChange: true)),
            ApiResult<GoalUpdated>.Failed failed => ToolResults.Problem(failed.Problem, notFound: $"No goal {goal} was found for this API key's owner."),
            _ => throw new InvalidOperationException("Unknown result."),
        };
    }

    private static IEnumerable<string> Draft(Goal goal, Plan plan, bool isChange)
    {
        var invariant = CultureInfo.InvariantCulture;
        var expiry = plan.ExpiresAt is { } expires ? $", expires {ToolText.When(expires)}." : ".";
        yield return string.Create(
            invariant,
            $"{(isChange ? "Changed draft" : "Draft")} plan {plan.Id}, version {plan.Version}, for goal {goal.Id}: status {plan.Status}{expiry}");
        yield return $"Goal: charge {goal.VehicleDeviceId} on {goal.ChargerDeviceId} to {ToolText.Percent(goal.TargetSocPercent)} " +
            $"by {ToolText.When(goal.DepartureAt)}.";

        if (plan.ProposedTargetSocPercent is { } proposedTarget)
        {
            yield return $"Proposed target: {ToolText.Percent(proposedTarget)} (now {ToolText.Percent(goal.TargetSocPercent)}).";
        }

        if (plan.ProposedDepartureAt is { } proposedDeparture)
        {
            yield return $"Proposed departure: {ToolText.When(proposedDeparture)} (now {ToolText.When(goal.DepartureAt)}).";
        }

        var runs = Runs(plan.Slots);
        if (runs.Count == 0)
        {
            yield return "Charging runs: none.";
        }
        else
        {
            yield return runs.Count == 1 ? "Charging runs (1):" : string.Create(invariant, $"Charging runs ({runs.Count}):");
            foreach (var run in runs)
            {
                var energyWh = (long)Math.Round(run.PowerW * (run.End - run.Start).TotalHours);
                yield return $"- {ToolText.Span(run.Start, run.End)} at {ToolText.Kw(run.PowerW)}, about {ToolText.Kwh(energyWh)}";
            }
        }

        yield return $"Expected cost {ToolText.Euros(plan.ExpectedCostEur)}; charging on arrival would cost {ToolText.Euros(plan.ArrivalCostEur)}; " +
            $"savings {ToolText.Euros(plan.SavingsEur)}.";

        if (plan.TargetMissed)
        {
            yield return "Notice: the target cannot be reached by the departure; this plan charges as much as it can.";
        }

        if (!plan.PricesComplete)
        {
            yield return "Notice: some slots before the departure have no price yet, so the cost and savings are based on the published prices only.";
        }

        yield return NothingChanges;
    }

    /// <summary>Consecutive slots at the same power, merged.</summary>
    private static List<PlanSlot> Runs(IReadOnlyList<PlanSlot> slots)
    {
        var runs = new List<PlanSlot>();
        foreach (var slot in slots.OrderBy(s => s.Start))
        {
            if (runs.Count > 0 && runs[^1].End == slot.Start && runs[^1].PowerW == slot.PowerW)
            {
                runs[^1] = runs[^1] with { End = slot.End };
            }
            else
            {
                runs.Add(slot);
            }
        }

        return runs;
    }
}
