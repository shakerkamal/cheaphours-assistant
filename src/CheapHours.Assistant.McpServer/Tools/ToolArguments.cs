using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.RegularExpressions;
using CheapHours.Assistant.Api;
using ModelContextProtocol.Protocol;

namespace CheapHours.Assistant.McpServer.Tools;

/// <summary>
/// Checks a tool's arguments before any request. Each check returns the parsed value, or a tool error that names the
/// argument and says what it must be.
/// </summary>
internal static partial class ToolArguments
{
    private const int MaxEcho = 80;

    private delegate bool TryParser<T>(string? s, out T value);

    public static bool TryDeviceId(string? value, string argument, out DeviceId id, [NotNullWhen(false)] out CallToolResult? error) =>
        TryId(value, argument, "device", DeviceId.Prefix, DeviceId.TryParse, out id, out error);

    public static bool TryGoalId(string? value, string argument, out GoalId id, [NotNullWhen(false)] out CallToolResult? error) =>
        TryId(value, argument, "goal", GoalId.Prefix, GoalId.TryParse, out id, out error);

    public static bool TryPlanId(string? value, string argument, out PlanId id, [NotNullWhen(false)] out CallToolResult? error) =>
        TryId(value, argument, "plan", PlanId.Prefix, PlanId.TryParse, out id, out error);

    /// <summary>
    /// An ISO 8601 time that carries <c>Z</c> or an offset, as UTC. A time without an offset is refused: a model's
    /// "07:00" could be UTC or Berlin time.
    /// </summary>
    public static bool TryUtcTime(string? value, string argument, out DateTimeOffset time, [NotNullWhen(false)] out CallToolResult? error)
    {
        time = default;
        if (string.IsNullOrWhiteSpace(value))
        {
            error = Missing(argument);
            return false;
        }

        if (!IsoTimeWithOffset().IsMatch(value)
            || !DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
        {
            error = ToolResults.InvalidArgument(
                argument,
                $"expected an ISO 8601 time with 'Z' or an offset, for example 2026-12-02T06:00:00Z or 2026-12-02T07:00:00+01:00; got '{Echo(value)}'. A time without an offset is ambiguous.");
            return false;
        }

        time = parsed.ToUniversalTime();
        error = null;
        return true;
    }

    /// <summary>Like <see cref="TryUtcTime"/>, but a missing value is allowed and gives null.</summary>
    public static bool TryOptionalUtcTime(string? value, string argument, out DateTimeOffset? time, [NotNullWhen(false)] out CallToolResult? error)
    {
        time = null;
        if (string.IsNullOrWhiteSpace(value))
        {
            error = null;
            return true;
        }

        if (!TryUtcTime(value, argument, out var parsed, out error))
        {
            return false;
        }

        time = parsed;
        return true;
    }

    /// <summary>A whole number from <paramref name="min"/> to <paramref name="max"/>.</summary>
    public static bool TryInRange(int value, int min, int max, string argument, [NotNullWhen(false)] out CallToolResult? error)
    {
        error = value >= min && value <= max
            ? null
            : ToolResults.InvalidArgument(
                argument, string.Create(CultureInfo.InvariantCulture, $"expected a whole number from {min} to {max}; got {value}."));
        return error is null;
    }

    /// <summary>The target charge level of a goal, 1 to 100 %.</summary>
    public static bool TryTargetSocPercent(int value, string argument, [NotNullWhen(false)] out CallToolResult? error) =>
        TryInRange(value, 1, 100, argument, out error);

    public static CallToolResult Missing(string argument) =>
        ToolResults.InvalidArgument(argument, "it is required here and was not given.");

    private static bool TryId<T>(
        string? value,
        string argument,
        string what,
        string prefix,
        TryParser<T> tryParse,
        out T id,
        [NotNullWhen(false)] out CallToolResult? error)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            id = default!;
            error = Missing(argument);
            return false;
        }

        if (tryParse(value, out id))
        {
            error = null;
            return true;
        }

        error = ToolResults.InvalidArgument(
            argument,
            $"the {what} id must start with '{prefix}' followed by 1 to 64 letters, digits, '_' or '-'; got '{Echo(value)}'.");
        return false;
    }

    private static string Echo(string value) => value.Length <= MaxEcho ? value : value[..MaxEcho] + "…";

    [GeneratedRegex(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}(:\d{2}(\.\d{1,7})?)?(Z|[+-]\d{2}:\d{2})$", RegexOptions.CultureInvariant)]
    private static partial Regex IsoTimeWithOffset();
}
