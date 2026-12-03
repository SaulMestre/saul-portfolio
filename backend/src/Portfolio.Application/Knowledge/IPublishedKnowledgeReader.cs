namespace Portfolio.Application.Knowledge;

public sealed record PublishedPassage(Guid Id, Guid DocumentId, Guid RevisionId,
    string Title, string Locale, int Ordinal, string Text, DateTime ApprovedAt);

public interface IPublishedKnowledgeReader
{
    Task<PublishedPassage?> FetchAsync(Guid chunkId, CancellationToken cancellationToken);
}
