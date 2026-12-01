using CheapHours.Assistant.Api;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CheapHours.Assistant.Tests.Api;

/// <summary>
/// No log entry at any level, no problem and no exception message contains an API key. The keys are random per
/// test, so any match is a leak.
/// </summary>
public sealed class ApiKeySecrecyTests
{
    [Fact]
    public async Task Keys_never_reach_trace_logs_or_problems()
    {
        var ct = TestContext.Current.CancellationToken;
        using var fake = new CheapHoursFake()
            .Answer("GET", "/v1/devices/dev_charger1", 200, "device")
            .Answer("POST", "/v1/plans/plan_8812/confirm", 202, "plan-confirmed")
            .Answer("POST", "/v1/goals/goal_7/cancel", 202, "goal-cancelled")
            .AnswerProblem("GET", "/v1/devices", 401, "unauthorized", "A valid API key is required.");
        using var api = ApiHarness.For(fake);

        (await api.Read.GetDeviceAsync(DeviceId.Parse("dev_charger1"), ct)).Value();
        (await api.Execute.ConfirmPlanAsync(PlanId.Parse("plan_8812"), IdempotencyKey.New(), ct)).Value();
        (await api.Execute.CancelGoalAsync(GoalId.Parse("goal_7"), IdempotencyKey.New(), ct)).Value();
        var unauthorized = (await api.Read.ListDevicesAsync(cancellationToken: ct)).Problem();

        // The requests did carry the keys, and the HTTP client logged its headers at Trace.
        Assert.Contains(fake.Requests, r => r.Header("X-Api-Key") == api.ReadKey);
        Assert.Contains(fake.Requests, r => r.Header("X-Api-Key") == api.ExecuteKey);
        Assert.Contains(api.Logs.Entries, e => e.Contains("X-Api-Key", StringComparison.OrdinalIgnoreCase));

        AssertNoKey([.. api.Logs.Entries, unauthorized.ToString()], api.ReadKey, api.ExecuteKey);
    }

    [Fact]
    public void A_failed_options_validation_does_not_show_the_keys()
    {
        var readKey = "read-" + Guid.NewGuid().ToString("N");
        var executeKey = "execute-" + Guid.NewGuid().ToString("N");
        var logs = new InMemoryLoggerProvider();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [CheapHoursApiOptions.BaseUrlSetting] = "http://api.example.test",
            [CheapHoursApiOptions.ReadApiKeySetting] = readKey,
            [CheapHoursApiOptions.ExecuteApiKeySetting] = executeKey,
            [CheapHoursApiOptions.TimeoutSetting] = "00:05:00",
        }).Build();
        using var provider = new ServiceCollection()
            .AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(logs))
            .AddCheapHoursApi(configuration.GetSection(CheapHoursApiOptions.SectionName))
            .BuildServiceProvider();

        var error = Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<CheapHoursExecuteClient>());

        Assert.Equal(2, error.Failures.Count());
        AssertNoKey([error.ToString(), .. error.Failures, .. logs.Entries], readKey, executeKey);
    }

    private static void AssertNoKey(IReadOnlyCollection<string> surfaces, params string[] keys)
    {
        foreach (var key in keys)
        {
            var leaks = surfaces.Where(s => s.Contains(key, StringComparison.Ordinal)).ToList();
            Assert.True(leaks.Count == 0, "A key leaked into:\n" + string.Join("\n---\n", leaks));
        }
    }
}
