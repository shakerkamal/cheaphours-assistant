using CheapHours.Assistant.Api;
using CheapHours.Assistant.McpServer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CheapHours.Assistant.Tests;

/// <summary>The server registers the CheapHours clients and refuses to start without its settings.</summary>
public sealed class McpServerStartupTests
{
    [Fact]
    public async Task A_missing_read_key_stops_the_host_naming_the_setting()
    {
        var ct = TestContext.Current.CancellationToken;
        var settings = TestSettings.CheapHours();
        // Empty overrides any key from the machine's environment.
        settings[CheapHoursApiOptions.ReadApiKeySetting] = "";
        await using var app = HttpServer.Build([], builder =>
        {
            builder.WebHost.UseTestServer();
            TestSettings.Add(builder, settings);
        });

        var error = await Assert.ThrowsAsync<OptionsValidationException>(() => app.StartAsync(ct));

        var failure = Assert.Single(error.Failures);
        Assert.StartsWith(CheapHoursApiOptions.ReadApiKeySetting + " ", failure, StringComparison.Ordinal);
    }

    [Fact]
    public async Task With_settings_both_clients_are_registered()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var app = HttpServer.Build([], builder =>
        {
            builder.WebHost.UseTestServer();
            TestSettings.Add(builder, TestSettings.CheapHours());
        });
        await app.StartAsync(ct);

        Assert.NotNull(app.Services.GetRequiredService<CheapHoursReadClient>());
        Assert.NotNull(app.Services.GetRequiredService<CheapHoursExecuteClient>());
    }
}
