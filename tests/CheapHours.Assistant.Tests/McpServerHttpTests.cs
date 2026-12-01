using CheapHours.Assistant.McpServer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.Builder;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace CheapHours.Assistant.Tests;

/// <summary>A real MCP client talks Streamable HTTP to the server, in process.</summary>
public sealed class McpServerHttpTests
{
    [Fact]
    public async Task Client_ConnectsOverStreamableHttp_AndSeesTheServer()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var app = HttpServer.Build([], builder =>
        {
            builder.WebHost.UseTestServer();
            TestSettings.Add(builder, TestSettings.CheapHours());
        });
        await app.StartAsync(ct);
        using var http = app.GetTestClient();

        var transport = new HttpClientTransport(
            new HttpClientTransportOptions { Endpoint = new Uri(http.BaseAddress!, HttpServer.McpPath) },
            http);
        await using var client = await McpClient.CreateAsync(transport, cancellationToken: ct);

        var server = Assert.IsType<ModelContextProtocol.Protocol.Implementation>(client.ServerInfo);
        Assert.Equal(McpServerSetup.ServerName, server.Name);
        Assert.Equal("0.1.0", server.Version);

        Assert.NotNull(client.ServerCapabilities.Tools);
    }

    /// <summary>The seven tools: name, the four hints, and the arguments a model must give.</summary>
    public static TheoryData<string, bool, bool, bool, string[]> Tools() => new()
    {
        { "list_devices", true, false, true, [] },
        { "get_device_status", true, false, true, ["deviceId"] },
        { "get_price_outlook", true, false, true, [] },
        { "explain_savings", true, false, true, [] },
        { "propose_charging_plan", false, false, false, [] },
        { "confirm_charging_plan", false, true, false, ["planId"] },
        { "cancel_charging", false, true, false, ["goalId"] },
    };

    [Fact]
    public async Task The_server_offers_exactly_the_seven_tools()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var server = await ConnectAsync(ct);

        var tools = await server.Client.ListToolsAsync(cancellationToken: ct);

        Assert.Equal(
            Tools().Select(row => row.Data.Item1).Order(StringComparer.Ordinal),
            tools.Select(t => t.Name).Order(StringComparer.Ordinal));
    }

    [Theory]
    [MemberData(nameof(Tools))]
    public async Task Each_tool_declares_all_four_hints_and_describes_its_arguments(
        string name, bool readOnly, bool destructive, bool idempotent, string[] required)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var server = await ConnectAsync(ct);

        var tool = Assert.Single(await server.Client.ListToolsAsync(cancellationToken: ct), t => t.Name == name).ProtocolTool;

        var hints = Assert.IsType<ToolAnnotations>(tool.Annotations);
        Assert.Equal(readOnly, hints.ReadOnlyHint);
        Assert.Equal(destructive, hints.DestructiveHint);
        Assert.Equal(idempotent, hints.IdempotentHint);
        Assert.False(hints.OpenWorldHint);
        Assert.False(string.IsNullOrWhiteSpace(tool.Description), $"{name} has no description.");

        var schema = tool.InputSchema;
        if (schema.TryGetProperty("properties", out var properties))
        {
            foreach (var argument in properties.EnumerateObject())
            {
                Assert.True(
                    argument.Value.TryGetProperty("description", out var description) && description.GetString() is { Length: > 0 },
                    $"{name}.{argument.Name} has no description.");
                Assert.True(argument.Value.TryGetProperty("type", out _), $"{name}.{argument.Name} has no JSON type.");
            }
        }

        var actualRequired = schema.TryGetProperty("required", out var list)
            ? list.EnumerateArray().Select(e => e.GetString()!).Order(StringComparer.Ordinal).ToArray()
            : [];
        Assert.Equal(required.Order(StringComparer.Ordinal), actualRequired);
    }

    private static async Task<ConnectedServer> ConnectAsync(CancellationToken ct)
    {
        var app = HttpServer.Build([], builder =>
        {
            builder.WebHost.UseTestServer();
            TestSettings.Add(builder, TestSettings.CheapHours());
        });
        await app.StartAsync(ct);
        var http = app.GetTestClient();
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions { Endpoint = new Uri(http.BaseAddress!, HttpServer.McpPath) },
            http);
        return new ConnectedServer(app, http, await McpClient.CreateAsync(transport, cancellationToken: ct));
    }

    private sealed record ConnectedServer(WebApplication App, HttpClient Http, McpClient Client) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            await Client.DisposeAsync();
            Http.Dispose();
            await App.DisposeAsync();
        }
    }

    [Fact]
    public async Task LivenessProbe_Answers200()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var app = HttpServer.Build([], builder =>
        {
            builder.WebHost.UseTestServer();
            TestSettings.Add(builder, TestSettings.CheapHours());
        });
        await app.StartAsync(ct);
        using var http = app.GetTestClient();

        using var response = await http.GetAsync(new Uri("/health/live", UriKind.Relative), ct);

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
    }
}
