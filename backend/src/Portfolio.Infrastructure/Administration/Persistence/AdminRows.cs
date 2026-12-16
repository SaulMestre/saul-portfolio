namespace Portfolio.Infrastructure.Administration.Persistence;

public sealed class AdministratorSessionRow
{
    public string SessionKeyHash { get; set; } = "";
    public byte[] ProtectedTicket { get; set; } = [];
    public DateTimeOffset IssuedAt { get; set; }
    public DateTimeOffset LastActivityAt { get; set; }
    public DateTimeOffset IdleExpiresAt { get; set; }
    public DateTimeOffset AbsoluteExpiresAt { get; set; }
}

public sealed class MfaChallengeRow
{
    public string ChallengeKeyHash { get; set; } = "";
    public long OwnerGitHubId { get; set; }
    public int CredentialVersion { get; set; }
    public DateTimeOffset IssuedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? ConsumedAt { get; set; }
}

public sealed class MfaOwnerStateRow
{
    public long OwnerGitHubId { get; set; }
    public int CredentialVersion { get; set; }
    public long? LastAcceptedTimeStep { get; set; }
    public int FailedAttempts { get; set; }
    public DateTimeOffset? FailureWindowStartedAt { get; set; }
    public DateTimeOffset? LockedUntil { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class IdempotencyRecordRow
{
    public Guid RecordId { get; set; }
    public long OwnerGitHubId { get; set; }
    public Guid RequestKey { get; set; }
    public string Operation { get; set; } = "";
    public Guid? TargetDocumentId { get; set; }
    public Guid? TargetRevisionId { get; set; }
    public string RequestFingerprint { get; set; } = "";
    public string State { get; set; } = "";
    public string? ResultCode { get; set; }
    public Guid? ResultDocumentId { get; set; }
    public Guid? ResultRevisionId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
}

public sealed class AuditEventRow
{
    public Guid EventId { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    public long? ActorGitHubId { get; set; }
    public string Operation { get; set; } = "";
    public string Outcome { get; set; } = "";
    public Guid? RequestId { get; set; }
    public Guid? DocumentId { get; set; }
    public Guid? RevisionId { get; set; }
}
