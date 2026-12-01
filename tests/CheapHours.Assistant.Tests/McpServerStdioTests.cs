using System.Diagnostics;
using System.Text;
using System.Text.Json;
using CheapHours.Assistant.Tests.Api;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace CheapHours.Assistant.Tests;

/// <summary>
/// The built server as Claude Desktop runs it: a child process on stdio, configured by environment variables, against
/// the faked CheapHours.
/// </summary>
public sealed class McpServerStdioTests : IDisposable
{
    private const string ServerDllName = "CheapHours.Assistant.McpServer.dll";
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private readonly CheapHoursFake _fake = new CheapHoursFake()
        .Answer("GET", "/v1/devices", 200, "devices-page1")
        .AnswerWithQuery("GET", "/v1/devices", "cursor", "c2", 200, "devices-page2");
    private readonly string _readKey = "read-" + Guid.NewGuid().ToString("N");
    private readonly string _executeKey = "execute-" + Guid.NewGuid().ToString("N");

    [Fact]
    public async Task A_stdio_client_sees_the_seven_tools_and_list_devices_answers()
    {
        var ct = TestContext.Current.CancellationToken;
        var transport = new StdioClientTransport(new StdioClientTransportOptions
        {
            Name = "cheaphours-assistant",
            Command = DotnetHost(),
            Arguments = [ServerDll(), "--transport", "stdio"],
            EnvironmentVariables = Environment(),
            WorkingDirectory = Path.GetDirectoryName(ServerDll()),
        });
        await using var client = await McpClient.CreateAsync(transport, cancellationToken: ct);

        var tools = await client.ListToolsAsync(cancellationToken: ct);
        var result = await client.CallToolAsync("list_devices", cancellationToken: ct);

        Assert.Equal(
            ["cancel_charging", "confirm_charging_plan", "explain_savings", "get_device_status", "get_price_outlook", "list_devices", "propose_charging_plan"],
            tools.Select(t => t.Name).Order(StringComparer.Ordinal));
        Assert.All(tools, t => Assert.False(t.ProtocolTool.Annotations?.OpenWorldHint));
        Assert.NotEqual(true, result.IsError);
        Assert.Contains("dev_charger1: Charger, Available", Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text, StringComparison.Ordinal);
        Assert.Equal(2, _fake.Requests.Count);
        Assert.All(_fake.Requests, r => Assert.Equal(_readKey, r.Header("X-Api-Key")));
    }

    [Fact]
    public async Task Standard_output_carries_only_MCP_even_with_trace_logging_and_no_log_holds_a_key()
    {
        var ct = TestContext.Current.CancellationToken;
        var start = new ProcessStartInfo(DotnetHost())
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            WorkingDirectory = Path.GetDirectoryName(ServerDll()),
        };
        foreach (var argument in (string[])[ServerDll(), "--transport", "stdio"])
        {
            start.ArgumentList.Add(argument);
        }

        foreach (var (name, value) in Environment())
        {
            start.Environment[name] = value;
        }

        start.Environment["Logging__LogLevel__Default"] = "Trace";

        using var process = Process.Start(start)!;
        var stderr = process.StandardError.ReadToEndAsync(ct);
        var stdout = new List<string>();
        try
        {
            await SendAsync(process, """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"stdio-test","version":"1.0"}}}""");
            await ReadUntilResponseAsync(process, stdout, id: 1, ct);
            await SendAsync(process, """{"jsonrpc":"2.0","method":"notifications/initialized"}""");
            await SendAsync(process, """{"jsonrpc":"2.0","id":2,"method":"tools/list"}""");
            await SendAsync(process, """{"jsonrpc":"2.0","id":3,"method":"tools/call","params":{"name":"list_devices","arguments":{}}}""");
            var list = await ReadUntilResponseAsync(process, stdout, id: 2, ct);
            var call = await ReadUntilResponseAsync(process, stdout, id: 3, ct);

            process.StandardInput.Close();
            using (var exit = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                exit.CancelAfter(Patience);
                await process.WaitForExitAsync(exit.Token);
            }

            stdout.AddRange((await process.StandardOutput.ReadToEndAsync(ct)).Split('\n', StringSplitOptions.RemoveEmptyEntries));

            Assert.Equal(7, list.GetProperty("result").GetProperty("tools").GetArrayLength());
            Assert.Contains("dev_charger1", call.GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString(), StringComparison.Ordinal);
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }

        Assert.All(stdout, line =>
        {
            using var message = JsonDocument.Parse(line);
            Assert.Equal("2.0", message.RootElement.GetProperty("jsonrpc").GetString());
        });

        var logs = await stderr;
        Assert.Contains("X-Api-Key", logs, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(_readKey, logs, StringComparison.Ordinal);
        Assert.DoesNotContain(_executeKey, logs, StringComparison.Ordinal);
    }

    public void Dispose() => _fake.Dispose();

    private Dictionary<string, string?> Environment() => new()
    {
        ["DOTNET_ENVIRONMENT"] = "Production",
        ["CheapHours__BaseUrl"] = _fake.BaseUrl.ToString(),
        ["CheapHours__ReadApiKey"] = _readKey,
        ["CheapHours__ExecuteApiKey"] = _executeKey,
    };

    private static async Task SendAsync(Process process, string message)
    {
        await process.StandardInput.WriteAsync(message + "\n");
        await process.StandardInput.FlushAsync();
    }

    private static async Task<JsonElement> ReadUntilResponseAsync(Process process, List<string> stdout, int id, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(Patience);
        while (await process.StandardOutput.ReadLineAsync(timeout.Token) is { } line)
        {
            stdout.Add(line);
            using var message = JsonDocument.Parse(line);
            if (message.RootElement.TryGetProperty("id", out var messageId) && messageId.ValueKind == JsonValueKind.Number && messageId.GetInt32() == id)
            {
                return message.RootElement.Clone();
            }
        }

        throw new InvalidOperationException($"The server closed standard output before answering request {id}.");
    }

    /// <summary>The <c>dotnet</c> host that runs the tests (set by the CLI), or the one on the path.</summary>
    private static string DotnetHost() =>
        System.Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") is { Length: > 0 } host && File.Exists(host) ? host : "dotnet";

    /// <summary>The built server: copied next to the tests, or else in its own build output.</summary>
    private static string ServerDll()
    {
        var copied = Path.Combine(AppContext.BaseDirectory, ServerDllName);
        if (File.Exists(copied) && File.Exists(Path.ChangeExtension(copied, ".runtimeconfig.json")))
        {
            return copied;
        }

        var configuration = new DirectoryInfo(AppContext.BaseDirectory).Parent?.Name ?? "Debug";
        var built = Path.Combine(RepoLayout.RepoRoot, "src", "CheapHours.Assistant.McpServer", "bin", configuration, "net10.0", ServerDllName);
        return File.Exists(built)
            ? built
            : throw new InvalidOperationException($"The built server is in neither {copied} nor {built}. Build the solution first.");
    }
}
