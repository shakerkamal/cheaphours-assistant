using CheapHours.Assistant.Api;
using CheapHours.Assistant.McpServer.Tools;
using CheapHours.Assistant.Tests.Api;
using ModelContextProtocol.Protocol;

namespace CheapHours.Assistant.Tests.Tools;

/// <summary>
/// Tool results: success text, argument errors naming the argument, and problems as readable tool errors. Problems
/// come from the real client against the fake, so the text is what a tool would return.
/// </summary>
public sealed class ToolResultsTests : IDisposable
{
    private readonly CheapHoursFake _fake = new();

    [Fact]
    public void Success_is_the_lines_and_not_an_error()
    {
        var result = ToolResults.Success(["one", "two"]);

        Assert.NotEqual(true, result.IsError);
        Assert.Equal("one\ntwo", TextOf(result));
    }

    [Fact]
    public void An_invalid_argument_names_it_and_says_nothing_was_sent()
    {
        var result = ToolResults.InvalidArgument("departureAt", "expected a time.");

        Assert.True(result.IsError);
        Assert.Contains("'departureAt'", TextOf(result), StringComparison.Ordinal);
        Assert.Contains(ToolResults.NothingSent, TextOf(result), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_validation_problem_gives_title_detail_field_errors_and_trace_id()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.AnswerProblem(
            "POST", "/v1/goals", 400, "validation", "The request is malformed.", "One or more fields are invalid.", "00-abc-01",
            new Dictionary<string, string[]>
            {
                ["departureAt"] = ["Departure must be in the future."],
                ["targetSocPercent"] = ["Must be between 1 and 100.", "Must be above the current charge."],
            });
        using var api = ApiHarness.For(_fake);
        var problem = (await api.Read.CreateGoalAsync(
            new CreateGoalRequest(DeviceId.Parse("dev_car1"), DeviceId.Parse("dev_charger1"), 80, DateTimeOffset.UnixEpoch),
            IdempotencyKey.New(),
            ct)).Problem();

        var result = ToolResults.Problem(problem);

        Assert.True(result.IsError);
        Assert.Equal(
            """
            CheapHours answered 400: The request is malformed.
            One or more fields are invalid.
            Field errors:
            - departureAt: Departure must be in the future.
            - targetSocPercent: Must be between 1 and 100. Must be above the current charge.
            Trace id: 00-abc-01
            """.ReplaceLineEndings("\n"),
            TextOf(result));
    }

    [Fact]
    public async Task A_rejected_read_key_names_its_setting_and_contains_no_key()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.AnswerProblem("GET", "/v1/savings", 401, "unauthorized", "A valid API key is required.");
        using var api = ApiHarness.For(_fake);
        var problem = (await api.Read.GetSavingsAsync(DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddDays(1), ct)).Problem();

        var text = TextOf(ToolResults.Problem(problem));

        Assert.Contains("401", text, StringComparison.Ordinal);
        Assert.Contains(CheapHoursApiOptions.ReadApiKeySetting, text, StringComparison.Ordinal);
        Assert.DoesNotContain(api.ReadKey, text, StringComparison.Ordinal);
        Assert.DoesNotContain(api.ExecuteKey, text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_HTML_502_gives_the_status_and_no_part_of_the_body()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.AnswerBody("GET", "/v1/devices/dev_charger1", 502, "text/html", "<html><body><h1>Bad Gateway</h1>nginx/1.27</body></html>");
        using var api = ApiHarness.For(_fake);
        var problem = (await api.Read.GetDeviceAsync(DeviceId.Parse("dev_charger1"), ct)).Problem();

        var text = TextOf(ToolResults.Problem(problem));

        Assert.Contains("502", text, StringComparison.Ordinal);
        Assert.DoesNotContain("<", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Bad Gateway", text, StringComparison.Ordinal);
        Assert.DoesNotContain("nginx", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_refused_connection_says_CheapHours_could_not_be_reached()
    {
        var ct = TestContext.Current.CancellationToken;
        using var api = ApiHarness.For(new Uri("http://127.0.0.1:9/"));
        var problem = (await api.Read.ListDevicesAsync(cancellationToken: ct)).Problem();

        var text = TextOf(ToolResults.Problem(problem));

        Assert.StartsWith("CheapHours could not be reached.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void A_timeout_also_says_CheapHours_could_not_be_reached_and_keeps_the_detail()
    {
        var problem = new ApiProblem
        {
            Kind = ProblemKind.Unreachable,
            Title = "CheapHours did not answer in time.",
            Detail = "No answer within 10 s.",
        };

        Assert.Equal(
            "CheapHours could not be reached.\nCheapHours did not answer in time.\nNo answer within 10 s.",
            ToolResults.ProblemText(problem));
    }

    [Fact]
    public void Not_found_leads_with_the_tools_own_words()
    {
        var problem = new ApiProblem { Kind = ProblemKind.NotFound, Status = 404, Title = "The resource does not exist." };

        var text = ToolResults.ProblemText(problem, notFound: "No device dev_x was found for this key.");

        Assert.StartsWith("No device dev_x was found for this key.\nCheapHours answered 404", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Retry_after_is_told_in_whole_seconds()
    {
        var problem = new ApiProblem
        {
            Kind = ProblemKind.RateLimited,
            Status = 429,
            Title = "Too many requests.",
            RetryAfter = TimeSpan.FromSeconds(29.2),
        };

        Assert.Contains("Try again in 30 s.", ToolResults.ProblemText(problem), StringComparison.Ordinal);
    }

    public void Dispose() => _fake.Dispose();

    internal static string TextOf(CallToolResult result) => Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text;
}
