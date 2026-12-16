using Microsoft.Extensions.DependencyInjection.Extensions;
using Portfolio.Application.Ai;
using Portfolio.Application.Conversations;
using Portfolio.Application.Knowledge;
using Portfolio.Infrastructure.Conversations;

namespace Portfolio.Api.Conversations;

public static class ConversationRegistration
{
    /// <summary>
    /// Registers the assistant. No provider factory is registered here, so production stays unavailable
    /// until a real adapter is added to the composition root.
    /// </summary>
    public static IServiceCollection AddConversation(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton(_ => ConversationOptions.Bind(configuration));
        services.AddSingleton<AiProviderSelector>();
        if (services.Any(descriptor => descriptor.ServiceType == typeof(IPublishedKnowledgeReader)))
        {
            services.TryAddSingleton<PublishedKnowledgeQueries>();
            services.TryAddSingleton<IEvidenceRetriever, LexicalEvidenceRetriever>();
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
            provider.GetRequiredService<TimeProvider>()));
        services.AddSingleton<ConversationRateLimiter>();
        return services;
    }
}
