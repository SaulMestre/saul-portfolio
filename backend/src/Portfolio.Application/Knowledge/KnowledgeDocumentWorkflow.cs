using Portfolio.Domain.Knowledge;

namespace Portfolio.Application.Knowledge;

public sealed record KnowledgeRevisionReview(KnowledgeRevision Revision, int RevisionNumber,
    DateTime CreatedAt, DateTime? ApprovedAt, DateTime? IndexedAt, bool IsPublished);

public enum KnowledgePublicationOutcome
{
    NotFound,
    ApprovalRejected,
    IndexingRejected,
    PublicationRejected,
    ProjectIdConflict,
    Published
}

public enum KnowledgeRetractionOutcome
{
    NotFound,
    NotPublished,
    Retracted
}

// Internal operator use cases. A future transport must authenticate and authorize
// the owner before invoking any command or returning review content.
public sealed class KnowledgeDocumentWorkflow(IKnowledgeDocumentStore store, IKnowledgeEmbeddingIndexer? embeddings = null)
{
    public Task<KnowledgeDocumentPage> ListSummariesAsync(
        KnowledgeDocumentCursor? cursor,
        int limit,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return store.ListSummariesAsync(cursor, limit, cancellationToken);
    }

    public Task<KnowledgeRevisionReview?> ReviewAsync(Guid documentId, Guid revisionId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return store.GetRevisionForReviewAsync(documentId, revisionId, cancellationToken);
    }

    // The explicit publish action is the owner's approval of this immutable revision.
    // No public pointer changes until indexing has committed successfully.
    public async Task<KnowledgePublicationOutcome> PublishReviewedAsync(Guid documentId, Guid revisionId,
        CancellationToken cancellationToken)
    {
        var review = await ReviewAsync(documentId, revisionId, cancellationToken);
        if (review is null)
        {
            return KnowledgePublicationOutcome.NotFound;
        }

        if (review.ApprovedAt is null && !await store.ApproveAsync(revisionId, cancellationToken))
        {
            return KnowledgePublicationOutcome.ApprovalRejected;
        }

        if (review.IndexedAt is null && !await new KnowledgeIngestion(store).IndexAsync(revisionId, cancellationToken))
        {
            return KnowledgePublicationOutcome.IndexingRejected;
        }

        if (embeddings is not null && !await embeddings.IndexAsync(review.Revision, cancellationToken))
        {
            return KnowledgePublicationOutcome.IndexingRejected;
        }

        try
        {
            return await store.PublishAsync(documentId, revisionId, cancellationToken)
                ? KnowledgePublicationOutcome.Published
                : KnowledgePublicationOutcome.PublicationRejected;
        }
        catch (ProjectIdConflictException)
        {
            return KnowledgePublicationOutcome.ProjectIdConflict;
        }
    }

    // Reindex into a new immutable revision rather than modifying live chunks.
    // The staged revision still requires an explicit publish action.
    public async Task<int?> StageReindexAsync(Guid documentId, Guid sourceRevisionId, Guid replacementRevisionId,
        CancellationToken cancellationToken)
    {
        var review = await ReviewAsync(documentId, sourceRevisionId, cancellationToken);
        if (review?.ApprovedAt is null)
        {
            return null;
        }

        var source = review.Revision;
        var replacement = new KnowledgeRevision(documentId, replacementRevisionId, source.Title,
            source.Locale, source.SourceReference, source.Content, source.Project, source.ContentStartOffset);
        return await store.AppendDraftAsync(replacement, cancellationToken);
    }

    public Task<KnowledgeRetractionOutcome> RetractAsync(
        Guid documentId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return store.RetractAsync(documentId, cancellationToken);
    }
}
