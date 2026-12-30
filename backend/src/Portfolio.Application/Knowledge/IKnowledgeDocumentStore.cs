using Portfolio.Domain.Knowledge;

namespace Portfolio.Application.Knowledge;

public sealed class ProjectIdConflictException(Exception innerException)
    : InvalidOperationException("The project identifier is already published.", innerException);

// Operator capability only; never register it in a public transport.
public interface IKnowledgeDocumentStore
{
    Task<KnowledgeDocumentPage> ListSummariesAsync(
        KnowledgeDocumentCursor? cursor,
        int limit,
        CancellationToken cancellationToken);
    Task<KnowledgeRevisionReview?> GetRevisionForReviewAsync(Guid documentId, Guid revisionId, CancellationToken cancellationToken);
    Task<int> AppendDraftAsync(KnowledgeRevision revision, CancellationToken cancellationToken);
    Task<bool> ApproveAsync(Guid revisionId, CancellationToken cancellationToken);
    Task<KnowledgeRevision?> GetApprovedUnindexedRevisionAsync(Guid revisionId, CancellationToken cancellationToken);
    Task<bool> StoreIndexAsync(Guid revisionId, IReadOnlyList<KnowledgeChunk> chunks, CancellationToken cancellationToken);
    Task<bool> PublishAsync(Guid documentId, Guid revisionId, CancellationToken cancellationToken);
    Task<KnowledgeRetractionOutcome> RetractAsync(Guid documentId, CancellationToken cancellationToken);
}
