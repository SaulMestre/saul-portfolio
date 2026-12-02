using System.Text.Json;
using ModelContextProtocol.Protocol;
using Portfolio.Api.Mcp;
using Xunit;

namespace Portfolio.Tests;

public sealed class PortfolioMcpRequestPolicyTests
{
    [Fact]
    public async Task CancelsCooperativeWorkAtTheExecutionDeadline()
    {
        var request = new CallToolRequestParams
        {
            Name = "list_projects",
            Arguments = new Dictionary<string, JsonElement>
            {
                ["locale"] = JsonSerializer.SerializeToElement("en")
            }
        };
        var canceled = false;
        var result = await PortfolioMcpRequestPolicy.ExecuteAsync(request, async token =>
        {
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
                return new CallToolResult { Content = [] };
            }
            finally
            {
                canceled = token.IsCancellationRequested;
            }
        }, TimeSpan.FromMilliseconds(50), CancellationToken.None);

        Assert.True(canceled);
        Assert.True(result.IsError is true);
        Assert.Equal("Portfolio query timed out.",
            Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text);
    }

    [Fact]
    public async Task PreservesCallerCancellation()
    {
        using var caller = new CancellationTokenSource();
        var request = new CallToolRequestParams { Name = "unknown" };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await PortfolioMcpRequestPolicy.ExecuteAsync(request, async token =>
            {
                await caller.CancelAsync();
                token.ThrowIfCancellationRequested();
                return new CallToolResult { Content = [] };
            }, TimeSpan.FromSeconds(5), caller.Token);
        });
    }
}
