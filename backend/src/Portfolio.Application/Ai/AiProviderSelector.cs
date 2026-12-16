namespace Portfolio.Application.Ai;

/// <summary>Resolves configured providers from registered factories; unknown or invalid configuration yields no provider.</summary>
public sealed class AiProviderSelector(
    IEnumerable<ILanguageModelProviderFactory> languageModelFactories,
    IEnumerable<IEmbeddingProviderFactory> embeddingFactories)
{
    private readonly ILanguageModelProviderFactory[] _languageModelFactories = languageModelFactories.ToArray();
    private readonly IEmbeddingProviderFactory[] _embeddingFactories = embeddingFactories.ToArray();

    public ILanguageModelProvider? SelectLanguageModel(LanguageModelOptions options) =>
        options.IsComplete
            ? TryCreate(_languageModelFactories, factory => factory.ProviderId, options.Provider,
                factory => factory.Create(options))
            : null;

    public IEmbeddingProvider? SelectEmbedding(EmbeddingOptions options) =>
        options.IsComplete
            ? TryCreate(_embeddingFactories, factory => factory.ProviderId, options.Provider,
                factory => factory.Create(options))
            : null;

    private static TProvider? TryCreate<TFactory, TProvider>(
        TFactory[] factories,
        Func<TFactory, string> id,
        string configured,
        Func<TFactory, TProvider> create)
        where TProvider : class
    {
        var matches = factories.Where(factory => string.Equals(id(factory), configured, StringComparison.OrdinalIgnoreCase))
            .Take(2)
            .ToArray();
        if (matches.Length != 1)
        {
            return null;
        }

        try
        {
            return create(matches[0]);
        }
        catch (Exception)
        {
            return null;
        }
    }
}
