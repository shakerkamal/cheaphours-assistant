using CheapHours.Assistant.McpServer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using ModelContextProtocol.Client;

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

        // No tools yet, so the server does not offer the tools capability. Each tool arrives with its own
        // change and tests; this assertion then becomes a check of the tool list.
        Assert.Null(client.ServerCapabilities.Tools);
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
