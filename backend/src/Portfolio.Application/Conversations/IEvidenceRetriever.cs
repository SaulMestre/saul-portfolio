using Portfolio.Application.Knowledge;

namespace Portfolio.Application.Conversations;

/// <summary>Supplies bounded published evidence; lexical today, replaceable by semantic retrieval later.</summary>
public interface IEvidenceRetriever
{
    Task<IReadOnlyList<PublishedKnowledgeItem>> RetrieveAsync(
        string query, string locale, int limit, CancellationToken cancellationToken);
}

public sealed class LexicalEvidenceRetriever(PublishedKnowledgeQueries queries) : IEvidenceRetriever
{
    public Task<IReadOnlyList<PublishedKnowledgeItem>> RetrieveAsync(
        string query, string locale, int limit, CancellationToken cancellationToken) =>
        EvidenceRetrievalException.RunAsync(ConversationFailureStage.LexicalSearch,
            () => queries.SearchAsync(query, locale, cancellationToken, limit));
}
