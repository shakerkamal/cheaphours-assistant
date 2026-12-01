using System.Globalization;
using CheapHours.Assistant.Api;
using ModelContextProtocol.Protocol;

namespace CheapHours.Assistant.McpServer.Tools;

/// <summary>
/// The one way tools answer: short text written for a model. Refused arguments and failed CheapHours calls are tool
/// errors (<c>isError</c>), never exceptions. A problem's text holds no key and no response body, because
/// <see cref="ApiProblem"/> never carries either.
/// </summary>
internal static class ToolResults
{
    public const string NothingSent = "Nothing was sent to CheapHours.";

    public static CallToolResult Success(IEnumerable<string> lines) => Text(string.Join('\n', lines), isError: false);

    /// <summary>An argument refused before any request, naming the argument.</summary>
    public static CallToolResult InvalidArgument(string argument, string message) =>
        Text($"Invalid argument '{argument}': {message} {NothingSent}", isError: true);

    /// <summary>A tool error that is not about one argument or one call, such as a write tool refusing to run.</summary>
    public static CallToolResult Refused(IEnumerable<string> lines) => Text(string.Join('\n', lines), isError: true);

    /// <summary>A failed CheapHours call. <paramref name="notFound"/> leads the text when CheapHours answered 404.</summary>
    public static CallToolResult Problem(ApiProblem problem, string? notFound = null) =>
        Text(ProblemText(problem, notFound), isError: true);

    internal static string ProblemText(ApiProblem problem, string? notFound = null)
    {
        ArgumentNullException.ThrowIfNull(problem);
        var lines = new List<string>();
        switch (problem.Kind)
        {
            case ProblemKind.Unreachable:
                lines.Add("CheapHours could not be reached.");
                if (!problem.Title.StartsWith("CheapHours could not be reached", StringComparison.Ordinal))
                {
                    lines.Add(problem.Title);
                }

                AddDetail(lines, problem);
                break;

            case ProblemKind.UnexpectedResponse:
                // The body is never kept, so only the status can be told.
                lines.Add(string.Create(
                    CultureInfo.InvariantCulture,
                    $"CheapHours answered status {problem.Status} with a body that is not the documented response; the body is not shown."));
                break;

            case ProblemKind.NotConfigured:
                lines.Add(problem.Title);
                AddDetail(lines, problem);
                break;

            default:
                if (problem.Kind == ProblemKind.NotFound && notFound is not null)
                {
                    lines.Add(notFound);
                }

                lines.Add(problem.Status is { } status
                    ? string.Create(CultureInfo.InvariantCulture, $"CheapHours answered {status}: {problem.Title}")
                    : $"CheapHours answered: {problem.Title}");
                AddDetail(lines, problem);
                break;
        }

        if (problem.Errors.Count > 0)
        {
            lines.Add("Field errors:");
            foreach (var (field, messages) in problem.Errors.OrderBy(e => e.Key, StringComparer.Ordinal))
            {
                lines.Add($"- {field}: {string.Join(" ", messages)}");
            }
        }

        if (problem.KeySetting is { } setting && problem.Kind != ProblemKind.NotConfigured)
        {
            lines.Add($"CheapHours refused the key; check the setting {setting}.");
        }

        if (problem.RetryAfter is { } wait)
        {
            lines.Add(string.Create(CultureInfo.InvariantCulture, $"Try again in {Math.Ceiling(wait.TotalSeconds):0} s."));
        }

        if (problem.TraceId is { Length: > 0 } traceId)
        {
            lines.Add($"Trace id: {traceId}");
        }

        return string.Join('\n', lines);
    }

    private static void AddDetail(List<string> lines, ApiProblem problem)
    {
        if (problem.Detail is { Length: > 0 } detail)
        {
            lines.Add(detail);
        }
    }

    private static CallToolResult Text(string text, bool isError) => new()
    {
        Content = [new TextContentBlock { Text = text }],
        IsError = isError,
    };
}
