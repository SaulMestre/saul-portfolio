using Microsoft.EntityFrameworkCore;
using Npgsql;
using Pgvector.EntityFrameworkCore;
using Portfolio.Application.Administration;
using Portfolio.Infrastructure.Administration.Persistence;
using Portfolio.Infrastructure.Knowledge.Persistence;

namespace Portfolio.Infrastructure.Administration;

public sealed class PostgresAdminAuditStore(NpgsqlDataSource dataSource) : IAdminAuditStore
{
    private PortfolioDbContext CreateContext() => new(
        new DbContextOptionsBuilder<PortfolioDbContext>()
            .UseNpgsql(dataSource, options => options.UseVector())
            .Options);

    public async Task AppendAsync(AdminAuditEvent auditEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(auditEvent);
        await using var context = CreateContext();
        context.AuditEvents.Add(new AuditEventRow
        {
            EventId = auditEvent.EventId,
            OccurredAt = auditEvent.OccurredAt,
            ActorGitHubId = auditEvent.ActorGitHubId,
            Operation = auditEvent.Operation,
            Outcome = auditEvent.Outcome,
            RequestId = auditEvent.RequestId,
            DocumentId = auditEvent.DocumentId,
            RevisionId = auditEvent.RevisionId
        });
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<AdminAuditEvent?> FindByRequestAsync(
        long actorGitHubId,
        Guid requestId,
        CancellationToken cancellationToken)
    {
        await using var context = CreateContext();
        return await context.Database.SqlQuery<AdminAuditEvent>($"""
            SELECT event_id AS "EventId", occurred_at AS "OccurredAt",
                   actor_github_id AS "ActorGitHubId", operation AS "Operation",
                   outcome AS "Outcome", request_id AS "RequestId",
                   document_id AS "DocumentId", revision_id AS "RevisionId"
            FROM administration.audit_events
            WHERE actor_github_id = {actorGitHubId} AND request_id = {requestId}
            ORDER BY occurred_at DESC
            LIMIT 1
            """).SingleOrDefaultAsync(cancellationToken);
    }
}
