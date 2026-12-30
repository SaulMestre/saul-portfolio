using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Portfolio.Api.Mcp;
using Portfolio.Application.Ai;
using Portfolio.Application.Conversations;
using Portfolio.Application.Knowledge;
using Portfolio.Application.Projects;
using Portfolio.Tests.Ai;
using Portfolio.Tests.Conversations;
using Xunit;

namespace Portfolio.Tests;

public sealed class PortfolioMcpKnowledgeTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task SearchRejectsOversizedQueriesAndUnpublishedProjects()
    {
        await using var app = WithKnowledge(new SyntheticCorpus());
        using var http = app.CreateClient();
        await using var client = await PortfolioMcpTests.ConnectAsync(http);

        var oversized = await Search(client, new string('x', PublishedKnowledgeLimits.MaximumQueryLength + 1), "en");
        var unknown = await Search(client, "Alpha", "en", "missing");

        Assert.True(oversized.IsError is true);
        Assert.True(unknown.IsError is true);
        Assert.Null(unknown.StructuredContent);
    }

    [Theory]
    [InlineData("en", "What technologies are in Alpha?")]
    [InlineData("es", "¿Qué tecnologías hay en Alpha?")]
    public async Task KnowledgeIsSearchedAndFetchedWithoutGenerationOrSessions(string locale, string query)
    {
        var provider = new DeterministicLanguageModelProvider();
        await using var app = WithKnowledge(new SyntheticCorpus(), provider);
        using var http = app.CreateClient();
        await using var client = await PortfolioMcpTests.ConnectAsync(http);

        var search = Structured(await Search(client, query, locale));

        Assert.Equal("supported", search.GetProperty("state").GetString());
        var passages = search.GetProperty("passages").EnumerateArray().ToArray();
        Assert.InRange(passages.Length, 1, PublishedKnowledgeLimits.DefaultResultLimit);
        Assert.All(passages, passage => Assert.Equal(locale, passage.GetProperty("locale").GetString()));
        var id = passages[0].GetProperty("passageId").GetGuid();
        var fetched = Structured(await Fetch(client, id, locale));
        Assert.True(JsonElement.DeepEquals(passages[0], fetched.GetProperty("passage")));
        Assert.Equal("not_found", Structured(await Fetch(client, id, locale == "en" ? "es" : "en"))
            .GetProperty("state").GetString());
        Assert.Equal(0, provider.Calls);
    }

    [Fact]
    public async Task WithdrawnPrivateAndUnknownPassagesAreIndistinguishable()
    {
        var corpus = new SyntheticCorpus();
        await using var app = WithKnowledge(corpus);
        using var http = app.CreateClient();
        await using var client = await PortfolioMcpTests.ConnectAsync(http);
        var alpha = SyntheticCorpus.PassageId("Alpha", "en", "overview");
        Assert.Equal("supported", Structured(await Fetch(client, alpha, "en")).GetProperty("state").GetString());

        corpus.Withdraw("Alpha");

        foreach (var id in new[] { alpha, SyntheticCorpus.PassageId("Roadmap", "en", "private"), Guid.NewGuid() })
        {
            var result = Structured(await Fetch(client, id, "en"));
            Assert.Equal("not_found", result.GetProperty("state").GetString());
            Assert.Equal(JsonValueKind.Null, result.GetProperty("passage").ValueKind);
        }

        Assert.DoesNotContain("Alpha", Structured(await Search(client, "Alpha", "en")).GetRawText(), StringComparison.Ordinal);
        Assert.Equal("empty", Structured(await Search(client, "unannounced launch", "en")).GetProperty("state").GetString());
    }

    [Fact]
    public async Task MissingOrFailingKnowledgeIsUnavailableWhileTheCatalogKeepsWorking()
    {
        foreach (var app in new[] { factory, WithKnowledge(new FailingReader()) })
        {
            using var http = app.CreateClient();
            await using var client = await PortfolioMcpTests.ConnectAsync(http);

            var search = Structured(await Search(client, "Alpha", "en"));
            var fetch = Structured(await Fetch(client, Guid.NewGuid(), "en"));

            Assert.Equal("unavailable", search.GetProperty("state").GetString());
            Assert.Equal("unavailable", fetch.GetProperty("state").GetString());
            Assert.DoesNotContain("synthetic-secret", search.GetRawText() + fetch.GetRawText(), StringComparison.Ordinal);
            Assert.False((await client.CallToolAsync("list_projects",
                new Dictionary<string, object?> { ["locale"] = "en" })).IsError is true);
        }
    }

    [Fact]
    public async Task UnfilteredKnowledgeSearchDoesNotDependOnTheProjectReader()
    {
        var retriever = new ScriptedEvidenceRetriever();
        retriever.Items.Add(ScriptedEvidenceRetriever.Item("Professional portfolio"));
        await using var app = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IPublishedProjectReader>(new FailingProjectReader());
            services.AddSingleton<IEvidenceRetriever>(retriever);
        }));
        using var http = app.CreateClient();
        await using var client = await PortfolioMcpTests.ConnectAsync(http);

        var search = Structured(await Search(client, "portfolio", "en"));

        Assert.Equal("supported", search.GetProperty("state").GetString());
    }

    [Fact]
    public async Task SelectedProjectIsPreferredWithinTheSameBound()
    {
        var other = Enumerable.Range(0, 6).Select(_ => ScriptedEvidenceRetriever.Item("Other subject"));
        var retriever = new ScriptedEvidenceRetriever();
        retriever.Items.AddRange([.. other, ScriptedEvidenceRetriever.Item("Professional portfolio")]);
        await using var app = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton<IEvidenceRetriever>(retriever)));
        using var http = app.CreateClient();
        await using var client = await PortfolioMcpTests.ConnectAsync(http);

        var passages = Structured(await Search(client, "What does it use?", "en", "professional-portfolio"))
            .GetProperty("passages");

        Assert.Equal(PublishedKnowledgeLimits.DefaultResultLimit, passages.GetArrayLength());
        Assert.Equal("Professional portfolio", passages[0].GetProperty("title").GetString());
        Assert.Equal("Professional portfolio What does it use?", retriever.LastQuery!.SearchText);
        Assert.True(retriever.LastQuery.EmbeddingBudget < PortfolioMcpRequestPolicy.ExecutionBudget);
    }

    private WebApplicationFactory<Program> WithKnowledge(
        IPublishedKnowledgeReader reader, DeterministicLanguageModelProvider? provider = null) =>
        factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            var queries = new PublishedKnowledgeQueries(reader);
            services.AddSingleton(queries);
            services.AddSingleton<IEvidenceRetriever>(new LexicalEvidenceRetriever(queries));
            services.AddSingleton<ILanguageModelProviderFactory>(new DeterministicLanguageModelProviderFactory(provider));
        }));

    private static async Task<CallToolResult> Search(McpClient client, string query, string locale, params string[] subjects)
    {
        var arguments = new Dictionary<string, object?> { ["query"] = query, ["locale"] = locale };
        if (subjects.Length > 0)
        {
            arguments["subjectIds"] = subjects;
        }

        return await client.CallToolAsync("search_knowledge", arguments);
    }

    private static async Task<CallToolResult> Fetch(McpClient client, Guid passageId, string locale) =>
        await client.CallToolAsync("fetch_knowledge",
            new Dictionary<string, object?> { ["passageId"] = passageId.ToString(), ["locale"] = locale });

    // The text block must convey the same facts for hosts without structured content or Apps support.
    private static JsonElement Structured(CallToolResult result)
    {
        var structured = Assert.IsType<JsonElement>(result.StructuredContent);
        PortfolioMcpTests.AssertEquivalent(structured, result);
        return structured;
    }

    private sealed class FailingReader : IPublishedKnowledgeReader
    {
        public Task<IReadOnlyList<PublishedPassage>> SearchAsync(
            string normalizedQuery, string locale, int limit, CancellationToken cancellationToken) =>
            Task.FromException<IReadOnlyList<PublishedPassage>>(new InvalidOperationException("synthetic-secret"));

        public Task<PublishedPassage?> FetchAsync(Guid chunkId, CancellationToken cancellationToken) =>
            Task.FromException<PublishedPassage?>(new InvalidOperationException("synthetic-secret"));
    }

    private sealed class FailingProjectReader : IPublishedProjectReader
    {
        public Task<IReadOnlyList<PublishedProject>> ListAsync(CancellationToken cancellationToken) =>
            Task.FromException<IReadOnlyList<PublishedProject>>(
                new InvalidOperationException("synthetic project catalog failure"));
    }
}
