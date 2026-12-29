using Portfolio.Application.Ai;
using Portfolio.Application.Knowledge;

namespace Portfolio.Application.Conversations;

public sealed class HybridEvidenceRetriever(PublishedKnowledgeQueries lexical, ISemanticPublishedKnowledgeReader semantic,
    EmbeddingGenerator generator, IConversationFailureDiagnostics? diagnostics = null) : IEvidenceRetriever
{
    public async Task<IReadOnlyList<PublishedKnowledgeItem>> RetrieveAsync(ContextualQuery query, int limit,
        CancellationToken cancellationToken)
    {
        var exact = await EvidenceRetrievalException.RunAsync(ConversationFailureStage.LexicalSearch,
            () => lexical.SearchAsync(query.SearchText, query.Locale, cancellationToken, limit));
        var embedding = await EmbedAsync(query, cancellationToken);
        if (!embedding.Succeeded)
        {
            diagnostics?.Failure(ConversationFailureStage.Embedding, embedding.Failure!);
            return exact;
        }

        var similar = await EvidenceRetrievalException.RunAsync(ConversationFailureStage.SemanticSearch,
            async () =>
            {
                var items = await semantic.SearchAsync(embedding.Vectors[0], query.Locale, limit, cancellationToken);
                foreach (var item in items)
                {
                    PublishedKnowledgeQueries.EnsureValid(item, query.Locale);
                }

                return items;
            });
        return Fuse(exact, similar, limit);
    }

    // Only the embedding wait is bounded here; the caller's own cancellation still propagates.
    private async Task<EmbeddingResult> EmbedAsync(ContextualQuery query, CancellationToken cancellationToken)
    {
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (query.EmbeddingBudget is { } limit)
        {
            budget.CancelAfter(limit);
        }

        try
        {
            return await generator.EmbedAsync([query.SearchText], EmbeddingPurpose.Query, budget.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return EmbeddingResult.Failed(AiProviderFailureKind.Timeout);
        }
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
