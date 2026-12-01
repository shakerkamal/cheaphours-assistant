using CheapHours.Assistant.Tests.Api;

namespace CheapHours.Assistant.Tests.Tools;

/// <summary><c>list_devices</c> and <c>get_device_status</c> through a real MCP client against the faked CheapHours.</summary>
public sealed class DeviceToolsTests : IDisposable
{
    private readonly CheapHoursFake _fake = new();

    [Fact]
    public async Task Two_pages_of_devices_are_all_listed_with_type_and_status_on_the_read_key_only()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.Answer("GET", "/v1/devices", 200, "devices-page1")
            .AnswerWithQuery("GET", "/v1/devices", "cursor", "c2", 200, "devices-page2");
        await using var harness = await McpToolHarness.StartAsync(_fake, cancellationToken: ct);

        var result = await harness.CallAsync("list_devices", cancellationToken: ct);

        Assert.False(result.IsError, result.Text);
        Assert.Contains("2 devices:", result.Text, StringComparison.Ordinal);
        Assert.Contains("- dev_charger1: Charger, Available, provider ocpp", result.Text, StringComparison.Ordinal);
        Assert.Contains("max power 11 kW", result.Text, StringComparison.Ordinal);
        Assert.Contains("- dev_car1: Vehicle, Offline, provider carcloud", result.Text, StringComparison.Ordinal);
        Assert.Contains("battery 60 kWh", result.Text, StringComparison.Ordinal);
        Assert.Contains("capabilities ReadTelemetry, ReadStateOfCharge, StartStop", result.Text, StringComparison.Ordinal);

        Assert.Equal(2, harness.Requests.Count);
        Assert.All(harness.Requests, r =>
        {
            Assert.Equal("200", r.Query["limit"]);
            Assert.Equal(harness.ReadKey, r.Header("X-Api-Key"));
            Assert.DoesNotContain(harness.ExecuteKey, string.Join('\n', r.Headers.Values), StringComparison.Ordinal);
        });
        Assert.Equal("c2", harness.Requests[1].Query["cursor"]);
    }

    [Fact]
    public async Task No_devices_is_said_plainly_and_is_not_an_error()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.AnswerBody("GET", "/v1/devices", 200, "application/json", """{"data":[],"nextCursor":null}""");
        await using var harness = await McpToolHarness.StartAsync(_fake, cancellationToken: ct);

        var result = await harness.CallAsync("list_devices", cancellationToken: ct);

        Assert.False(result.IsError);
        Assert.Equal("The owner of this API key has no devices in CheapHours.", result.Text);
    }

    [Fact]
    public async Task A_cursor_that_never_ends_stops_after_ten_pages_with_a_cut_line()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.Answer("GET", "/v1/devices", 200, "devices-page1");
        await using var harness = await McpToolHarness.StartAsync(_fake, cancellationToken: ct);

        var result = await harness.CallAsync("list_devices", cancellationToken: ct);

        Assert.False(result.IsError);
        Assert.Equal(10, harness.Requests.Count);
        Assert.Contains("The list was cut after 10 pages", result.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CheapHours_down_is_a_tool_error_saying_it_could_not_be_reached()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var harness = await McpToolHarness.StartAsync(_fake, cancellationToken: ct);
        _fake.Dispose();

        var result = await harness.CallAsync("list_devices", cancellationToken: ct);

        Assert.True(result.IsError);
        Assert.StartsWith("CheapHours could not be reached.", result.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_vehicle_reports_status_charge_capacity_and_the_readings_time()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.Answer("GET", "/v1/devices/dev_car1", 200, "vehicle");
        await using var harness = await McpToolHarness.StartAsync(_fake, cancellationToken: ct);

        var result = await harness.CallAsync("get_device_status", Args("dev_car1"), ct);

        Assert.False(result.IsError, result.Text);
        Assert.Contains("Device dev_car1: Vehicle from provider carcloud.", result.Text, StringComparison.Ordinal);
        Assert.Contains("Status: Available.", result.Text, StringComparison.Ordinal);
        Assert.Contains("charge 40 %", result.Text, StringComparison.Ordinal);
        Assert.Contains("Battery capacity: 77 kWh.", result.Text, StringComparison.Ordinal);
        Assert.Contains("Last reading: at 2026-11-28T05:50:00Z (Berlin 06:50, Sat 28 Nov)", result.Text, StringComparison.Ordinal);
        var request = Assert.Single(harness.Requests);
        Assert.Equal(harness.ReadKey, request.Header("X-Api-Key"));
    }

    [Fact]
    public async Task A_charger_reports_its_maximum_power()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.Answer("GET", "/v1/devices/dev_charger1", 200, "device");
        await using var harness = await McpToolHarness.StartAsync(_fake, cancellationToken: ct);

        var result = await harness.CallAsync("get_device_status", Args("dev_charger1"), ct);

        Assert.Contains("Maximum power: 11 kW.", result.Text, StringComparison.Ordinal);
        Assert.Contains("power not reported", result.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_offline_device_is_reported_as_offline()
    {
        var ct = TestContext.Current.CancellationToken;
        var offline = CheapHoursFake.Sample("vehicle").Replace("\"Available\"", "\"Offline\"", StringComparison.Ordinal);
        _fake.AnswerBody("GET", "/v1/devices/dev_car1", 200, "application/json", offline);
        await using var harness = await McpToolHarness.StartAsync(_fake, cancellationToken: ct);

        var result = await harness.CallAsync("get_device_status", Args("dev_car1"), ct);

        Assert.Contains("Status: Offline.", result.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_unknown_device_is_a_tool_error_saying_it_was_not_found()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.AnswerProblem("GET", "/v1/devices/dev_nope", 404, "not-found", "The resource does not exist.", traceId: "00-def-01");
        await using var harness = await McpToolHarness.StartAsync(_fake, cancellationToken: ct);

        var result = await harness.CallAsync("get_device_status", Args("dev_nope"), ct);

        Assert.True(result.IsError);
        Assert.StartsWith("No device dev_nope was found for this API key's owner.", result.Text, StringComparison.Ordinal);
        Assert.Contains("Trace id: 00-def-01", result.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_HTML_502_is_a_tool_error_with_the_status_and_no_HTML()
    {
        var ct = TestContext.Current.CancellationToken;
        _fake.AnswerBody("GET", "/v1/devices/dev_car1", 502, "text/html", "<html><body>Bad Gateway from upstream-proxy</body></html>");
        await using var harness = await McpToolHarness.StartAsync(_fake, cancellationToken: ct);

        var result = await harness.CallAsync("get_device_status", Args("dev_car1"), ct);

        Assert.True(result.IsError);
        Assert.Contains("502", result.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("<", result.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("upstream-proxy", result.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_id_without_the_device_prefix_is_refused_and_nothing_is_sent()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var harness = await McpToolHarness.StartAsync(_fake, cancellationToken: ct);

        var result = await harness.CallAsync("get_device_status", Args("goal_7"), ct);

        Assert.True(result.IsError);
        Assert.Contains("'deviceId'", result.Text, StringComparison.Ordinal);
        Assert.Contains("'dev_'", result.Text, StringComparison.Ordinal);
        Assert.Empty(harness.Requests);
    }

    public void Dispose() => _fake.Dispose();

    private static Dictionary<string, object?> Args(string deviceId) => new() { ["deviceId"] = deviceId };
}
