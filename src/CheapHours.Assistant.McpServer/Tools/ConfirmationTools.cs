using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace CheapHours.Assistant.McpServer.Tools;

/// <summary>
/// <c>confirm_charging_plan</c> and <c>cancel_charging</c>, the two tools that change devices. They need the user's
/// confirmation, which this version does not offer yet, so they check their argument and refuse. They take no
/// CheapHours client at all, so they cannot send a request; the next step gives them confirmation and the execute key.
/// </summary>
[McpServerToolType]
internal static class ConfirmationTools
{
    public const string NotAvailable =
        "This action changes a device, so it needs the user's confirmation, and this version of the CheapHours " +
        "assistant cannot ask for it yet.";

    public const string NothingSent =
        "Nothing was sent to CheapHours and no device changed. Calling this tool again gives the same answer; tell the " +
        "user that confirming is not available yet.";

    [McpServerTool(Name = "confirm_charging_plan", Title = "Confirm charging plan", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false)]
    [Description(
        "Confirms a draft charging plan so CheapHours starts and stops the charger at the planned times. This changes a " +
        "device and needs the user's confirmation of that specific plan. Not available in this version: the tool " +
        "refuses and sends nothing.")]
    public static CallToolResult ConfirmChargingPlan(
        [Description("The draft plan to confirm, as returned by propose_charging_plan, for example plan_8812.")] string planId)
    {
        if (!ToolArguments.TryPlanId(planId, nameof(planId), out var plan, out var error))
        {
            return error;
        }

        return ToolResults.Refused([$"Plan {plan} was not confirmed. {NotAvailable}", NothingSent]);
    }

    [McpServerTool(Name = "cancel_charging", Title = "Cancel charging", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false)]
    [Description(
        "Cancels a charging goal: stops charging if it is running and cancels the plan's remaining commands. This changes " +
        "a device and needs the user's confirmation. Not available in this version: the tool refuses and sends nothing.")]
    public static CallToolResult CancelCharging(
        [Description("The goal to cancel, for example goal_7.")] string goalId)
    {
        if (!ToolArguments.TryGoalId(goalId, nameof(goalId), out var goal, out var error))
        {
            return error;
        }

        return ToolResults.Refused([$"Goal {goal} was not cancelled. {NotAvailable}", NothingSent]);
    }
}
