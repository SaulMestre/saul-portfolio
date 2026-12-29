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

    [Theory]
    [InlineData("search_knowledge", """{"locale":"en","query":" "}""")]
    [InlineData("search_knowledge", """{"locale":"fr","query":"Alpha"}""")]
    [InlineData("search_knowledge", """{"query":"Alpha"}""")]
    [InlineData("search_knowledge", """{"locale":"en","query":"Alpha","sql":"SELECT 1"}""")]
    [InlineData("search_knowledge", """{"locale":"en","query":"Alpha","subjectIds":["a","b","c"]}""")]
    [InlineData("search_knowledge", """{"locale":"en","query":"Alpha","subjectIds":["Not A Slug"]}""")]
    [InlineData("search_knowledge", """{"locale":"en","query":"Alpha","subjectIds":"alpha"}""")]
    [InlineData("fetch_knowledge", """{"locale":"en","passageId":"1"}""")]
    [InlineData("fetch_knowledge", """{"locale":"en","passageId":"00000000-0000-0000-0000-000000000000"}""")]
    [InlineData("fetch_knowledge", """{"locale":"en"}""")]
    public async Task InvalidKnowledgeArgumentsNeverReachTheTool(string tool, string json)
    {
        var request = new CallToolRequestParams
        {
            Name = tool,
            Arguments = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json)
        };

        var result = await PortfolioMcpRequestPolicy.ExecuteAsync(request,
            _ => throw new InvalidOperationException("The tool must not run."),
            PortfolioMcpRequestPolicy.ExecutionBudget, CancellationToken.None);

        Assert.True(result.IsError is true);
        Assert.Equal("Invalid tool arguments.",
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
