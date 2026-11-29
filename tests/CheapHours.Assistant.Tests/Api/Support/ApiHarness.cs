using System.Globalization;
using CheapHours.Assistant.Api;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CheapHours.Assistant.Tests.Api;

/// <summary>
/// The clients as the server registers them (<c>AddCheapHoursApi</c>), against a base URL, with random keys made
/// for this test, so a key found anywhere it should not be can only be a leak. Logs are captured at Trace.
/// </summary>
internal sealed class ApiHarness : IDisposable
{
    private readonly ServiceProvider _provider;

    private ApiHarness(Uri baseUrl, bool withExecuteKey, TimeSpan? timeout, TimeProvider? timeProvider)
    {
        var settings = new Dictionary<string, string?>
        {
            [CheapHoursApiOptions.BaseUrlSetting] = baseUrl.ToString(),
            [CheapHoursApiOptions.ReadApiKeySetting] = ReadKey,
            [CheapHoursApiOptions.ExecuteApiKeySetting] = withExecuteKey ? ExecuteKey : null,
        };
        if (timeout is { } t)
        {
            settings[CheapHoursApiOptions.TimeoutSetting] = t.ToString("c", CultureInfo.InvariantCulture);
        }

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(Logs));
        if (timeProvider is not null)
        {
            services.AddSingleton(timeProvider);
        }

        services.AddCheapHoursApi(configuration.GetSection(CheapHoursApiOptions.SectionName));
        _provider = services.BuildServiceProvider();
    }

    public string ReadKey { get; } = "read-" + Guid.NewGuid().ToString("N");

    public string ExecuteKey { get; } = "execute-" + Guid.NewGuid().ToString("N");

    public InMemoryLoggerProvider Logs { get; } = new();

    public CheapHoursReadClient Read => _provider.GetRequiredService<CheapHoursReadClient>();

    public CheapHoursExecuteClient Execute => _provider.GetRequiredService<CheapHoursExecuteClient>();

    public static ApiHarness For(
        CheapHoursFake fake, bool withExecuteKey = true, TimeSpan? timeout = null, TimeProvider? timeProvider = null) =>
        new(fake.BaseUrl, withExecuteKey, timeout, timeProvider);

    public static ApiHarness For(Uri baseUrl, TimeSpan? timeout = null) => new(baseUrl, true, timeout, null);

    public void Dispose() => _provider.Dispose();
}
