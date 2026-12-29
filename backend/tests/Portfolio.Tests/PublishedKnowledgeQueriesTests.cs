using Portfolio.Application.Knowledge;
using Xunit;

namespace Portfolio.Tests;

public sealed class PublishedKnowledgeQueriesTests
{
    [Fact]
    public async Task SearchNormalizesUnicodeAndWhitespaceAndReturnsSafeItems()
    {
        var passage = Passage(Guid.NewGuid(), "Architecture guidance", "en", "Approved text");
        var reader = new FakePublishedKnowledgeReader([passage]);
        var queries = new PublishedKnowledgeQueries(reader);

        var items = await queries.SearchAsync("  Ａrchitecture\t  guidance ", "en", CancellationToken.None);

        Assert.Equal("Architecture guidance", reader.Query);
        Assert.Equal("en", reader.Locale);
        Assert.Equal(PublishedKnowledgeLimits.DefaultResultLimit, reader.Limit);
        Assert.Equal([new PublishedKnowledgeItem(passage.Id, passage.DocumentId, passage.RevisionId, passage.Title,
            passage.Locale, passage.Text)], items);
    }

    [Fact]
    public async Task SearchRespectsRequestedLimitAndAggregateContextBudget()
    {
        var passages = Enumerable.Range(0, 3)
            .Select(index => Passage(Guid.NewGuid(), $"Synthetic {index}", "es", new string('x', 8000)))
            .ToArray();
        var reader = new FakePublishedKnowledgeReader(passages);
        var queries = new PublishedKnowledgeQueries(reader);

        var items = await queries.SearchAsync("pregunta", "es", CancellationToken.None, limit: 10);

        Assert.Equal(10, reader.Limit);
        Assert.Equal(2, items.Count);
        Assert.Equal(PublishedKnowledgeLimits.MaximumContextCharacters,
            items.Sum(item => item.Text.Length));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" \t\r\n ")]
    public async Task SearchRejectsEmptyQueriesWithoutCallingReader(string query)
    {
        var reader = new FakePublishedKnowledgeReader([]);
        var queries = new PublishedKnowledgeQueries(reader);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            queries.SearchAsync(query, "en", CancellationToken.None));

        Assert.Equal(0, reader.SearchCalls);
    }

    [Fact]
    public async Task SearchRejectsOversizedQueryUnsupportedLocaleAndInvalidLimit()
    {
        var reader = new FakePublishedKnowledgeReader([]);
        var queries = new PublishedKnowledgeQueries(reader);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            queries.SearchAsync(new string('x', PublishedKnowledgeLimits.MaximumQueryLength + 1),
                "en", CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            queries.SearchAsync("valid", "fr", CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            queries.SearchAsync("valid", "en", CancellationToken.None,
                PublishedKnowledgeLimits.MaximumResultLimit + 1));

        Assert.Equal(0, reader.SearchCalls);
    }

    [Fact]
    public async Task SearchReturnsEmptyResultsAndPropagatesCancellation()
    {
        var reader = new FakePublishedKnowledgeReader([]);
        var queries = new PublishedKnowledgeQueries(reader);

        Assert.Empty(await queries.SearchAsync("unknown", "en", CancellationToken.None));

        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            queries.SearchAsync("valid", "en", cancellation.Token));
        Assert.Equal(1, reader.SearchCalls);
    }

    [Fact]
    public async Task FetchReturnsOnlySafePublishedFieldsAndTreatsUnknownIdentifiersAsMissing()
    {
        var passage = Passage(Guid.NewGuid(), "Approved title", "es", "Approved passage");
        var reader = new FakePublishedKnowledgeReader([passage]);
        var queries = new PublishedKnowledgeQueries(reader);

        var fetched = await queries.FetchAsync(passage.Id, CancellationToken.None);

        Assert.Equal(new PublishedKnowledgeItem(passage.Id, passage.DocumentId, passage.RevisionId, passage.Title,
            passage.Locale, passage.Text), fetched);
        Assert.Null(await queries.FetchAsync(Guid.NewGuid(), CancellationToken.None));
        Assert.Null(await queries.FetchAsync(Guid.Empty, CancellationToken.None));
    }

    [Fact]
    public async Task SearchRejectsInvalidOrMismatchedReaderResults()
    {
        var invalid = Passage(Guid.Empty, "Title", "en", "Text");
        var reader = new FakePublishedKnowledgeReader([invalid]);
        var queries = new PublishedKnowledgeQueries(reader);

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            queries.SearchAsync("query", "en", CancellationToken.None));

        reader.Results = [Passage(Guid.NewGuid(), "Title", "es", "Text")];
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            queries.SearchAsync("query", "en", CancellationToken.None));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ResultsWithoutCanonicalProvenanceAreRejected(bool missingDocument)
    {
        var valid = Passage(Guid.NewGuid(), "Title", "en", "Text");
        var reader = new FakePublishedKnowledgeReader(
            [missingDocument ? valid with { DocumentId = Guid.Empty } : valid with { RevisionId = Guid.Empty }]);
        var queries = new PublishedKnowledgeQueries(reader);

        await Assert.ThrowsAsync<InvalidDataException>(() => queries.SearchAsync("query", "en", CancellationToken.None));
        await Assert.ThrowsAsync<InvalidDataException>(() => queries.FetchAsync(valid.Id, CancellationToken.None));
    }

    private static PublishedPassage Passage(Guid id, string title, string locale, string text) =>
        new(id, Guid.NewGuid(), Guid.NewGuid(), title, locale, 0, text, DateTime.UnixEpoch);

    private sealed class FakePublishedKnowledgeReader(IReadOnlyList<PublishedPassage> results)
        : IPublishedKnowledgeReader
    {
        public IReadOnlyList<PublishedPassage> Results { get; set; } = results;
        public string? Query { get; private set; }
        public string? Locale { get; private set; }
        public int Limit { get; private set; }
        public int SearchCalls { get; private set; }

        public Task<IReadOnlyList<PublishedPassage>> SearchAsync(
            string normalizedQuery,
            string locale,
            int limit,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            SearchCalls++;
            Query = normalizedQuery;
            Locale = locale;
            Limit = limit;
            return Task.FromResult(Results);
        }

        public Task<PublishedPassage?> FetchAsync(Guid chunkId, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(Results.SingleOrDefault(passage => passage.Id == chunkId));
        }
    }
}
