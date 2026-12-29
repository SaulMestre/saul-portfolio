using Portfolio.Application.Ai;
using Portfolio.Application.Knowledge;

namespace Portfolio.Application.Conversations;

public enum ConversationFailureStage
{
    Retrieval,
    LexicalSearch,
    SemanticSearch,
    Embedding,
    LanguageModel,
    ResponseValidation,
    Request
}

/// <summary>Internal diagnostics only; implementations must not log raw exceptions or conversation data.</summary>
public interface IConversationFailureDiagnostics
{
    void RetrievalFailed(ConversationFailureStage stage, Exception exception);

    void Failure(ConversationFailureStage stage, AiProviderFailure failure);
}

/// <summary>Work that has actually started. Stages are reported at most once and in this order.</summary>
public enum ConversationStage
{
    Retrieving,
    Generating,
    Validating
}

/// <summary>Aggregate operational measurements without identifiers or content.</summary>
public interface IConversationMetrics
{
    void StageCompleted(ConversationStage stage, TimeSpan elapsed);

    void TokensUsed(AiUsage usage);
}

// Keep the original exception available for safe classification, not for rendering or logging.
internal sealed class EvidenceRetrievalException(ConversationFailureStage stage, Exception exception)
    : Exception("Published evidence retrieval failed.", exception)
{
    public ConversationFailureStage Stage { get; } = stage;

    public static async Task<IReadOnlyList<PublishedKnowledgeItem>> RunAsync(
        ConversationFailureStage stage, Func<Task<IReadOnlyList<PublishedKnowledgeItem>>> search)
    {
        try
        {
            return await search();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new EvidenceRetrievalException(stage, exception);
        }
    }
}
