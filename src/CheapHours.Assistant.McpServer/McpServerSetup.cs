using ModelContextProtocol.Protocol;

namespace CheapHours.Assistant.McpServer;

/// <summary>The MCP server registration shared by both transports.</summary>
internal static class McpServerSetup
{
    public const string ServerName = "cheaphours-assistant";

    public static IMcpServerBuilder AddCheapHoursMcpServer(this IServiceCollection services) =>
        services
            .AddMcpServer(options => options.ServerInfo = new Implementation
            {
                Name = ServerName,
                Version = typeof(McpServerSetup).Assembly.GetName().Version?.ToString(3) ?? "0.0.0",
            })
            .WithToolsFromAssembly();
}
