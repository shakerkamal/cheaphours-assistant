using CheapHours.Assistant.McpServer;
using Microsoft.Extensions.Options;

if (!TransportOption.TryParse(args, out var transport, out var error))
{
    await Console.Error.WriteLineAsync(error);
    return 2;
}

try
{
    if (transport == McpTransport.Http)
    {
        await HttpServer.Build(args).RunAsync();
    }
    else
    {
        await StdioServer.Build(args).RunAsync();
    }
}
catch (OptionsValidationException invalid)
{
    // The CheapHours settings failed their startup check. The messages name settings, never their values, and go to
    // standard error: in stdio mode standard output carries only the MCP protocol.
    await Console.Error.WriteLineAsync("cheaphours-assistant cannot start: the CheapHours settings are invalid.");
    foreach (var failure in invalid.Failures)
    {
        await Console.Error.WriteLineAsync("  " + failure);
    }

    return 3;
}

return 0;
