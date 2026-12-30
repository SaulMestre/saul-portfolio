using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Portfolio.Application.Ai;
using Portfolio.Application.Conversations;
using Portfolio.Application.Knowledge;
using Portfolio.Application.Projects;
using Portfolio.Infrastructure.Ai.Gemini;
using Portfolio.Infrastructure.Conversations;
using Portfolio.Infrastructure.Knowledge;
using Portfolio.Infrastructure.Projects;

namespace Portfolio.Api.Conversations;

public static class ConversationRegistration
{
    private const string PublishedKnowledgeDataSource = "conversation-published-knowledge";

    /// <summary>
    /// Registers the assistant and configured provider adapters without performing external calls.
    /// </summary>
    public static IServiceCollection AddConversation(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddLogging();
        services.TryAddSingleton<ConversationFailureLogger>();
        services.TryAddSingleton<IConversationFailureDiagnostics>(provider =>
            provider.GetRequiredService<ConversationFailureLogger>());
        services.AddSingleton(_ => ConversationOptions.Bind(configuration));
        RegisterProviders(services, configuration);
        services.AddSingleton<AiProviderSelector>();
        RegisterPublishedReader(services, configuration);
        if (services.Any(descriptor => descriptor.ServiceType == typeof(IPublishedKnowledgeReader)))
        {
            services.TryAddSingleton<PublishedKnowledgeQueries>();
            services.TryAddSingleton<IEvidenceRetriever>(provider =>
            {
                var lexical = new LexicalEvidenceRetriever(provider.GetRequiredService<PublishedKnowledgeQueries>());
                if (!configuration.GetValue<bool>("Knowledge:SemanticEnabled") ||
                    provider.GetService<ISemanticPublishedKnowledgeReader>() is not { } semantic)
                {
                    return lexical;
                }

                var embedding = provider.GetRequiredService<AiProviderSelector>()
                    .SelectEmbedding(provider.GetRequiredService<ConversationOptions>().Embeddings);
                return embedding is null ? lexical : new HybridEvidenceRetriever(
                    provider.GetRequiredService<PublishedKnowledgeQueries>(), semantic, new EmbeddingGenerator(embedding),
                    provider.GetRequiredService<IConversationFailureDiagnostics>());
            });
        }

        services.AddSingleton(provider => ConversationAvailability.Evaluate(
            provider.GetRequiredService<ConversationOptions>(),
            provider.GetRequiredService<AiProviderSelector>(),
            provider.GetService<IEvidenceRetriever>()));
        services.AddSingleton<IConversationSessionStore>(provider => new InMemoryConversationSessionStore(
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<ConversationOptions>().Runtime));
        services.AddSingleton(provider => new ConversationAdmission(
            provider.GetRequiredService<ConversationOptions>().Runtime.MaximumConcurrentConversations));
        services.AddSingleton(provider => new ConversationService(
            provider.GetRequiredService<ConversationAvailability>().LanguageModel
                ?? throw new InvalidOperationException("The assistant is unavailable."),
            provider.GetRequiredService<IEvidenceRetriever>(),
            provider.GetRequiredService<IConversationSessionStore>(),
            provider.GetRequiredService<ConversationAdmission>(),
            provider.GetRequiredService<ConversationOptions>().Runtime,
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<IConversationFailureDiagnostics>(),
            provider.GetService<ProjectQueries>() is { } projects ? new ConversationPresentationResolver(projects) : null,
            new ConversationMetrics()));
        services.AddSingleton(provider => new ConversationEventStream(
            provider.GetRequiredService<ConversationService>(),
            provider.GetRequiredService<IConversationFailureDiagnostics>()));
        if (configuration.GetValue<bool>("Knowledge:SemanticEnabled") &&
            services.Any(descriptor => descriptor.ServiceType == typeof(IKnowledgeDocumentStore)))
        {
            services.AddSingleton<IKnowledgeEmbeddingStore, PostgresKnowledgeEmbeddingStore>();
            services.AddSingleton<IKnowledgeEmbeddingIndexer>(provider =>
            {
                var embedding = provider.GetRequiredService<AiProviderSelector>()
                    .SelectEmbedding(provider.GetRequiredService<ConversationOptions>().Embeddings)
                    ?? throw new InvalidOperationException("The embedding provider is not configured.");
                return new KnowledgeEmbeddingIndexer(new EmbeddingGenerator(embedding),
                    provider.GetRequiredService<IKnowledgeEmbeddingStore>());
            });
        }

        services.AddSingleton<ConversationRateLimiter>();
        return services;
    }

    private static void RegisterProviders(IServiceCollection services, IConfiguration configuration)
    {
        var credential = configuration["Ai:Gemini:ApiKey"];
        if (string.IsNullOrWhiteSpace(credential))
        {
            return;
        }

        services.AddSingleton(_ => new GeminiTransport(
            new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }), credential));
        services.AddSingleton<ILanguageModelProviderFactory, GeminiLanguageModelFactory>();
        services.AddSingleton<IEmbeddingProviderFactory, GeminiEmbeddingFactory>();
    }

    private static void RegisterPublishedReader(IServiceCollection services, IConfiguration configuration)
    {
        if (services.Any(descriptor => descriptor.ServiceType == typeof(IPublishedKnowledgeReader)))
        {
            return;
        }

        var connection = configuration["Knowledge:PublishedReadConnection"];
        if (string.IsNullOrWhiteSpace(connection))
        {
            return;
        }

        try
        {
            var settings = new NpgsqlConnectionStringBuilder(connection);
            if (string.IsNullOrWhiteSpace(settings.Host) || string.IsNullOrWhiteSpace(settings.Database) ||
                string.IsNullOrWhiteSpace(settings.Username))
            {
                return;
            }
        }
        catch (ArgumentException)
        {
            return;
        }

        // Never replace or reuse the administrator's write-capable data source.
        services.AddKeyedSingleton<NpgsqlDataSource>(PublishedKnowledgeDataSource,
            (_, _) => NpgsqlDataSource.Create(connection));
        services.AddSingleton<IPublishedKnowledgeReader>(provider => new PostgresPublishedKnowledgeReader(
            provider.GetRequiredKeyedService<NpgsqlDataSource>(PublishedKnowledgeDataSource)));
        services.AddSingleton<ISemanticPublishedKnowledgeReader>(provider => new PostgresSemanticKnowledgeReader(
            provider.GetRequiredKeyedService<NpgsqlDataSource>(PublishedKnowledgeDataSource)));
        services.AddSingleton<IPublishedProjectReader>(provider => new PostgresPublishedProjectReader(
            provider.GetRequiredKeyedService<NpgsqlDataSource>(PublishedKnowledgeDataSource)));
    }
}
