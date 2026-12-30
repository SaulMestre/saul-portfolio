using System.Text;
using Npgsql;
using Portfolio.Application.Ai;
using Portfolio.Application.Knowledge;
using Portfolio.Domain.Knowledge;
using Portfolio.Infrastructure.Knowledge;
using Portfolio.Infrastructure.Projects;
using Portfolio.Tests.Ai;
using Xunit;

namespace Portfolio.Tests;

public sealed class KnowledgePersistenceTests
{
    private static NpgsqlDataSource OpenTestSource(string variable)
    {
        var value = Environment.GetEnvironmentVariable(variable)
            ?? throw new InvalidOperationException("Run the isolated knowledge database test script.");
        var settings = new NpgsqlConnectionStringBuilder(value);
        if (settings.Host != "127.0.0.1" || settings.Database != "portfolio_knowledge_clean" ||
            settings.Username is not ("knowledge_test_operator" or "knowledge_test_public"))
        {
            throw new InvalidOperationException("Knowledge tests require the disposable local database.");
        }

        return NpgsqlDataSource.Create(value);
    }

    private static KnowledgeRevision Draft(Guid document, string text) =>
        new(document, Guid.NewGuid(), "Synthetic title", "en", "synthetic source", text);

    private static KnowledgeChunk Chunk(KnowledgeRevision revision) =>
        new(Guid.NewGuid(), 0, 0, revision.Content.Length, revision.Content);

    private static KnowledgeRevision ProjectRevision(Guid documentId, ProjectMetadata metadata)
    {
        const string content = "---\nproject metadata\n---\nApproved searchable body.";
        return new(
            documentId,
            Guid.NewGuid(),
            "Synthetic project",
            "en",
            "synthetic",
            content,
            metadata,
            content.IndexOf("Approved", StringComparison.Ordinal));
    }

    [Fact]
    public async Task PublishedProjectFollowsRevisionPublicationAndRetraction()
    {
        await using var operatorSource = OpenTestSource("KNOWLEDGE_TEST_OPERATOR");
        await using var readerSource = OpenTestSource("KNOWLEDGE_TEST_READER");
        var store = new PostgresKnowledgeDocumentStore(operatorSource);
        var projects = new PostgresPublishedProjectReader(readerSource);
        var workflow = new KnowledgeDocumentWorkflow(store);
        var metadata = new ProjectMetadata(
            "published-fixture",
            new("Published fixture", "Summary", "Detail"),
            new("Proyecto publicado", "Resumen", "Detalle"),
            [".NET"]);
        var first = ProjectRevision(Guid.NewGuid(), metadata);
        var token = CancellationToken.None;

        await store.AppendDraftAsync(first, token);
        Assert.DoesNotContain(await projects.ListAsync(token), project => project.Metadata.Id == metadata.Id);
        Assert.Equal(KnowledgePublicationOutcome.Published,
            await workflow.PublishReviewedAsync(first.DocumentId, first.Id, token));
        var published = Assert.Single(await projects.ListAsync(token), project => project.Metadata.Id == metadata.Id);
        Assert.Equal(first.DocumentId, published.SourceDocumentId);
        Assert.Equal("Published fixture", published.Metadata.English.Title);

        var replacementId = Guid.NewGuid();
        Assert.Equal(2,
            await workflow.StageReindexAsync(first.DocumentId, first.Id, replacementId, token));
        var replacement = Assert.IsType<KnowledgeRevisionReview>(
            await workflow.ReviewAsync(first.DocumentId, replacementId, token));
        var replacementMetadata = Assert.IsType<ProjectMetadata>(replacement.Revision.Project);
        Assert.Equal(metadata.Id, replacementMetadata.Id);
        Assert.Equal(metadata.English, replacementMetadata.English);
        Assert.Equal(metadata.Spanish, replacementMetadata.Spanish);
        Assert.Equal(metadata.Technologies, replacementMetadata.Technologies);
        Assert.Equal(metadata.Href, replacementMetadata.Href);
        Assert.Equal(first.ContentStartOffset, replacement.Revision.ContentStartOffset);
        Assert.Equal(KnowledgePublicationOutcome.Published,
            await workflow.PublishReviewedAsync(first.DocumentId, replacementId, token));
        var republished = Assert.IsType<KnowledgeRevisionReview>(
            await workflow.ReviewAsync(first.DocumentId, replacementId, token));
        Assert.True(republished.IsPublished);

        Assert.Equal(KnowledgeRetractionOutcome.Retracted,
            await workflow.RetractAsync(first.DocumentId, token));
        Assert.DoesNotContain(await projects.ListAsync(token), project => project.Metadata.Id == metadata.Id);
    }

    [Fact]
    public async Task DuplicateActiveProjectIdReturnsAStablePublicationConflict()
    {
        await using var operatorSource = OpenTestSource("KNOWLEDGE_TEST_OPERATOR");
        var store = new PostgresKnowledgeDocumentStore(operatorSource);
        var workflow = new KnowledgeDocumentWorkflow(store);
        var metadata = new ProjectMetadata(
            "duplicate-fixture",
            new("First", "Summary", "Detail"),
            new("Primero", "Resumen", "Detalle"),
            ["React"]);
        var first = ProjectRevision(Guid.NewGuid(), metadata);
        var second = ProjectRevision(Guid.NewGuid(), metadata);
        var token = CancellationToken.None;

        await store.AppendDraftAsync(first, token);
        await store.AppendDraftAsync(second, token);
        Assert.Equal(KnowledgePublicationOutcome.Published,
            await workflow.PublishReviewedAsync(first.DocumentId, first.Id, token));
        Assert.Equal(KnowledgePublicationOutcome.ProjectIdConflict,
            await workflow.PublishReviewedAsync(second.DocumentId, second.Id, token));
    }

    [Fact]
    public async Task PublicationIsAtomicAndOnlyActivePassagesAreReadable()
    {
        await using var operatorSource = OpenTestSource("KNOWLEDGE_TEST_OPERATOR");
        await using var readerSource = OpenTestSource("KNOWLEDGE_TEST_READER");
        var store = new PostgresKnowledgeDocumentStore(operatorSource);
        var reader = new PostgresPublishedKnowledgeReader(readerSource);
        var first = Draft(Guid.NewGuid(), "Original 'quoted' fixture.");
        var second = Draft(first.DocumentId, "Replacement fixture.");
        var firstChunk = Chunk(first);
        var secondChunk = Chunk(second);
        var token = CancellationToken.None;

        Assert.Equal(1, await store.AppendDraftAsync(first, token));
        Assert.Null(await reader.FetchAsync(firstChunk.Id, token));
        Assert.False(await store.PublishAsync(first.DocumentId, first.Id, token));
        Assert.False(await store.StoreIndexAsync(first.Id, [firstChunk], token));
        Assert.True(await store.ApproveAsync(first.Id, token));
        Assert.False(await store.ApproveAsync(first.Id, token));
        Assert.False(await store.PublishAsync(first.DocumentId, first.Id, token));
        Assert.True(await store.StoreIndexAsync(first.Id, [firstChunk], token));
        Assert.False(await store.StoreIndexAsync(first.Id, [firstChunk], token));
        Assert.True(await store.PublishAsync(first.DocumentId, first.Id, token));
        var passage = Assert.IsType<Portfolio.Application.Knowledge.PublishedPassage>(
            await reader.FetchAsync(firstChunk.Id, token));
        Assert.Equal(first.Content, passage.Text);
        Assert.Equal(first.Id, passage.RevisionId);
        Assert.Equal(first.DocumentId, passage.DocumentId);

        Assert.Equal(2, await store.AppendDraftAsync(second, token));
        Assert.True(await store.ApproveAsync(second.Id, token));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            store.StoreIndexAsync(second.Id, [secondChunk with { Passage = "wrong" }], token));
        Assert.False(await store.PublishAsync(first.DocumentId, second.Id, token));
        Assert.NotNull(await reader.FetchAsync(firstChunk.Id, token));
        Assert.Null(await reader.FetchAsync(secondChunk.Id, token));
        Assert.True(await store.StoreIndexAsync(second.Id, [secondChunk], token));
        Assert.False(await store.PublishAsync(Guid.NewGuid(), second.Id, token));
        Assert.True(await store.PublishAsync(first.DocumentId, second.Id, token));
        Assert.Null(await reader.FetchAsync(firstChunk.Id, token));
        Assert.NotNull(await reader.FetchAsync(secondChunk.Id, token));
        Assert.Equal(KnowledgeRetractionOutcome.Retracted, await store.RetractAsync(first.DocumentId, token));
        Assert.Equal(KnowledgeRetractionOutcome.NotPublished, await store.RetractAsync(first.DocumentId, token));
        Assert.Equal(KnowledgeRetractionOutcome.NotFound, await store.RetractAsync(Guid.NewGuid(), token));
        Assert.Null(await reader.FetchAsync(secondChunk.Id, token));

        await using var forbidden = readerSource.CreateCommand("SELECT content FROM knowledge.revisions");
        var error = await Assert.ThrowsAsync<PostgresException>(() => forbidden.ExecuteScalarAsync(token));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, error.SqlState);
    }

    [Fact]
    public async Task ConcurrentDraftsGetDistinctRevisionNumbersAndCancellationIsHonored()
    {
        await using var source = OpenTestSource("KNOWLEDGE_TEST_OPERATOR");
        await using var readerSource = OpenTestSource("KNOWLEDGE_TEST_READER");
        var store = new PostgresKnowledgeDocumentStore(source);
        var reader = new PostgresPublishedKnowledgeReader(readerSource);
        var document = Guid.NewGuid();
        var first = Draft(document, "First fixture");
        var second = Draft(document, "Second fixture");
        var token = CancellationToken.None;

        var numbers = await Task.WhenAll(store.AppendDraftAsync(first, token), store.AppendDraftAsync(second, token));
        Assert.Equal(new[] { 1, 2 }, numbers.Order());
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.AppendDraftAsync(first, cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.ApproveAsync(first.Id, cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.StoreIndexAsync(first.Id, [Chunk(first)], cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.PublishAsync(document, first.Id, cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => reader.FetchAsync(Guid.NewGuid(), cancellation.Token));
    }

    [Fact]
    public async Task ImportsAndIndexesApprovedStoredTextWithoutPublishingAutomatically()
    {
        await using var source = OpenTestSource("KNOWLEDGE_TEST_OPERATOR");
        await using var readerSource = OpenTestSource("KNOWLEDGE_TEST_READER");
        var store = new PostgresKnowledgeDocumentStore(source);
        var reader = new PostgresPublishedKnowledgeReader(readerSource);
        var ingestion = new KnowledgeIngestion(store);
        var token = CancellationToken.None;
        var request = new KnowledgeImportRequest(Guid.NewGuid(), Guid.NewGuid(), "Synthetic title",
            "es", "fixture", "knowledge.md");
        using var input = new MemoryStream(Encoding.UTF8.GetBytes("# Prueba\r\n\r\nArquitectura de ejemplo"));
        Assert.Equal(1, await ingestion.ImportAsync(request, input, token));
        Assert.False(await ingestion.IndexAsync(request.RevisionId, token));
        Assert.False(await ingestion.IndexAsync(Guid.NewGuid(), token));
        Assert.True(await store.ApproveAsync(request.RevisionId, token));
        var revision = Assert.IsType<KnowledgeRevision>(
            await store.GetApprovedUnindexedRevisionAsync(request.RevisionId, token));
        var chunk = Assert.Single(KnowledgeChunker.Split(revision, token));
        Assert.True(await ingestion.IndexAsync(request.RevisionId, token));
        Assert.False(await ingestion.IndexAsync(request.RevisionId, token));
        Assert.Null(await reader.FetchAsync(chunk.Id, token));
        Assert.True(await store.PublishAsync(request.DocumentId, request.RevisionId, token));
        var passage = Assert.IsType<PublishedPassage>(await reader.FetchAsync(chunk.Id, token));
        Assert.Equal("# Prueba\n\nArquitectura de ejemplo", passage.Text);
        await using var lexical = readerSource.CreateCommand("""
            SELECT count(*) FROM knowledge.published_chunks WHERE id = @id
            AND lexical_document @@ plainto_tsquery('pg_catalog.simple', 'arquitectura')
            """);
        lexical.Parameters.AddWithValue("id", chunk.Id);
        Assert.Equal(1L, (long)(await lexical.ExecuteScalarAsync(token))!);
        Assert.Equal(KnowledgeRetractionOutcome.Retracted, await store.RetractAsync(request.DocumentId, token));
        Assert.Equal(0L, (long)(await lexical.ExecuteScalarAsync(token))!);
    }

    [Fact]
    public async Task SemanticSearchUsesOnlyPublishedCompatibleVectors()
    {
        await using var operatorSource = OpenTestSource("KNOWLEDGE_TEST_OPERATOR");
        await using var readerSource = OpenTestSource("KNOWLEDGE_TEST_READER");
        var store = new PostgresKnowledgeDocumentStore(operatorSource);
        var model = new EmbeddingModelDescriptor("synthetic/" + Guid.NewGuid().ToString("N"), "v1", 3);
        var provider = new DeterministicEmbeddingProvider(model);
        var generator = new EmbeddingGenerator(provider);
        var indexer = new KnowledgeEmbeddingIndexer(generator, new PostgresKnowledgeEmbeddingStore(operatorSource));
        var workflow = new KnowledgeDocumentWorkflow(store, indexer);
        var published = Draft(Guid.NewGuid(), "Synthetic semantic portfolio content.");
        var unpublished = Draft(Guid.NewGuid(), "Synthetic unpublished semantic content.");
        var token = CancellationToken.None;

        await store.AppendDraftAsync(published, token);
        await store.AppendDraftAsync(unpublished, token);
        Assert.Equal(KnowledgePublicationOutcome.Published,
            await workflow.PublishReviewedAsync(published.DocumentId, published.Id, token));
        Assert.True(await store.ApproveAsync(unpublished.Id, token));
        Assert.True(await new KnowledgeIngestion(store).IndexAsync(unpublished.Id, token));
        Assert.True(await indexer.IndexAsync(unpublished, token));

        var reader = new PostgresSemanticKnowledgeReader(readerSource);
        var query = (await generator.EmbedAsync([published.Content], EmbeddingPurpose.Query, token)).Vectors[0];
        var result = Assert.Single(await reader.SearchAsync(query, "en", 5, token));
        Assert.Equal(published.Content, result.Text);
        Assert.Equal(published.DocumentId, result.DocumentId);
        Assert.Equal(published.Id, result.RevisionId);
        Assert.Empty(await reader.SearchAsync(query, "es", 5, token));
        var incompatible = query with { Model = new EmbeddingModelDescriptor(model.ModelId, "v2", 3) };
        Assert.Empty(await reader.SearchAsync(incompatible, "en", 5, token));
        Assert.Equal(KnowledgeRetractionOutcome.Retracted, await workflow.RetractAsync(published.DocumentId, token));
        Assert.Empty(await reader.SearchAsync(query, "en", 5, token));
    }

    [Fact]
    public async Task PublishedSearchRanksLexicallyAndExcludesUnpublishedAndOtherLocales()
    {
        await using var operatorSource = OpenTestSource("KNOWLEDGE_TEST_OPERATOR");
        await using var readerSource = OpenTestSource("KNOWLEDGE_TEST_READER");
        var store = new PostgresKnowledgeDocumentStore(operatorSource);
        var queries = new PublishedKnowledgeQueries(new PostgresPublishedKnowledgeReader(readerSource));
        var token = CancellationToken.None;
        var stronglyRelevant = Draft(Guid.NewGuid(), "account authentication account");
        var weaklyRelevant = Draft(Guid.NewGuid(), "account");
        var unpublished = Draft(Guid.NewGuid(), "account authentication unpublished");
        var spanish = new KnowledgeRevision(Guid.NewGuid(), Guid.NewGuid(), "Synthetic Spanish title",
            "es", "synthetic source", "cuenta autenticacion");

        async Task<KnowledgeChunk> IndexAsync(KnowledgeRevision revision, bool publish)
        {
            await store.AppendDraftAsync(revision, token);
            Assert.True(await store.ApproveAsync(revision.Id, token));
            var chunk = Assert.Single(KnowledgeChunker.Split(revision, token));
            Assert.True(await store.StoreIndexAsync(revision.Id, [chunk], token));
            if (publish)
            {
                Assert.True(await store.PublishAsync(revision.DocumentId, revision.Id, token));
            }

            return chunk;
        }

        var strongChunk = await IndexAsync(stronglyRelevant, publish: true);
        var weakChunk = await IndexAsync(weaklyRelevant, publish: true);
        var draftChunk = await IndexAsync(unpublished, publish: false);
        var spanishChunk = await IndexAsync(spanish, publish: true);

        var englishResults = await queries.SearchAsync("account authentication", "en", token);
        Assert.Equal(strongChunk.Id, englishResults[0].Id);
        Assert.Equal(stronglyRelevant.DocumentId, englishResults[0].DocumentId);
        Assert.Equal(stronglyRelevant.Id, englishResults[0].RevisionId);
        Assert.Contains(weakChunk.Id, englishResults.Select(item => item.Id));
        Assert.DoesNotContain(draftChunk.Id, englishResults.Select(item => item.Id));
        Assert.DoesNotContain(spanishChunk.Id, englishResults.Select(item => item.Id));

        var spanishResults = await queries.SearchAsync("cuenta autenticacion", "es", token);
        Assert.Equal(spanishChunk.Id, Assert.Single(spanishResults).Id);

        Assert.Equal(KnowledgeRetractionOutcome.Retracted,
            await store.RetractAsync(stronglyRelevant.DocumentId, token));
        Assert.DoesNotContain(strongChunk.Id,
            (await queries.SearchAsync("account authentication", "en", token)).Select(item => item.Id));
        Assert.Null(await queries.FetchAsync(strongChunk.Id, token));
    }

    [Fact]
    public async Task OperatorWorkflowReviewsPublishesReindexesAndRetracts()
    {
        await using var source = OpenTestSource("KNOWLEDGE_TEST_OPERATOR");
        await using var readerSource = OpenTestSource("KNOWLEDGE_TEST_READER");
        var store = new PostgresKnowledgeDocumentStore(source);
        var reader = new PostgresPublishedKnowledgeReader(readerSource);
        var workflow = new KnowledgeDocumentWorkflow(store);
        var token = CancellationToken.None;
        var first = Draft(Guid.NewGuid(), "Original content.");
        await store.AppendDraftAsync(first, token);
        var review = Assert.IsType<KnowledgeRevisionReview>(
            await workflow.ReviewAsync(first.DocumentId, first.Id, token));
        Assert.Equal(first.Content, review.Revision.Content);
        Assert.Equal(1, review.RevisionNumber);
        Assert.Null(review.ApprovedAt);
        Assert.Null(review.IndexedAt);
        Assert.False(review.IsPublished);
        Assert.Null(await workflow.ReviewAsync(Guid.NewGuid(), first.Id, token));
        Assert.Equal(KnowledgePublicationOutcome.NotFound,
            await workflow.PublishReviewedAsync(Guid.NewGuid(), first.Id, token));

        Assert.Equal(KnowledgePublicationOutcome.Published,
            await workflow.PublishReviewedAsync(first.DocumentId, first.Id, token));
        review = Assert.IsType<KnowledgeRevisionReview>(
            await workflow.ReviewAsync(first.DocumentId, first.Id, token));
        Assert.NotNull(review.ApprovedAt);
        Assert.NotNull(review.IndexedAt);
        Assert.True(review.IsPublished);
        var firstChunk = Assert.Single(KnowledgeChunker.Split(first, token));

        var replacementId = Guid.NewGuid();
        Assert.Equal(2, await workflow.StageReindexAsync(first.DocumentId, first.Id, replacementId, token));
        var replacement = Assert.IsType<KnowledgeRevisionReview>(
            await workflow.ReviewAsync(first.DocumentId, replacementId, token));
        Assert.Equal(first.ContentHash, replacement.Revision.ContentHash);
        Assert.False(replacement.IsPublished);
        Assert.Null(replacement.ApprovedAt);
        var replacementChunk = Assert.Single(KnowledgeChunker.Split(replacement.Revision, token));
        Assert.NotNull(await reader.FetchAsync(firstChunk.Id, token));
        Assert.Null(await reader.FetchAsync(replacementChunk.Id, token));

        Assert.Equal(KnowledgePublicationOutcome.Published,
            await workflow.PublishReviewedAsync(first.DocumentId, replacementId, token));
        Assert.Null(await reader.FetchAsync(firstChunk.Id, token));
        Assert.NotNull(await reader.FetchAsync(replacementChunk.Id, token));
        Assert.Equal(KnowledgeRetractionOutcome.Retracted, await workflow.RetractAsync(first.DocumentId, token));
        Assert.Equal(KnowledgeRetractionOutcome.NotPublished, await workflow.RetractAsync(first.DocumentId, token));
        Assert.Null(await reader.FetchAsync(replacementChunk.Id, token));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            workflow.ReviewAsync(first.DocumentId, first.Id, cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            workflow.RetractAsync(first.DocumentId, cancellation.Token));
    }

    [Fact]
    public async Task WorkflowIndexFailureLeavesPreviousPublicationIntact()
    {
        await using var source = OpenTestSource("KNOWLEDGE_TEST_OPERATOR");
        await using var readerSource = OpenTestSource("KNOWLEDGE_TEST_READER");
        var store = new PostgresKnowledgeDocumentStore(source);
        var reader = new PostgresPublishedKnowledgeReader(readerSource);
        var workflow = new KnowledgeDocumentWorkflow(store);
        var token = CancellationToken.None;
        var first = Draft(Guid.NewGuid(), "Original fixture.");
        var second = Draft(first.DocumentId, "Replacement fixture.");
        var secondChunk = Assert.Single(KnowledgeChunker.Split(second, token));
        var occupied = Chunk(first) with { Id = secondChunk.Id };
        await store.AppendDraftAsync(first, token);
        await store.ApproveAsync(first.Id, token);
        Assert.True(await store.StoreIndexAsync(first.Id, [occupied], token));
        Assert.True(await store.PublishAsync(first.DocumentId, first.Id, token));
        await store.AppendDraftAsync(second, token);

        Assert.Equal(KnowledgePublicationOutcome.IndexingRejected,
            await workflow.PublishReviewedAsync(second.DocumentId, second.Id, token));
        var review = Assert.IsType<KnowledgeRevisionReview>(
            await workflow.ReviewAsync(second.DocumentId, second.Id, token));
        Assert.NotNull(review.ApprovedAt);
        Assert.Null(review.IndexedAt);
        Assert.False(review.IsPublished);
        var passage = Assert.IsType<PublishedPassage>(await reader.FetchAsync(occupied.Id, token));
        Assert.Equal(first.Id, passage.RevisionId);
        Assert.Equal(first.Content, passage.Text);
    }

    [Fact]
    public async Task ConcurrentIndexAttemptsCommitOnlyOnce()
    {
        await using var source = OpenTestSource("KNOWLEDGE_TEST_OPERATOR");
        var store = new PostgresKnowledgeDocumentStore(source);
        var draft = Draft(Guid.NewGuid(), "Concurrent index fixture");
        var chunk = Chunk(draft);
        var token = CancellationToken.None;
        await store.AppendDraftAsync(draft, token);
        Assert.True(await store.ApproveAsync(draft.Id, token));

        var results = await Task.WhenAll(
            store.StoreIndexAsync(draft.Id, [chunk], token),
            store.StoreIndexAsync(draft.Id, [chunk], token));
        Assert.Single(results, result => result);
        Assert.True(await store.PublishAsync(draft.DocumentId, draft.Id, token));
        Assert.Null(await store.GetApprovedUnindexedRevisionAsync(draft.Id, token));
    }

    [Fact]
    public async Task FailedChunkInsertRollsBackEntireIndex()
    {
        await using var source = OpenTestSource("KNOWLEDGE_TEST_OPERATOR");
        var store = new PostgresKnowledgeDocumentStore(source);
        var first = Draft(Guid.NewGuid(), "Existing");
        var second = Draft(Guid.NewGuid(), "One Two");
        var occupied = Chunk(first);
        var initial = new KnowledgeChunk(Guid.NewGuid(), 0, 0, 3, "One");
        var collision = new KnowledgeChunk(occupied.Id, 1, 4, 7, "Two");
        var token = CancellationToken.None;
        await store.AppendDraftAsync(first, token);
        await store.ApproveAsync(first.Id, token);
        Assert.True(await store.StoreIndexAsync(first.Id, [occupied], token));
        await store.AppendDraftAsync(second, token);
        await store.ApproveAsync(second.Id, token);
        Assert.False(await store.StoreIndexAsync(second.Id, [initial, collision], token));
        Assert.NotNull(await store.GetApprovedUnindexedRevisionAsync(second.Id, token));
        Assert.False(await store.PublishAsync(second.DocumentId, second.Id, token));
        Assert.True(await store.StoreIndexAsync(second.Id, [initial, collision with { Id = Guid.NewGuid() }], token));
        Assert.True(await store.PublishAsync(second.DocumentId, second.Id, token));
    }
}
