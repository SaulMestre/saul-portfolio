using System.Text;
using Portfolio.Application.Knowledge;
using Portfolio.Domain.Knowledge;
using Xunit;

namespace Portfolio.Tests;

public sealed class KnowledgeAdminWorkflowTests
{
    [Fact]
    public async Task ImportCreatesReviewableDraftWithoutChangingPublishedRevision()
    {
        var documentId = Guid.NewGuid();
        var published = new KnowledgeRevision(documentId, Guid.NewGuid(), "Published", "en", "owner-upload",
            "Previously published synthetic content.");
        var store = new TrackingKnowledgeStore(published);
        var ingestion = new KnowledgeIngestion(store);
        var draftId = Guid.NewGuid();
        var request = new KnowledgeImportRequest(documentId, draftId, "New draft", "es", "owner-upload",
            "draft.md");
        using var content = new MemoryStream(Encoding.UTF8.GetBytes("# Synthetic draft\nReview before publishing."));

        var revisionNumber = await ingestion.ImportAsync(request, content, CancellationToken.None);
        var review = await new KnowledgeDocumentWorkflow(store)
            .ReviewAsync(documentId, draftId, CancellationToken.None);

        Assert.Equal(2, revisionNumber);
        Assert.Equal(published.Id, store.PublishedRevisionId);
        Assert.Equal(1, store.AppendCount);
        Assert.NotNull(review);
        Assert.Equal(2, review.RevisionNumber);
        Assert.Equal("New draft", review.Revision.Title);
        Assert.Equal("es", review.Revision.Locale);
        Assert.Equal("# Synthetic draft\nReview before publishing.", review.Revision.Content);
        Assert.Null(review.ApprovedAt);
        Assert.Null(review.IndexedAt);
        Assert.False(review.IsPublished);
        Assert.DoesNotContain("publish", store.Calls);
    }

    [Fact]
    public async Task ImportValidationAndCancellationNeverAppendADraft()
    {
        var store = new TrackingKnowledgeStore(null);
        var ingestion = new KnowledgeIngestion(store);
        var request = new KnowledgeImportRequest(Guid.NewGuid(), Guid.NewGuid(), "Synthetic", "en",
            "owner-upload", "document.md");

        using var unsupported = new MemoryStream(Encoding.UTF8.GetBytes("synthetic"));
        await Assert.ThrowsAsync<ArgumentException>(() => ingestion.ImportAsync(
            request with { FileName = "document.pdf" }, unsupported, CancellationToken.None));

        using var invalidUtf8 = new MemoryStream([0xff, 0xfe, 0x41]);
        await Assert.ThrowsAsync<DecoderFallbackException>(() =>
            ingestion.ImportAsync(request, invalidUtf8, CancellationToken.None));

        using var oversized = new MemoryStream(
            Encoding.UTF8.GetBytes(new string('x', KnowledgeRevision.MaximumContentBytes + 1)));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            ingestion.ImportAsync(request, oversized, CancellationToken.None));

        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        using var canceled = new MemoryStream(Encoding.UTF8.GetBytes("synthetic"));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            ingestion.ImportAsync(request, canceled, cancellation.Token));

        Assert.Equal(0, store.AppendCount);
    }

    private sealed class TrackingKnowledgeStore(KnowledgeRevision? published) : IKnowledgeDocumentStore
    {
        private readonly Dictionary<Guid, KnowledgeRevisionReview> _revisions = published is null
            ? []
            : new Dictionary<Guid, KnowledgeRevisionReview>
            {
                [published.Id] = new(published, 1, DateTime.UtcNow, DateTime.UtcNow,
                    DateTime.UtcNow, true)
            };

        public List<string> Calls { get; } = [];
        public Guid? PublishedRevisionId { get; private set; } = published?.Id;
        public int AppendCount { get; private set; }

        public Task<KnowledgeDocumentPage> ListSummariesAsync(
            KnowledgeDocumentCursor? cursor,
            int limit,
            CancellationToken cancellationToken) =>
            Task.FromResult(new KnowledgeDocumentPage([], null, null));

        public Task<KnowledgeRevisionReview?> GetRevisionForReviewAsync(Guid documentId, Guid revisionId,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Calls.Add("review");
            return Task.FromResult(
                _revisions.TryGetValue(revisionId, out var review) && review.Revision.DocumentId == documentId
                    ? review
                    : null);
        }

        public Task<int> AppendDraftAsync(KnowledgeRevision revision, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Calls.Add("append");
            AppendCount++;
            _revisions[revision.Id] = new(revision, 2, DateTime.UtcNow, null, null, false);
            return Task.FromResult(2);
        }

        public Task<bool> ApproveAsync(Guid revisionId, CancellationToken cancellationToken) =>
            Task.FromResult(false);

        public Task<KnowledgeRevision?> GetApprovedUnindexedRevisionAsync(Guid revisionId,
            CancellationToken cancellationToken) => Task.FromResult<KnowledgeRevision?>(null);

        public Task<bool> StoreIndexAsync(Guid revisionId, IReadOnlyList<KnowledgeChunk> chunks,
            CancellationToken cancellationToken) => Task.FromResult(false);

        public Task<bool> PublishAsync(Guid documentId, Guid revisionId, CancellationToken cancellationToken)
        {
            Calls.Add("publish");
            PublishedRevisionId = revisionId;
            return Task.FromResult(true);
        }

        public Task<KnowledgeRetractionOutcome> RetractAsync(Guid documentId, CancellationToken cancellationToken) =>
            Task.FromResult(KnowledgeRetractionOutcome.NotPublished);
    }
}
