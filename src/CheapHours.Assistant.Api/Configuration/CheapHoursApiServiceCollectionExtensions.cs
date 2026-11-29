using CheapHours.Assistant.Api;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Registers the CheapHours API clients.</summary>
public static class CheapHoursApiServiceCollectionExtensions
{
    /// <summary>
    /// Binds <paramref name="section"/> (the <c>CheapHours</c> section), validates it when the host starts, and adds
    /// <see cref="CheapHoursReadClient"/> and <see cref="CheapHoursExecuteClient"/>, each with its own
    /// <see cref="HttpClient"/> and key. <c>X-Api-Key</c> is redacted from the HTTP client logs.
    /// </summary>
    public static IServiceCollection AddCheapHoursApi(this IServiceCollection services, IConfigurationSection section)
    {
        ArgumentNullException.ThrowIfNull(section);

        services.AddOptions<CheapHoursApiOptions>().Bind(section).ValidateOnStart();
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<CheapHoursApiOptions>, CheapHoursApiOptionsValidator>());
        services.TryAddSingleton(TimeProvider.System);

        services.AddHttpClient<CheapHoursReadClient>((provider, http) => Configure(provider, http, o => o.ReadApiKey))
            .RedactLoggedHeaders([CheapHoursHttp.ApiKeyHeader]);
        services.AddHttpClient<CheapHoursExecuteClient>((provider, http) => Configure(provider, http, o => o.ExecuteApiKey))
            .RedactLoggedHeaders([CheapHoursHttp.ApiKeyHeader]);

        return services;
    }

    private static void Configure(IServiceProvider provider, HttpClient http, Func<CheapHoursApiOptions, string?> key)
    {
        // Reading Value runs the validator, so a client is never built from invalid settings.
        var options = provider.GetRequiredService<IOptions<CheapHoursApiOptions>>().Value;
        var baseUrl = options.BaseUrl!.AbsoluteUri;
        http.BaseAddress = new Uri(baseUrl.EndsWith('/') ? baseUrl : baseUrl + "/");
        http.Timeout = options.Timeout;
        if (key(options) is { Length: > 0 } value)
        {
            http.DefaultRequestHeaders.Add(CheapHoursHttp.ApiKeyHeader, value);
        }
    }
}
