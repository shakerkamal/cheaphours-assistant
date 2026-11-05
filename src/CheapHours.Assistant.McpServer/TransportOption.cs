using System.Diagnostics.CodeAnalysis;

namespace CheapHours.Assistant.McpServer;

/// <summary>Reads <c>--transport stdio|http</c> (or <c>--transport=…</c>) from the command line; stdio by default.</summary>
internal static class TransportOption
{
    private const string Name = "--transport";

    public static bool TryParse(
        IReadOnlyList<string> args,
        out McpTransport transport,
        [NotNullWhen(false)] out string? error)
    {
        transport = McpTransport.Stdio;
        error = null;

        for (var i = 0; i < args.Count; i++)
        {
            string? value;
            if (args[i] == Name)
            {
                value = i + 1 < args.Count ? args[i + 1] : null;
            }
            else if (args[i].StartsWith(Name + "=", StringComparison.Ordinal))
            {
                value = args[i][(Name.Length + 1)..];
            }
            else
            {
                continue;
            }

            switch (value?.ToUpperInvariant())
            {
                case "STDIO":
                    transport = McpTransport.Stdio;
                    return true;
                case "HTTP":
                    transport = McpTransport.Http;
                    return true;
                default:
                    error = $"{Name} must be 'stdio' or 'http'.";
                    return false;
            }
        }

        return true;
    }
}
