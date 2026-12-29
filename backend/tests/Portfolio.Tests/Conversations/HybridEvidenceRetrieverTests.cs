using Portfolio.Application.Ai;
using Portfolio.Application.Conversations;
using Portfolio.Application.Knowledge;
using Xunit;

namespace Portfolio.Tests.Conversations;

public sealed class HybridEvidenceRetrieverTests
{
    [Fact]
    public void FusionPrioritizesAgreementAndDeduplicatesWithinLimits()
    {
        var first = Item("First", "one");
        var shared = Item("Shared", "two");
        var semantic = Item("Semantic", "three");
        var result = HybridEvidenceRetriever.Fuse([first, shared], [semantic, shared], 2);

        Assert.Equal(shared, result[0]);
        Assert.Equal(2, result.Count);
        Assert.Equal(2, result.Select(item => item.Id).Distinct().Count());
    }

    [Theory]
    [InlineData("en")]
    [InlineData("es")]
    public async Task RetrievalKeepsCanonicalProvenanceLocaleAndCurrentPublication(string locale)
    {
        var corpus = new SyntheticCorpus();
        var retriever = Retriever(corpus);
        var query = new ContextualQuery("Alpha", locale);

        var published = await retriever.RetrieveAsync(query, 10, default);

        Assert.Contains(published, item => item.DocumentId == SyntheticCorpus.DocumentId("Alpha", locale));
        Assert.All(published, item =>
        {
            Assert.Equal(locale, item.Locale);
            Assert.NotEqual(Guid.Empty, item.RevisionId);
        });
        corpus.Withdraw("Alpha");
        Assert.DoesNotContain(await retriever.RetrieveAsync(query, 10, default),
            item => item.DocumentId == SyntheticCorpus.DocumentId("Alpha", locale));
    }

    [Theory]
    [InlineData(false, "en")]
    [InlineData(true, "es")]
    public async Task InvalidSemanticResultsAreRejectedLikeLexicalOnes(bool provenance, string locale)
    {
        var item = new PublishedKnowledgeItem(Guid.NewGuid(), provenance ? Guid.NewGuid() : Guid.Empty,
            Guid.NewGuid(), "Synthetic", locale, "Synthetic text");
        var retriever = new HybridEvidenceRetriever(new PublishedKnowledgeQueries(new SyntheticCorpus()),
            new FixedSemanticReader(item), new EmbeddingGenerator(new TrigramEmbeddingProvider()));

        var failure = await Assert.ThrowsAnyAsync<Exception>(
            () => retriever.RetrieveAsync(new ContextualQuery("Alpha", "en"), 5, default));

        Assert.IsType<InvalidDataException>(failure.InnerException);
    }

    [Fact]
    public void ContextExtendsTheSearchTextWithinTheExistingQueryBound()
    {
        var alpha = new KnowledgeSubject(Guid.NewGuid(), "Alpha");
        var longest = new string('x', ConversationLimits.MaximumMessageLength);

        Assert.Equal("What does it use?", new ContextualQuery("What does it use?", "en").SearchText);
        Assert.Equal("Alpha What does it use?", new ContextualQuery("What does it use?", "en", [alpha]).SearchText);
        Assert.Equal(longest, new ContextualQuery(longest, "en", [alpha]).SearchText);
        Assert.Throws<ArgumentException>(() => new ContextualQuery("query", "en", [alpha, alpha, alpha]));
    }

    private static HybridEvidenceRetriever Retriever(SyntheticCorpus corpus) => new(
        new PublishedKnowledgeQueries(corpus), corpus, new EmbeddingGenerator(new TrigramEmbeddingProvider()));

    private static PublishedKnowledgeItem Item(string title, string text) =>
        new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), title, "en", text);

    private sealed class FixedSemanticReader(PublishedKnowledgeItem item) : ISemanticPublishedKnowledgeReader
    {
        public Task<IReadOnlyList<PublishedKnowledgeItem>> SearchAsync(
            EmbeddedVector query, string locale, int limit, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<PublishedKnowledgeItem>>([item]);
    }
}
