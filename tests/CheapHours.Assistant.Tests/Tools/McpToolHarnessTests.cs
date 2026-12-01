using CheapHours.Assistant.McpServer;
using CheapHours.Assistant.Tests.Api;

namespace CheapHours.Assistant.Tests.Tools;

/// <summary>The harness itself: a client connects to the server set up against the fake.</summary>
public sealed class McpToolHarnessTests
{
    [Fact]
    public async Task A_client_connects_and_connecting_sends_nothing_to_CheapHours()
    {
        var ct = TestContext.Current.CancellationToken;
        using var fake = new CheapHoursFake();

        await using var harness = await McpToolHarness.StartAsync(fake, cancellationToken: ct);

        Assert.Equal(McpServerSetup.ServerName, Assert.IsType<ModelContextProtocol.Protocol.Implementation>(harness.Client.ServerInfo).Name);
        Assert.Empty(harness.Requests);
    }
}
