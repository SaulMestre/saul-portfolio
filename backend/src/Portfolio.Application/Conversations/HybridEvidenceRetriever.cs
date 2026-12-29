using Portfolio.Application.Ai;
using Portfolio.Application.Knowledge;

namespace Portfolio.Application.Conversations;

public sealed class HybridEvidenceRetriever(PublishedKnowledgeQueries lexical, ISemanticPublishedKnowledgeReader semantic,
    EmbeddingGenerator generator, IConversationFailureDiagnostics? diagnostics = null) : IEvidenceRetriever
{
    public async Task<IReadOnlyList<PublishedKnowledgeItem>> RetrieveAsync(string query, string locale, int limit,
        CancellationToken cancellationToken)
    {
        var exact = await EvidenceRetrievalException.RunAsync(ConversationFailureStage.LexicalSearch,
            () => lexical.SearchAsync(query, locale, cancellationToken, limit));
        var embedding = await generator.EmbedAsync([query], EmbeddingPurpose.Query, cancellationToken);
        if (!embedding.Succeeded)
        {
            diagnostics?.Failure(ConversationFailureStage.Embedding, embedding.Failure!.Kind);
            return exact;
        }

        var similar = await EvidenceRetrievalException.RunAsync(ConversationFailureStage.SemanticSearch,
            () => semantic.SearchAsync(embedding.Vectors[0], locale, limit, cancellationToken));
        return Fuse(exact, similar, limit);
    }

    public static IReadOnlyList<PublishedKnowledgeItem> Fuse(IReadOnlyList<PublishedKnowledgeItem> lexical,
        IReadOnlyList<PublishedKnowledgeItem> semantic, int limit)
    {
        var ranked = lexical.Select((item, index) => (Item: item, Score: 1.0 / (60 + index + 1)))
            .Concat(semantic.Select((item, index) => (Item: item, Score: 1.0 / (60 + index + 1))))
            .GroupBy(entry => entry.Item.Id)
            .OrderByDescending(group => group.Sum(entry => entry.Score))
            .ThenBy(group => group.Key)
            .Select(group => group.First().Item);
        var items = new List<PublishedKnowledgeItem>();
        var remaining = PublishedKnowledgeLimits.MaximumContextCharacters;
        foreach (var item in ranked)
        {
            if (item.Text.Length > remaining)
            {
                continue;
            }

            items.Add(item);
            remaining -= item.Text.Length;
            if (items.Count >= limit)
            {
                break;
            }
        }

        return items;
    }
}
