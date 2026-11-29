using CheapHours.Assistant.Api;
using ModelContextProtocol.Protocol;

namespace CheapHours.Assistant.McpServer;

/// <summary>The MCP server registration shared by both transports.</summary>
internal static class McpServerSetup
{
    public const string ServerName = "cheaphours-assistant";

    /// <summary>
    /// The MCP server and the CheapHours API clients. The <c>CheapHours</c> settings are bound lazily and checked when
    /// the host starts, so a missing base URL or read key stops startup with the setting's name.
    /// </summary>
    public static IMcpServerBuilder AddCheapHoursMcpServer(this IServiceCollection services, IConfiguration configuration) =>
        services
            .AddCheapHoursApi(configuration.GetSection(CheapHoursApiOptions.SectionName))
            .AddMcpServer(options => options.ServerInfo = new Implementation
            {
                Name = ServerName,
                Version = typeof(McpServerSetup).Assembly.GetName().Version?.ToString(3) ?? "0.0.0",
            })
            .WithToolsFromAssembly();
}
