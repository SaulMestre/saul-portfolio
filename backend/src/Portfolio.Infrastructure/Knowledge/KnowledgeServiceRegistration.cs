using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Portfolio.Application.Knowledge;

namespace Portfolio.Infrastructure.Knowledge;

public static class KnowledgeServiceRegistration
{
    public static IServiceCollection AddPublishedKnowledgeQueries(
        this IServiceCollection services,
        NpgsqlDataSource readOnlyDataSource)
    {
        services.AddSingleton(readOnlyDataSource);
        services.AddSingleton<IPublishedKnowledgeReader, PostgresPublishedKnowledgeReader>();
        services.AddSingleton<PublishedKnowledgeQueries>();
        return services;
    }

    public static IServiceCollection AddKnowledgeAdministration(this IServiceCollection services)
    {
        services.AddSingleton<IKnowledgeDocumentStore, PostgresKnowledgeDocumentStore>();
        services.AddSingleton<KnowledgeIngestion>();
        services.AddSingleton<KnowledgeDocumentWorkflow>();
        return services;
    }
}
