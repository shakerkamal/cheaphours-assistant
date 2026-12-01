using CheapHours.Assistant.Api;
using CheapHours.Assistant.McpServer;
using CheapHours.Assistant.Tests.Api;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace CheapHours.Assistant.Tests.Tools;

/// <summary>
/// The MCP server on the test server, configured against a <see cref="CheapHoursFake"/> with both keys (random per
/// harness), and a real <see cref="McpClient"/> connected over Streamable HTTP. Tools are called by name, as a model's
/// host would call them.
/// </summary>
internal sealed class McpToolHarness : IAsyncDisposable
{
    private readonly WebApplication _app;
    private readonly HttpClient _http;

    private McpToolHarness(WebApplication app, HttpClient http, McpClient client, CheapHoursFake fake, string readKey, string executeKey)
    {
        _app = app;
        _http = http;
        Client = client;
        Fake = fake;
        ReadKey = readKey;
        ExecuteKey = executeKey;
    }

    public McpClient Client { get; }

    public CheapHoursFake Fake { get; }

    public string ReadKey { get; }

    public string ExecuteKey { get; }

    /// <summary>The requests CheapHours received.</summary>
    public IReadOnlyList<LoggedRequest> Requests => Fake.Requests;

    /// <summary>Starts the server against <paramref name="fake"/>; <paramref name="now"/> fixes the server's clock.</summary>
    public static async Task<McpToolHarness> StartAsync(CheapHoursFake fake, DateTimeOffset? now = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(fake);
        var readKey = "read-" + Guid.NewGuid().ToString("N");
        var executeKey = "execute-" + Guid.NewGuid().ToString("N");
        var app = HttpServer.Build([], builder =>
        {
            builder.WebHost.UseTestServer();
            TestSettings.Add(builder, new Dictionary<string, string?>
            {
                [CheapHoursApiOptions.BaseUrlSetting] = fake.BaseUrl.ToString(),
                [CheapHoursApiOptions.ReadApiKeySetting] = readKey,
                [CheapHoursApiOptions.ExecuteApiKeySetting] = executeKey,
            });
            if (now is { } fixedNow)
            {
                builder.Services.AddSingleton<TimeProvider>(new FixedTimeProvider(fixedNow));
            }
        });

        HttpClient? http = null;
        try
        {
            await app.StartAsync(cancellationToken);
            http = app.GetTestClient();
            var transport = new HttpClientTransport(
                new HttpClientTransportOptions { Endpoint = new Uri(http.BaseAddress!, HttpServer.McpPath) },
                http);
            var client = await McpClient.CreateAsync(transport, cancellationToken: cancellationToken);
            return new McpToolHarness(app, http, client, fake, readKey, executeKey);
        }
        catch
        {
            http?.Dispose();
            await app.DisposeAsync();
            throw;
        }
    }

    /// <summary>Calls a tool and returns its text and whether it is a tool error.</summary>
    public async Task<ToolCall> CallAsync(
        string name, IReadOnlyDictionary<string, object?>? arguments = null, CancellationToken cancellationToken = default)
    {
        var result = await Client.CallToolAsync(name, arguments, cancellationToken: cancellationToken);
        return new ToolCall(
            string.Join("\n", result.Content.OfType<TextContentBlock>().Select(b => b.Text)),
            result.IsError == true);
    }

    public async ValueTask DisposeAsync()
    {
        await Client.DisposeAsync();
        _http.Dispose();
        await _app.DisposeAsync();
    }
}
