using CheapHours.Assistant.McpServer;

if (!TransportOption.TryParse(args, out var transport, out var error))
{
    await Console.Error.WriteLineAsync(error);
    return 2;
}

if (transport == McpTransport.Http)
{
    await HttpServer.Build(args).RunAsync();
}
else
{
    await StdioServer.Build(args).RunAsync();
}

return 0;
