namespace Portfolio.Application.Administration;

public enum AdminIdempotencyState
{
    InProgress,
    Completed,
    Failed
}

public enum AdminIdempotencyClaimStatus
{
    Acquired,
    Existing,
    Conflict
}

public enum AdminCommandDisposition
{
    Executed,
    Replayed,
    InProgress,
    Conflict
}

public sealed record AdminCommandRequest(
    long OwnerGitHubId,
    Guid RequestKey,
    string Operation,
    string RequestFingerprint,
    Guid? TargetDocumentId = null,
    Guid? TargetRevisionId = null);

public sealed record AdminCommandOutcome(
    string Code,
    Guid? DocumentId = null,
    Guid? RevisionId = null,
    bool IsFailure = false);

public sealed record AdminCommandResult(
    AdminCommandDisposition Disposition,
    AdminCommandOutcome? Outcome);

public sealed record AdminIdempotencyRecord(
    Guid RecordId,
    long OwnerGitHubId,
    Guid RequestKey,
    string Operation,
    Guid? TargetDocumentId,
    Guid? TargetRevisionId,
    string RequestFingerprint,
    AdminIdempotencyState State,
    string? ResultCode,
    Guid? ResultDocumentId,
    Guid? ResultRevisionId,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset ExpiresAt);

public sealed record AdminIdempotencyClaim(
    AdminIdempotencyClaimStatus Status,
    AdminIdempotencyRecord Record);

public interface IAdminIdempotencyStore
{
    Task<AdminIdempotencyClaim> TryClaimAsync(
        AdminIdempotencyRecord proposed,
        CancellationToken cancellationToken);

    Task<AdminIdempotencyRecord> CompleteAsync(
        Guid recordId,
        AdminIdempotencyState state,
        AdminCommandOutcome outcome,
        DateTimeOffset updatedAt,
        CancellationToken cancellationToken);

    Task<int> PruneExpiredAsync(
        DateTimeOffset now,
        int batchSize,
        CancellationToken cancellationToken);
}
