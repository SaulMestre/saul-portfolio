using Microsoft.Extensions.DependencyInjection;
using Portfolio.Application.Knowledge;

namespace Portfolio.Infrastructure.Knowledge;

public static class KnowledgeServiceRegistration
{
    public static IServiceCollection AddKnowledgeAdministration(this IServiceCollection services)
    {
        services.AddSingleton<IKnowledgeDocumentStore, PostgresKnowledgeDocumentStore>();
        services.AddSingleton<KnowledgeIngestion>();
        services.AddSingleton<KnowledgeDocumentWorkflow>();
        return services;
    }
}
