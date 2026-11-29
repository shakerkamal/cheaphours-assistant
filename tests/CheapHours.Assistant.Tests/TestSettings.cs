using CheapHours.Assistant.Api;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;

namespace CheapHours.Assistant.Tests;

/// <summary>CheapHours settings for hosting the MCP server in tests. Nothing is called with them.</summary>
internal static class TestSettings
{
    public static Dictionary<string, string?> CheapHours() => new()
    {
        [CheapHoursApiOptions.BaseUrlSetting] = "http://localhost:5080",
        [CheapHoursApiOptions.ReadApiKeySetting] = "read-" + Guid.NewGuid().ToString("N"),
        [CheapHoursApiOptions.ExecuteApiKeySetting] = "",
    };

    public static void Add(WebApplicationBuilder builder, Dictionary<string, string?> settings) =>
        builder.Configuration.AddInMemoryCollection(settings);
}
