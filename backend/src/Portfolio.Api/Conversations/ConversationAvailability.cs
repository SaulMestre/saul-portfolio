using Portfolio.Application.Ai;
using Portfolio.Application.Conversations;

namespace Portfolio.Api.Conversations;

/// <summary>Effective assistant availability resolved from configuration and registered dependencies.</summary>
public sealed record ConversationAvailability(
    bool IsAvailable,
    string ReasonCode,
    ILanguageModelProvider? LanguageModel,
    IEmbeddingProvider? Embedding)
{
    public const string DisabledReasonCode = "disabled";
    public const string ProxyTokenReasonCode = "proxy_token_invalid";
    public const string InvalidRuntimeReasonCode = "runtime_options_invalid";
    public const string LanguageModelReasonCode = "language_model_unavailable";
    public const string RetrievalReasonCode = "retrieval_unavailable";
    public const string AvailableReasonCode = "available";

    public static ConversationAvailability Evaluate(
        ConversationOptions options,
        AiProviderSelector selector,
        IEvidenceRetriever? retriever)
    {
        if (!options.Enabled)
        {
            return Unavailable(DisabledReasonCode);
        }

        if (!options.HasValidProxyToken)
        {
            return Unavailable(ProxyTokenReasonCode);
        }

        if (!options.Runtime.IsValid || !options.HasValidRateLimits)
        {
            return Unavailable(InvalidRuntimeReasonCode);
        }

        var languageModel = selector.SelectLanguageModel(options.LanguageModel);
        if (languageModel is null)
        {
            return Unavailable(LanguageModelReasonCode);
        }

        if (retriever is null)
        {
            return Unavailable(RetrievalReasonCode);
        }

        var embedding = options.Embeddings.IsComplete ? selector.SelectEmbedding(options.Embeddings) : null;
        return new ConversationAvailability(true, AvailableReasonCode, languageModel, embedding);
    }

    private static ConversationAvailability Unavailable(string reason) => new(false, reason, null, null);
}
