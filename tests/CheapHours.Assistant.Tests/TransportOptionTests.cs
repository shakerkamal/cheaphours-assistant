using CheapHours.Assistant.McpServer;

namespace CheapHours.Assistant.Tests;

public sealed class TransportOptionTests
{
    [Fact]
    public void TryParse_NoOption_DefaultsToStdio()
    {
        Assert.True(TransportOption.TryParse([], out var transport, out _));
        Assert.Equal(McpTransport.Stdio, transport);
    }

    [Theory]
    [InlineData("--transport http", true)]
    [InlineData("--transport=HTTP", true)]
    [InlineData("--urls http://localhost:5100 --transport stdio", false)]
    public void TryParse_KnownValue_ReturnsTransport(string commandLine, bool expectHttp)
    {
        Assert.True(TransportOption.TryParse(commandLine.Split(' '), out var transport, out _));
        Assert.Equal(expectHttp ? McpTransport.Http : McpTransport.Stdio, transport);
    }

    [Theory]
    [InlineData("--transport sse")]
    [InlineData("--transport")]
    [InlineData("--transport=")]
    public void TryParse_UnknownOrMissingValue_FailsNamingTheOption(string commandLine)
    {
        Assert.False(TransportOption.TryParse(commandLine.Split(' '), out _, out var error));
        Assert.Contains("--transport", error, StringComparison.Ordinal);
    }
}
