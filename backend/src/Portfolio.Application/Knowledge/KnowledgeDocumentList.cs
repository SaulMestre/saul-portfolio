namespace Portfolio.Application.Knowledge;

public enum KnowledgeLatestRevisionState
{
    Draft,
    Approved,
    Indexed,
    Published
}

public enum KnowledgePublicationStatus
{
    NotPublished,
    Published,
    Retracted
}

public enum KnowledgeDocumentCursorDirection
{
    After,
    Before
}

public sealed record KnowledgeDocumentCursor(
    DateTime CreatedAt,
    Guid DocumentId,
    KnowledgeDocumentCursorDirection Direction);

public sealed record KnowledgeDocumentSummary(
    Guid DocumentId,
    string Title,
    string Locale,
    Guid? ActiveRevisionId,
    int? ActiveRevisionNumber,
    Guid LatestRevisionId,
    int LatestRevisionNumber,
    KnowledgeLatestRevisionState LatestRevisionState,
    KnowledgePublicationStatus PublicationStatus,
    DateTime CreatedAt,
    DateTime? ApprovedAt,
    DateTime? IndexedAt);

public sealed record KnowledgeDocumentPage(
    IReadOnlyList<KnowledgeDocumentSummary> Items,
    KnowledgeDocumentCursor? NextCursor,
    KnowledgeDocumentCursor? PreviousCursor);
