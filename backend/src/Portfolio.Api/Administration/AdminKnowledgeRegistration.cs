using Microsoft.Extensions.DependencyInjection;
using Portfolio.Application.Administration;
using Portfolio.Infrastructure.Administration;
using Portfolio.Infrastructure.Knowledge;

namespace Portfolio.Api.Administration;

public static class AdminKnowledgeRegistration
{
    public static IServiceCollection AddAdminKnowledgeServices(
        this IServiceCollection services,
        AdminAvailability availability,
        bool auditRetentionEnabled = false)
    {
        if (!availability.IsAvailable)
        {
            return services;
        }

        services.AddKnowledgeAdministration();
        services.AddSingleton<IAdminIdempotencyStore, PostgresAdminIdempotencyStore>();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<AdminCommandCoordinator>();
        if (auditRetentionEnabled)
        {
            services.AddSingleton<IAdminAuditRetentionStore, PostgresAdminAuditRetentionStore>();
            services.AddSingleton<AdminAuditRetention>();
            services.AddHostedService<AdminAuditRetentionWorker>();
        }
        return services;
    }
}
