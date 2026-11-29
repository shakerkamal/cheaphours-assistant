using System.Net;
using System.Net.Sockets;
using CheapHours.Assistant.Api;

namespace CheapHours.Assistant.Tests.Api;

/// <summary>Every outcome of a call is a result; only the caller's cancellation throws.</summary>
public sealed class SendPathTests
{
    private const string DevicePath = "/v1/devices/dev_charger1";
    private static readonly DeviceId Charger = DeviceId.Parse("dev_charger1");

    [Fact]
    public async Task A_timeout_is_an_unreachable_problem()
    {
        var ct = TestContext.Current.CancellationToken;
        using var fake = new CheapHoursFake().Answer("GET", DevicePath, 200, "device", delay: TimeSpan.FromSeconds(5));
        using var api = ApiHarness.For(fake, timeout: TimeSpan.FromSeconds(1));

        var problem = (await api.Read.GetDeviceAsync(Charger, ct)).Problem();

        Assert.Equal(ProblemKind.Unreachable, problem.Kind);
        Assert.Equal("CheapHours did not answer in time.", problem.Title);
        Assert.Equal("No answer within 1 s.", problem.Detail);
        Assert.Null(problem.Status);
    }

    [Fact]
    public async Task Nothing_listening_is_an_unreachable_problem()
    {
        var ct = TestContext.Current.CancellationToken;
        using var api = ApiHarness.For(new Uri($"http://127.0.0.1:{FreePort()}/"));

        var problem = (await api.Read.GetDeviceAsync(Charger, ct)).Problem();

        Assert.Equal(ProblemKind.Unreachable, problem.Kind);
        Assert.Equal("CheapHours could not be reached.", problem.Title);
    }

    [Fact]
    public async Task An_HTML_502_is_an_unexpected_response_without_its_body()
    {
        var ct = TestContext.Current.CancellationToken;
        using var fake = new CheapHoursFake().AnswerBody("GET", DevicePath, 502, "text/html", "<html>proxy-secret-page</html>");
        using var api = ApiHarness.For(fake);

        var problem = (await api.Read.GetDeviceAsync(Charger, ct)).Problem();

        Assert.Equal(ProblemKind.UnexpectedResponse, problem.Kind);
        Assert.Equal(502, problem.Status);
        Assert.DoesNotContain("proxy-secret-page", problem.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("application/json", "{\"id\":\"dev_charger1\"}")] // required members missing
    [InlineData("application/json", "not json")]
    [InlineData("application/json", "null")]
    [InlineData("text/plain", "ok")]
    public async Task An_unreadable_success_body_is_an_unexpected_response(string contentType, string body)
    {
        var ct = TestContext.Current.CancellationToken;
        using var fake = new CheapHoursFake().AnswerBody("GET", DevicePath, 200, contentType, body);
        using var api = ApiHarness.For(fake);

        var problem = (await api.Read.GetDeviceAsync(Charger, ct)).Problem();

        Assert.Equal(ProblemKind.UnexpectedResponse, problem.Kind);
        Assert.Equal(200, problem.Status);
    }

    [Fact]
    public async Task A_validation_problem_keeps_its_field_errors()
    {
        var ct = TestContext.Current.CancellationToken;
        using var fake = new CheapHoursFake().AnswerProblem(
            "POST", "/v1/goals", 400, "validation", "The request is malformed.", traceId: "00-abc-01",
            errors: new Dictionary<string, string[]> { ["targetSocPercent"] = ["Must be between 1 and 100."] });
        using var api = ApiHarness.For(fake);

        var problem = (await api.Read.CreateGoalAsync(Goal(), IdempotencyKey.New(), ct)).Problem();

        Assert.Equal(ProblemKind.Validation, problem.Kind);
        Assert.Equal(400, problem.Status);
        Assert.Equal("00-abc-01", problem.TraceId);
        Assert.Equal("Must be between 1 and 100.", Assert.Single(problem.Errors["targetSocPercent"]));
    }

    [Fact]
    public async Task Rate_limiting_carries_its_delay_in_seconds()
    {
        var ct = TestContext.Current.CancellationToken;
        using var fake = new CheapHoursFake().AnswerProblem("GET", DevicePath, 429, "rate-limited", "Too many requests.", retryAfter: "7");
        using var api = ApiHarness.For(fake);

        var problem = (await api.Read.GetDeviceAsync(Charger, ct)).Problem();

        Assert.Equal(ProblemKind.RateLimited, problem.Kind);
        Assert.Equal(TimeSpan.FromSeconds(7), problem.RetryAfter);
    }

    [Fact]
    public async Task Rate_limiting_with_an_HTTP_date_is_measured_from_the_clock()
    {
        var ct = TestContext.Current.CancellationToken;
        var now = new DateTimeOffset(2026, 11, 28, 6, 0, 0, TimeSpan.Zero);
        using var fake = new CheapHoursFake().AnswerProblem(
            "GET", DevicePath, 429, "rate-limited", "Too many requests.",
            retryAfter: now.AddSeconds(30).ToString("r", System.Globalization.CultureInfo.InvariantCulture));
        using var api = ApiHarness.For(fake, timeProvider: new FixedTimeProvider(now));

        var problem = (await api.Read.GetDeviceAsync(Charger, ct)).Problem();

        Assert.Equal(TimeSpan.FromSeconds(30), problem.RetryAfter);
    }

    [Fact]
    public async Task The_callers_cancellation_still_cancels()
    {
        using var fake = new CheapHoursFake().Answer("GET", DevicePath, 200, "device", delay: TimeSpan.FromSeconds(5));
        using var api = ApiHarness.For(fake);
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cts.CancelAfter(TimeSpan.FromMilliseconds(200));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => api.Read.GetDeviceAsync(Charger, cts.Token));
    }

    private static CreateGoalRequest Goal() =>
        new(DeviceId.Parse("dev_car1"), Charger, 120, new DateTimeOffset(2026, 11, 29, 6, 0, 0, TimeSpan.Zero));

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
