namespace Portfolio.Application.Administration;

public sealed record AdminAuditEvent(
    Guid EventId,
    DateTimeOffset OccurredAt,
    long? ActorGitHubId,
    string Operation,
    string Outcome,
    Guid? RequestId,
    Guid? DocumentId,
    Guid? RevisionId);

public interface IAdminAuditStore
{
    Task AppendAsync(AdminAuditEvent auditEvent, CancellationToken cancellationToken);
    Task<AdminAuditEvent?> FindByRequestAsync(
        long actorGitHubId,
        Guid requestId,
        CancellationToken cancellationToken);
}
