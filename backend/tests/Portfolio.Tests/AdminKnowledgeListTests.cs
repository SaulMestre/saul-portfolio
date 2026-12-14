using System.Text.Json;
using Npgsql;
using Portfolio.Application.Administration;
using Portfolio.Application.Knowledge;
using Portfolio.Domain.Knowledge;
using Portfolio.Infrastructure.Administration;
using Portfolio.Infrastructure.Knowledge;
using Xunit;

namespace Portfolio.Tests;

public sealed class AdminKnowledgeListTests
{
    [Fact]
    public async Task KeysetPagesAreStableAndSummariesReflectLifecycleWithoutContent()
    {
        await using var source = OpenTestSource("KNOWLEDGE_TEST_OPERATOR");
        var store = new PostgresKnowledgeDocumentStore(source);
        var workflow = new KnowledgeDocumentWorkflow(store);
        var token = CancellationToken.None;

        var draft = Revision("Sensitive synthetic draft body.");
        await store.AppendDraftAsync(draft, token);

        var approved = Revision("Sensitive synthetic approved body.");
        await store.AppendDraftAsync(approved, token);
        Assert.True(await store.ApproveAsync(approved.Id, token));

        var published = Revision("Sensitive synthetic published body.");
        await store.AppendDraftAsync(published, token);
        Assert.Equal(KnowledgePublicationOutcome.Published,
            await workflow.PublishReviewedAsync(published.DocumentId, published.Id, token));

        var retracted = Revision("Sensitive synthetic retracted body.");
        await store.AppendDraftAsync(retracted, token);
        Assert.Equal(KnowledgePublicationOutcome.Published,
            await workflow.PublishReviewedAsync(retracted.DocumentId, retracted.Id, token));
        Assert.Equal(KnowledgeRetractionOutcome.Retracted,
            await workflow.RetractAsync(retracted.DocumentId, token));
        var auditStore = new PostgresAdminAuditStore(source);
        await auditStore.AppendAsync(new AdminAuditEvent(
            Guid.NewGuid(),
            DateTimeOffset.UtcNow,
            123456,
            "knowledge.retract",
            "retracted",
            Guid.NewGuid(),
            retracted.DocumentId,
            retracted.Id), token);
        // A failed attempt to publish must not erase the confirmed retraction.
        await auditStore.AppendAsync(new AdminAuditEvent(
            Guid.NewGuid(),
            DateTimeOffset.UtcNow.AddSeconds(1),
            123456,
            "knowledge.publish",
            "publication_rejected",
            Guid.NewGuid(),
            retracted.DocumentId,
            retracted.Id), token);

        var publishedWithDraft = Revision("Sensitive synthetic replacement body.");
        await store.AppendDraftAsync(publishedWithDraft, token);
        Assert.Equal(KnowledgePublicationOutcome.Published,
            await workflow.PublishReviewedAsync(publishedWithDraft.DocumentId, publishedWithDraft.Id, token));
        var latestDraft = new KnowledgeRevision(
            publishedWithDraft.DocumentId,
            Guid.NewGuid(),
            "Synthetic title",
            "en",
            "synthetic source",
            "Sensitive latest draft body.");
        await store.AppendDraftAsync(latestDraft, token);

        var firstPage = await store.ListSummariesAsync(null, 2, token);
        var secondPage = await store.ListSummariesAsync(firstPage.NextCursor, 2, token);
        Assert.NotNull(firstPage.NextCursor);
        Assert.NotNull(secondPage.PreviousCursor);
        var previousPage = await store.ListSummariesAsync(secondPage.PreviousCursor, 2, token);
        Assert.Equal(
            firstPage.Items.Select(summary => summary.DocumentId),
            previousPage.Items.Select(summary => summary.DocumentId));

        var all = new List<KnowledgeDocumentSummary>();
        KnowledgeDocumentCursor? cursor = null;
        do
        {
            var page = await store.ListSummariesAsync(cursor, 2, token);
            all.AddRange(page.Items);
            cursor = page.NextCursor;
        } while (cursor is not null);

        Assert.Equal(all.Count, all.Select(summary => summary.DocumentId).Distinct().Count());
        Assert.Equal(
            all.OrderByDescending(summary => summary.CreatedAt)
                .ThenByDescending(summary => summary.DocumentId),
            all);

        var draftSummary = Assert.Single(all, summary => summary.DocumentId == draft.DocumentId);
        Assert.Equal(KnowledgeLatestRevisionState.Draft, draftSummary.LatestRevisionState);
        Assert.Equal(KnowledgePublicationStatus.NotPublished, draftSummary.PublicationStatus);
        Assert.Null(draftSummary.ActiveRevisionId);

        var approvedSummary = Assert.Single(all, summary => summary.DocumentId == approved.DocumentId);
        Assert.Equal(KnowledgeLatestRevisionState.Approved, approvedSummary.LatestRevisionState);
        Assert.Equal(KnowledgePublicationStatus.NotPublished, approvedSummary.PublicationStatus);

        var publishedSummary = Assert.Single(all, summary => summary.DocumentId == published.DocumentId);
        Assert.Equal(KnowledgeLatestRevisionState.Published, publishedSummary.LatestRevisionState);
        Assert.Equal(KnowledgePublicationStatus.Published, publishedSummary.PublicationStatus);
        Assert.Equal(published.Id, publishedSummary.ActiveRevisionId);
        Assert.DoesNotContain(published.Content, JsonSerializer.Serialize(publishedSummary));

        var retractedSummary = Assert.Single(all, summary => summary.DocumentId == retracted.DocumentId);
        Assert.Equal(KnowledgeLatestRevisionState.Indexed, retractedSummary.LatestRevisionState);
        Assert.Equal(KnowledgePublicationStatus.Retracted, retractedSummary.PublicationStatus);
        Assert.Null(retractedSummary.ActiveRevisionId);

        var latestDraftSummary = Assert.Single(
            all, summary => summary.DocumentId == publishedWithDraft.DocumentId);
        Assert.Equal(latestDraft.Id, latestDraftSummary.LatestRevisionId);
        Assert.Equal(KnowledgeLatestRevisionState.Draft, latestDraftSummary.LatestRevisionState);
        Assert.Equal(KnowledgePublicationStatus.Published, latestDraftSummary.PublicationStatus);
        Assert.Equal(publishedWithDraft.Id, latestDraftSummary.ActiveRevisionId);
    }

    [Fact]
    public async Task PublicationHistorySurvivesRetractionWithoutAnyAuditEvents()
    {
        await using var source = OpenTestSource("KNOWLEDGE_TEST_OPERATOR");
        var store = new PostgresKnowledgeDocumentStore(source);
        var workflow = new KnowledgeDocumentWorkflow(store);
        var token = CancellationToken.None;
        var revision = Revision("Synthetic publication history.");
        await store.AppendDraftAsync(revision, token);
        Assert.False(await store.PublishAsync(revision.DocumentId, revision.Id, token));
        Assert.Equal(KnowledgePublicationStatus.NotPublished, await StatusAsync());

        Assert.Equal(KnowledgePublicationOutcome.Published,
            await workflow.PublishReviewedAsync(revision.DocumentId, revision.Id, token));
        Assert.Equal(KnowledgePublicationStatus.Published, await StatusAsync());
        var outcomes = await Task.WhenAll(
            store.RetractAsync(revision.DocumentId, token),
            store.RetractAsync(revision.DocumentId, token));
        Assert.Single(outcomes, outcome => outcome == KnowledgeRetractionOutcome.Retracted);
        Assert.Single(outcomes, outcome => outcome == KnowledgeRetractionOutcome.NotPublished);
        Assert.Equal(KnowledgePublicationStatus.Retracted, await StatusAsync());

        async Task<KnowledgePublicationStatus> StatusAsync()
        {
            KnowledgeDocumentCursor? cursor = null;
            do
            {
                var page = await store.ListSummariesAsync(cursor, 50, token);
                var summary = page.Items.SingleOrDefault(item => item.DocumentId == revision.DocumentId);
                if (summary is not null)
                {
                    return summary.PublicationStatus;
                }

                cursor = page.NextCursor;
            } while (cursor is not null);
            throw new InvalidOperationException("Synthetic document was not found.");
        }
    }

    [Fact]
    public async Task SummaryPageSizeIsBoundedAndAnAfterCursorCanReturnAnEmptyPage()
    {
        await using var source = OpenTestSource("KNOWLEDGE_TEST_OPERATOR");
        var store = new PostgresKnowledgeDocumentStore(source);
        var token = CancellationToken.None;

        for (var index = 0; index < 51; index++)
        {
            await store.AppendDraftAsync(Revision($"Synthetic bounded page {index}."), token);
        }

        var page = await store.ListSummariesAsync(null, 50, token);
        Assert.Equal(50, page.Items.Count);
        Assert.NotNull(page.NextCursor);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            store.ListSummariesAsync(null, 51, token));

        var empty = await store.ListSummariesAsync(
            new KnowledgeDocumentCursor(
                DateTime.SpecifyKind(DateTime.MinValue, DateTimeKind.Utc),
                Guid.Empty,
                KnowledgeDocumentCursorDirection.After),
            20,
            token);
        Assert.Empty(empty.Items);
        Assert.Null(empty.NextCursor);
        Assert.Null(empty.PreviousCursor);
    }

    private static KnowledgeRevision Revision(string content) =>
        new(Guid.NewGuid(), Guid.NewGuid(), "Synthetic title", "en", "synthetic source", content);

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
}
