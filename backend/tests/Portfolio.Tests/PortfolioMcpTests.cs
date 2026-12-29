using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Xunit;

namespace Portfolio.Tests;

public sealed class PortfolioMcpTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Theory]
    [InlineData("en")]
    [InlineData("es")]
    public async Task DiscoversReadOnlyToolsAndReturnsHttpEquivalentResults(string locale)
    {
        using var http = factory.CreateClient();
        await using var client = await ConnectAsync(http);
        var tools = await client.ListToolsAsync(new ListToolsRequestParams());
        Assert.Equal(["fetch_knowledge", "get_project_details", "list_projects", "search_knowledge"],
            tools.Tools.Select(tool => tool.Name).Order());
        Assert.All(tools.Tools, tool =>
        {
            Assert.True(tool.Annotations?.ReadOnlyHint is true);
            Assert.True(tool.Annotations?.DestructiveHint is false);
            Assert.True(tool.Annotations?.OpenWorldHint is false);
            Assert.True(tool.Annotations?.IdempotentHint is true);
            Assert.NotNull(tool.OutputSchema);
        });

        var listTool = Assert.Single(tools.Tools, tool => tool.Name == "list_projects");
        Assert.True(listTool.InputSchema.GetProperty("properties").TryGetProperty("locale", out _));
        Assert.Equal("ui://portfolio/projects.html", listTool.Meta?["ui"]?["resourceUri"]?.GetValue<string>());
        var detailsTool = Assert.Single(tools.Tools, tool => tool.Name == "get_project_details");
        Assert.True(detailsTool.InputSchema.GetProperty("properties").TryGetProperty("project_id", out _));

        var list = await client.CallToolAsync("list_projects", new Dictionary<string, object?>
        {
            ["locale"] = locale
        });
        var httpList = await http.GetFromJsonAsync<JsonElement>($"/api/portfolio/projects?locale={locale}");
        AssertEquivalent(httpList, list);

        var detail = await client.CallToolAsync("get_project_details", new Dictionary<string, object?>
        {
            ["locale"] = locale,
            ["project_id"] = "professional-portfolio"
        });
        var httpDetail = await http.GetFromJsonAsync<JsonElement>(
            $"/api/portfolio/projects/professional-portfolio?locale={locale}");
        AssertEquivalent(httpDetail, detail);
    }

    [Fact]
    public async Task DiscoversAndReadsBundledProjectExplorer()
    {
        using var http = factory.CreateClient();
        await using var client = await ConnectAsync(http);
        var resources = await client.ListResourcesAsync();
        var resource = Assert.Single(resources);
        Assert.Equal("ui://portfolio/projects.html", resource.Uri);
        Assert.Equal("text/html;profile=mcp-app", resource.MimeType);
        var result = await client.ReadResourceAsync("ui://portfolio/projects.html");
        var html = Assert.IsType<TextResourceContents>(Assert.Single(result.Contents));
        Assert.Equal(resource.Uri, html.Uri);
        Assert.Equal(resource.MimeType, html.MimeType);
        Assert.Contains("<script", html.Text);
        Assert.Contains("get_project_details", html.Text);
        Assert.DoesNotContain("<script src=", html.Text);
        Assert.NotNull(html.Meta?["ui"]?["csp"]);
    }

    [Theory]
    [InlineData("list_projects", "fr", null)]
    [InlineData("get_project_details", "fr", "professional-portfolio")]
    [InlineData("get_project_details", "en", "INVALID")]
    [InlineData("get_project_details", "en", "missing")]
    public async Task RejectsInvalidOrUnknownProjectQueries(string name, string locale, string? id)
    {
        using var http = factory.CreateClient();
        await using var client = await ConnectAsync(http);
        var arguments = new Dictionary<string, object?> { ["locale"] = locale };
        if (id is not null)
        {
            arguments["project_id"] = id;
        }

        var result = await client.CallToolAsync(name, arguments);
        Assert.True(result.IsError is true);
        Assert.Null(result.StructuredContent);
        Assert.NotEmpty(Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text);
    }

    [Theory]
    [InlineData("list_projects", """{"locale":"en","unexpected":true}""")]
    [InlineData("list_projects", """{"locale":5}""")]
    [InlineData("list_projects", """{"locale":null}""")]
    [InlineData("list_projects", """{}""")]
    [InlineData("get_project_details", """{"locale":"en","project_id":"professional-portfolio","unexpected":true}""")]
    [InlineData("get_project_details", """{"locale":"en"}""")]
    [InlineData("get_project_details", """{"locale":"en","project_id":5}""")]
    [InlineData("get_project_details", """{"locale":"en","project_id":"bad slug"}""")]
    public async Task RejectsExtraMissingAndMalformedArguments(string tool, string json)
    {
        using var http = factory.CreateClient();
        await using var client = await ConnectAsync(http);
        var arguments = JsonSerializer.Deserialize<Dictionary<string, object?>>(json)!;

        var result = await client.CallToolAsync(tool, arguments);
        Assert.True(result.IsError is true);
        Assert.Null(result.StructuredContent);
        Assert.Equal("Invalid tool arguments.",
            Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text);
    }

    internal static async Task<McpClient> ConnectAsync(HttpClient http) =>
        await McpClient.CreateAsync(new HttpClientTransport(new HttpClientTransportOptions
        {
            Endpoint = new Uri(http.BaseAddress!, "/mcp"),
            TransportMode = HttpTransportMode.StreamableHttp
        }, http));

    internal static void AssertEquivalent(JsonElement expected, CallToolResult result)
    {
        Assert.False(result.IsError is true);
        var structured = Assert.IsType<JsonElement>(result.StructuredContent);
        Assert.True(JsonElement.DeepEquals(expected, structured));
        var text = Assert.IsType<TextContentBlock>(Assert.Single(result.Content));
        using var document = JsonDocument.Parse(text.Text);
        Assert.True(JsonElement.DeepEquals(expected, document.RootElement));
    }
}
