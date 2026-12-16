using Portfolio.Application.Ai;

namespace Portfolio.Infrastructure.Ai.Gemini;

public sealed class GeminiLanguageModelFactory(GeminiTransport transport) : ILanguageModelProviderFactory
{
    public string ProviderId => "gemini";

    public ILanguageModelProvider Create(LanguageModelOptions options) => new GeminiLanguageModelProvider(transport, options);
}

public sealed class GeminiEmbeddingFactory(GeminiTransport transport) : IEmbeddingProviderFactory
{
    public string ProviderId => "gemini";

    public IEmbeddingProvider Create(EmbeddingOptions options) => new GeminiEmbeddingProvider(transport, options);
}
