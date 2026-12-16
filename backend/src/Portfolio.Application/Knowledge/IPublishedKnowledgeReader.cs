namespace Portfolio.Application.Knowledge;

public sealed record PublishedPassage(Guid Id, Guid DocumentId, Guid RevisionId,
    string Title, string Locale, int Ordinal, string Text, DateTime ApprovedAt);

public interface IPublishedKnowledgeReader
{
    Task<IReadOnlyList<PublishedPassage>> SearchAsync(
        string normalizedQuery,
        string locale,
        int limit,
        CancellationToken cancellationToken);

    Task<PublishedPassage?> FetchAsync(Guid chunkId, CancellationToken cancellationToken);
}
