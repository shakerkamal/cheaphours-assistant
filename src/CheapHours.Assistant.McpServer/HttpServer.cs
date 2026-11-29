namespace CheapHours.Assistant.McpServer;

/// <summary>The server for remote clients: Streamable HTTP on <c>/mcp</c> and a liveness probe.</summary>
internal static class HttpServer
{
    public const string McpPath = "/mcp";

    public static WebApplication Build(string[] args, Action<WebApplicationBuilder>? configure = null)
    {
        var builder = WebApplication.CreateBuilder(args);

        // Stateful sessions (the default): asking the user to confirm a write through elicitation is a
        // server-to-client request, which a stateless server cannot make.
        builder.Services.AddCheapHoursMcpServer(builder.Configuration).WithHttpTransport();
        configure?.Invoke(builder);

        var app = builder.Build();
        app.MapMcp(McpPath);
        app.MapGet("/health/live", () => Results.Ok());
        return app;
    }
}
