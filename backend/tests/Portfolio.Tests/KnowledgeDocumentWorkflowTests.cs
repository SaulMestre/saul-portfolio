using Portfolio.Application.Knowledge;
using Portfolio.Domain.Knowledge;
using Xunit;

namespace Portfolio.Tests;

public sealed class KnowledgeDocumentWorkflowTests
{
    private static KnowledgeRevision Revision() =>
        new(Guid.NewGuid(), Guid.NewGuid(), "Synthetic title", "en", "fixture", "Synthetic content.");

    [Fact]
    public async Task PublishApprovesIndexesAndPublishesInOrder()
    {
        var revision = Revision();
        var store = new WorkflowStore(revision);
        var workflow = new KnowledgeDocumentWorkflow(store);

        Assert.Equal(KnowledgePublicationOutcome.Published,
            await workflow.PublishReviewedAsync(revision.DocumentId, revision.Id, CancellationToken.None));
        Assert.Equal(new[] { "review", "approve", "load", "index", "publish" }, store.Calls);
    }

    [Theory]
    [InlineData("review", KnowledgePublicationOutcome.NotFound)]
    [InlineData("approve", KnowledgePublicationOutcome.ApprovalRejected)]
    [InlineData("index", KnowledgePublicationOutcome.IndexingRejected)]
    [InlineData("publish", KnowledgePublicationOutcome.PublicationRejected)]
    public async Task RejectedStepsNeverReportSuccess(string failure, KnowledgePublicationOutcome expected)
    {
        var revision = Revision();
        var store = new WorkflowStore(revision) { Reject = failure };
        var workflow = new KnowledgeDocumentWorkflow(store);

        Assert.Equal(expected,
            await workflow.PublishReviewedAsync(revision.DocumentId, revision.Id, CancellationToken.None));
        Assert.Equal(failure, store.Calls[^1]);
    }

    [Fact]
    public async Task AlreadyApprovedAndIndexedRevisionCanBePublishedWithoutRepeatingIndex()
    {
        var revision = Revision();
        var store = new WorkflowStore(revision) { Approved = true, Indexed = true };
        var workflow = new KnowledgeDocumentWorkflow(store);

        Assert.Equal(KnowledgePublicationOutcome.Published,
            await workflow.PublishReviewedAsync(revision.DocumentId, revision.Id, CancellationToken.None));
        Assert.Equal(new[] { "review", "publish" }, store.Calls);
    }

    [Fact]
    public async Task FailedIndexCanBeRetriedWithoutReapproval()
    {
        var revision = Revision();
        var store = new WorkflowStore(revision) { Reject = "index" };
        var workflow = new KnowledgeDocumentWorkflow(store);
        var token = CancellationToken.None;

        Assert.Equal(KnowledgePublicationOutcome.IndexingRejected,
            await workflow.PublishReviewedAsync(revision.DocumentId, revision.Id, token));
        store.Reject = null;
        store.Calls.Clear();
        Assert.Equal(KnowledgePublicationOutcome.Published,
            await workflow.PublishReviewedAsync(revision.DocumentId, revision.Id, token));
        Assert.Equal(new[] { "review", "load", "index", "publish" }, store.Calls);
    }

    [Fact]
    public async Task UnexpectedFailureAndCancellationAreNotReportedAsSuccess()
    {
        var revision = Revision();
        var store = new WorkflowStore(revision) { Reject = "throw" };
        var workflow = new KnowledgeDocumentWorkflow(store);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            workflow.PublishReviewedAsync(revision.DocumentId, revision.Id, CancellationToken.None));
        Assert.DoesNotContain("publish", store.Calls);

        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        store.Calls.Clear();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            workflow.PublishReviewedAsync(revision.DocumentId, revision.Id, cancellation.Token));
        Assert.Empty(store.Calls);
    }

    [Fact]
    public async Task ReindexStagesOnlyAnApprovedSourceAsANewDraft()
    {
        var revision = Revision();
        var store = new WorkflowStore(revision);
        var workflow = new KnowledgeDocumentWorkflow(store);
        var replacementId = Guid.NewGuid();
        var token = CancellationToken.None;

        Assert.Null(await workflow.StageReindexAsync(revision.DocumentId, revision.Id, replacementId, token));
        Assert.Null(store.Appended);
        store.Approved = true;
        Assert.Equal(2, await workflow.StageReindexAsync(revision.DocumentId, revision.Id, replacementId, token));
        var replacement = Assert.IsType<KnowledgeRevision>(store.Appended);
        Assert.Equal(revision.DocumentId, replacement.DocumentId);
        Assert.Equal(replacementId, replacement.Id);
        Assert.Equal(revision.ContentHash, replacement.ContentHash);
        Assert.Equal(revision.Title, replacement.Title);
        Assert.Equal(revision.Locale, replacement.Locale);
        Assert.Equal(revision.SourceReference, replacement.SourceReference);
        Assert.DoesNotContain("publish", store.Calls);
    }

    private sealed class WorkflowStore(KnowledgeRevision revision) : IKnowledgeDocumentStore
    {
        public List<string> Calls { get; } = [];
        public string? Reject { get; set; }
        public bool Approved { get; set; }
        public bool Indexed { get; set; }
        public KnowledgeRevision? Appended { get; private set; }

        public Task<KnowledgeDocumentPage> ListSummariesAsync(
            KnowledgeDocumentCursor? cursor,
            int limit,
            CancellationToken cancellationToken) =>
            Task.FromResult(new KnowledgeDocumentPage([], null, null));

        public Task<KnowledgeRevisionReview?> GetRevisionForReviewAsync(Guid documentId, Guid revisionId,
            CancellationToken cancellationToken)
        {
            Calls.Add("review");
            var now = DateTime.UtcNow;
            return Task.FromResult<KnowledgeRevisionReview?>(
                Reject == "review" || documentId != revision.DocumentId || revisionId != revision.Id
                    ? null : new(revision, 1, now, Approved ? now : null, Indexed ? now : null, false));
        }

        public Task<int> AppendDraftAsync(KnowledgeRevision draft, CancellationToken cancellationToken)
        {
            Calls.Add("append");
            Appended = draft;
            return Task.FromResult(2);
        }

        public Task<bool> ApproveAsync(Guid revisionId, CancellationToken cancellationToken)
        {
            Calls.Add("approve");
            Approved = Reject != "approve";
            return Task.FromResult(Approved);
        }

        public Task<KnowledgeRevision?> GetApprovedUnindexedRevisionAsync(Guid revisionId,
            CancellationToken cancellationToken)
        {
            Calls.Add("load");
            return Task.FromResult<KnowledgeRevision?>(Approved && !Indexed ? revision : null);
        }

        public Task<bool> StoreIndexAsync(Guid revisionId, IReadOnlyList<KnowledgeChunk> chunks,
            CancellationToken cancellationToken)
        {
            Calls.Add("index");
            if (Reject == "throw")
            {
                throw new InvalidOperationException("Synthetic failure.");
            }

            Indexed = Reject != "index";
            return Task.FromResult(Indexed);
        }

        public Task<bool> PublishAsync(Guid documentId, Guid revisionId, CancellationToken cancellationToken)
        {
            Calls.Add("publish");
            return Task.FromResult(Reject != "publish" && Indexed);
        }

        public Task<KnowledgeRetractionOutcome> RetractAsync(Guid documentId, CancellationToken cancellationToken) =>
            Task.FromResult(KnowledgeRetractionOutcome.Retracted);
    }
}
