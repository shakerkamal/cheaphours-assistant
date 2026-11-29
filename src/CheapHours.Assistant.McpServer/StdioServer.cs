namespace CheapHours.Assistant.McpServer;

/// <summary>The server for a local client that starts it as a child process (Claude Desktop).</summary>
internal static class StdioServer
{
    public static IHost Build(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(args);

        // Standard output carries the MCP protocol, so every log line goes to standard error.
        builder.Logging.ClearProviders();
        builder.Logging.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace);

        builder.Services.AddCheapHoursMcpServer(builder.Configuration).WithStdioServerTransport();
        return builder.Build();
    }
}
