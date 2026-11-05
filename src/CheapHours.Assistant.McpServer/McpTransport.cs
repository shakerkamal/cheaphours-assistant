namespace CheapHours.Assistant.McpServer;

/// <summary>How MCP clients reach the server.</summary>
internal enum McpTransport
{
    /// <summary>Standard input and output, for a local client such as Claude Desktop.</summary>
    Stdio,

    /// <summary>Streamable HTTP on <c>/mcp</c>, for remote clients and the agent host.</summary>
    Http,
}
