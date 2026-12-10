using Microsoft.EntityFrameworkCore;
using Npgsql;
using Pgvector.EntityFrameworkCore;
using Portfolio.Application.Administration;
using Portfolio.Infrastructure.Administration.Persistence;
using Portfolio.Infrastructure.Knowledge.Persistence;

namespace Portfolio.Infrastructure.Administration;

public sealed class PostgresAdminIdempotencyStore(NpgsqlDataSource dataSource) : IAdminIdempotencyStore
{
    private PortfolioDbContext CreateContext() => new(
        new DbContextOptionsBuilder<PortfolioDbContext>()
            .UseNpgsql(dataSource, options => options.UseVector())
            .Options);

    public async Task<AdminIdempotencyClaim> TryClaimAsync(
        AdminIdempotencyRecord proposed,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(proposed);
        await using var context = CreateContext();
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        await context.Database.ExecuteSqlAsync($"""
            DELETE FROM administration.idempotency_records
            WHERE owner_github_id = {proposed.OwnerGitHubId}
              AND request_key = {proposed.RequestKey}
              AND expires_at <= {proposed.CreatedAt}
              AND state <> 'in_progress'
            """, cancellationToken);

        var inserted = await context.Database.ExecuteSqlAsync($"""
            INSERT INTO administration.idempotency_records
                (record_id, owner_github_id, request_key, operation, target_document_id, target_revision_id,
                 request_fingerprint, state, created_at, updated_at, expires_at)
            VALUES
                ({proposed.RecordId}, {proposed.OwnerGitHubId}, {proposed.RequestKey}, {proposed.Operation},
                 {proposed.TargetDocumentId}, {proposed.TargetRevisionId}, {proposed.RequestFingerprint},
                 {ToDatabaseState(proposed.State)}, {proposed.CreatedAt}, {proposed.UpdatedAt}, {proposed.ExpiresAt})
            ON CONFLICT (owner_github_id, request_key) DO NOTHING
            """, cancellationToken);

        if (inserted == 1)
        {
            await transaction.CommitAsync(cancellationToken);
            return new AdminIdempotencyClaim(AdminIdempotencyClaimStatus.Acquired, proposed);
        }

        var existingRow = await context.IdempotencyRecords.AsNoTracking()
            .SingleOrDefaultAsync(
                record => record.OwnerGitHubId == proposed.OwnerGitHubId &&
                    record.RequestKey == proposed.RequestKey,
                cancellationToken);
        if (existingRow is null)
        {
            throw new InvalidOperationException("The idempotency claim could not be read after a conflict.");
        }

        await transaction.CommitAsync(cancellationToken);
        var existing = ToRecord(existingRow);
        var matches = existing.Operation == proposed.Operation &&
            existing.RequestFingerprint == proposed.RequestFingerprint &&
            existing.TargetDocumentId == proposed.TargetDocumentId &&
            existing.TargetRevisionId == proposed.TargetRevisionId;
        return new AdminIdempotencyClaim(
            matches ? AdminIdempotencyClaimStatus.Existing : AdminIdempotencyClaimStatus.Conflict,
            existing);
    }

    public async Task<AdminIdempotencyRecord> CompleteAsync(
        Guid recordId,
        AdminIdempotencyState state,
        AdminCommandOutcome outcome,
        DateTimeOffset updatedAt,
        CancellationToken cancellationToken)
    {
        if (state is not (AdminIdempotencyState.Completed or AdminIdempotencyState.Failed))
        {
            throw new ArgumentOutOfRangeException(nameof(state));
        }

        ArgumentNullException.ThrowIfNull(outcome);
        await using var context = CreateContext();
        var updated = await context.IdempotencyRecords
            .Where(record =>
                record.RecordId == recordId &&
                record.State == ToDatabaseState(AdminIdempotencyState.InProgress))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(record => record.State, ToDatabaseState(state))
                .SetProperty(record => record.ResultCode, outcome.Code)
                .SetProperty(record => record.ResultDocumentId, outcome.DocumentId)
                .SetProperty(record => record.ResultRevisionId, outcome.RevisionId)
                .SetProperty(record => record.UpdatedAt, updatedAt),
                cancellationToken);

        var row = await context.IdempotencyRecords.AsNoTracking()
            .SingleOrDefaultAsync(record => record.RecordId == recordId, cancellationToken);
        if (row is null)
        {
            throw new InvalidOperationException("The idempotency record no longer exists.");
        }

        var persisted = ToRecord(row);
        if (updated == 0 &&
            (persisted.State != state ||
             persisted.ResultCode != outcome.Code ||
             persisted.ResultDocumentId != outcome.DocumentId ||
             persisted.ResultRevisionId != outcome.RevisionId))
        {
            throw new InvalidOperationException("The idempotency record could not be completed.");
        }

        return persisted;
    }

    public async Task<int> PruneExpiredAsync(
        DateTimeOffset now,
        int batchSize,
        CancellationToken cancellationToken)
    {
        if (batchSize is < 1 or > 1000)
        {
            throw new ArgumentOutOfRangeException(nameof(batchSize));
        }

        await using var context = CreateContext();
        return await context.Database.ExecuteSqlAsync($"""
            WITH expired AS (
                SELECT record_id
                FROM administration.idempotency_records
                WHERE expires_at <= {now}
                  AND state <> 'in_progress'
                ORDER BY expires_at
                LIMIT {batchSize}
                FOR UPDATE SKIP LOCKED
            )
            DELETE FROM administration.idempotency_records AS records
            USING expired
            WHERE records.record_id = expired.record_id
            """, cancellationToken);
    }

    private static AdminIdempotencyRecord ToRecord(IdempotencyRecordRow row) =>
        new(
            row.RecordId,
            row.OwnerGitHubId,
            row.RequestKey,
            row.Operation,
            row.TargetDocumentId,
            row.TargetRevisionId,
            row.RequestFingerprint,
            FromDatabaseState(row.State),
            row.ResultCode,
            row.ResultDocumentId,
            row.ResultRevisionId,
            row.CreatedAt,
            row.UpdatedAt,
            row.ExpiresAt);

    private static string ToDatabaseState(AdminIdempotencyState state) => state switch
    {
        AdminIdempotencyState.InProgress => "in_progress",
        AdminIdempotencyState.Completed => "completed",
        AdminIdempotencyState.Failed => "failed",
        _ => throw new ArgumentOutOfRangeException(nameof(state))
    };

    private static AdminIdempotencyState FromDatabaseState(string state) => state switch
    {
        "in_progress" => AdminIdempotencyState.InProgress,
        "completed" => AdminIdempotencyState.Completed,
        "failed" => AdminIdempotencyState.Failed,
        _ => throw new InvalidOperationException("The idempotency record contains an unsupported state.")
    };
}
