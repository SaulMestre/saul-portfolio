using System.Data;
using Npgsql;
using Portfolio.Application.Administration;

namespace Portfolio.Infrastructure.Administration;

public sealed class PostgresAdminMfaStore(NpgsqlDataSource dataSource) : IAdminMfaStore
{
    private static readonly TimeSpan AttemptWindow = TimeSpan.FromMinutes(15);
    private const int MaximumFailures = 5;

    public async Task CreateChallengeAsync(
        AdminMfaChallenge challenge,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(challenge);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);

        if (!await SynchronizeCredentialVersionAsync(
                connection, transaction, challenge.OwnerGitHubId, challenge.CredentialVersion,
                challenge.IssuedAt, cancellationToken))
        {
            throw new InvalidOperationException("The configured MFA credential version is stale.");
        }

        await using (var insertChallenge = connection.CreateCommand())
        {
            insertChallenge.Transaction = transaction;
            insertChallenge.CommandText = """
                INSERT INTO administration.mfa_challenges
                    (challenge_key_hash, owner_github_id, credential_version, issued_at, expires_at)
                VALUES (@hash, @owner, @version, @issued, @expires)
                """;
            insertChallenge.Parameters.AddWithValue("hash", challenge.ChallengeKeyHash);
            insertChallenge.Parameters.AddWithValue("owner", challenge.OwnerGitHubId);
            insertChallenge.Parameters.AddWithValue("version", challenge.CredentialVersion);
            insertChallenge.Parameters.AddWithValue("issued", challenge.IssuedAt);
            insertChallenge.Parameters.AddWithValue("expires", challenge.ExpiresAt);
            await insertChallenge.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<AdminMfaAttemptResult> CompleteAttemptAsync(
        AdminMfaAttempt attempt,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);

        var owner = await LockOwnerAsync(
            connection,
            transaction,
            attempt.OwnerGitHubId,
            cancellationToken);
        if (owner is null || owner.CredentialVersion != attempt.CredentialVersion)
        {
            return await FinishAsync(
                transaction,
                new AdminMfaAttemptResult(AdminMfaAttemptStatus.CredentialVersionMismatch),
                cancellationToken);
        }

        var challenge = await LockChallengeAsync(
            connection,
            transaction,
            attempt.ChallengeKeyHash,
            cancellationToken);
        if (challenge is null ||
            challenge.OwnerGitHubId != attempt.OwnerGitHubId ||
            challenge.CredentialVersion != attempt.CredentialVersion ||
            challenge.ConsumedAt is not null)
        {
            return await FinishAsync(
                transaction,
                new AdminMfaAttemptResult(AdminMfaAttemptStatus.InvalidChallenge),
                cancellationToken);
        }

        if (challenge.ExpiresAt <= attempt.AttemptedAt)
        {
            return await FinishAsync(
                transaction,
                new AdminMfaAttemptResult(AdminMfaAttemptStatus.Expired),
                cancellationToken);
        }

        var recentFailures = owner.FailureTimestamps
            .Where(timestamp => timestamp > attempt.AttemptedAt.Subtract(AttemptWindow))
            .Order()
            .ToArray();
        if (recentFailures.Length >= MaximumFailures)
        {
            return await FinishAsync(
                transaction,
                new AdminMfaAttemptResult(AdminMfaAttemptStatus.Locked, recentFailures[0].Add(AttemptWindow)),
                cancellationToken);
        }

        var failedStatus = attempt.MatchedTimeStep is null
            ? AdminMfaAttemptStatus.InvalidCode
            : owner.LastAcceptedTimeStep is not null && attempt.MatchedTimeStep <= owner.LastAcceptedTimeStep
                ? AdminMfaAttemptStatus.Replayed
                : (AdminMfaAttemptStatus?)null;
        if (failedStatus is not null)
        {
            var failure = await RecordFailureAsync(
                connection, transaction, owner.OwnerGitHubId, recentFailures, attempt.AttemptedAt,
                failedStatus.Value, cancellationToken);
            return await FinishAsync(transaction, failure, cancellationToken);
        }

        await AcceptAsync(connection, transaction, attempt, cancellationToken);
        return await FinishAsync(
            transaction,
            new AdminMfaAttemptResult(AdminMfaAttemptStatus.Succeeded),
            cancellationToken);
    }

    public async Task<bool> SynchronizeCredentialVersionAsync(
        long ownerGitHubId,
        int credentialVersion,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(
            IsolationLevel.ReadCommitted, cancellationToken);
        var isCurrent = await SynchronizeCredentialVersionAsync(
            connection, transaction, ownerGitHubId, credentialVersion, now, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return isCurrent;
    }

    private static async Task<bool> SynchronizeCredentialVersionAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        long ownerGitHubId,
        int credentialVersion,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await using (var ensureOwner = connection.CreateCommand())
        {
            ensureOwner.Transaction = transaction;
            ensureOwner.CommandText = """
                INSERT INTO administration.mfa_owner_state
                    (owner_github_id, credential_version, failure_timestamps, updated_at)
                VALUES (@owner, @version, ARRAY[]::timestamptz[], @now)
                ON CONFLICT (owner_github_id) DO NOTHING
                """;
            ensureOwner.Parameters.AddWithValue("owner", ownerGitHubId);
            ensureOwner.Parameters.AddWithValue("version", credentialVersion);
            ensureOwner.Parameters.AddWithValue("now", now);
            await ensureOwner.ExecuteNonQueryAsync(cancellationToken);
        }

        var owner = await LockOwnerAsync(connection, transaction, ownerGitHubId, cancellationToken)
            ?? throw new InvalidOperationException("The MFA owner state could not be loaded.");
        if (owner.CredentialVersion > credentialVersion)
        {
            return false;
        }

        if (owner.CredentialVersion < credentialVersion)
        {
            await RotateCredentialAsync(
                connection, transaction, ownerGitHubId, credentialVersion, now, cancellationToken);
        }

        return true;
    }

    private static async Task<OwnerState?> LockOwnerAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        long ownerGitHubId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT credential_version, last_accepted_time_step, failure_timestamps
            FROM administration.mfa_owner_state
            WHERE owner_github_id = @owner
            FOR UPDATE
            """;
        command.Parameters.AddWithValue("owner", ownerGitHubId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new OwnerState(
            ownerGitHubId,
            reader.GetInt32(0),
            reader.IsDBNull(1) ? null : reader.GetInt64(1),
            reader.GetFieldValue<DateTimeOffset[]>(2));
    }

    private static async Task<ChallengeState?> LockChallengeAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        string challengeKeyHash,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT owner_github_id, credential_version, expires_at, consumed_at
            FROM administration.mfa_challenges
            WHERE challenge_key_hash = @hash
            FOR UPDATE
            """;
        command.Parameters.AddWithValue("hash", challengeKeyHash);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new ChallengeState(
            reader.GetInt64(0),
            reader.GetInt32(1),
            reader.GetFieldValue<DateTimeOffset>(2),
            reader.IsDBNull(3) ? null : reader.GetFieldValue<DateTimeOffset>(3));
    }

    private static async Task RotateCredentialAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        long ownerGitHubId,
        int credentialVersion,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE administration.mfa_owner_state
            SET credential_version = @version,
                last_accepted_time_step = NULL,
                failure_timestamps = ARRAY[]::timestamptz[],
                updated_at = @now
            WHERE owner_github_id = @owner;
            UPDATE administration.mfa_challenges
            SET consumed_at = COALESCE(consumed_at, GREATEST(issued_at, @now))
            WHERE owner_github_id = @owner;
            """;
        command.Parameters.AddWithValue("version", credentialVersion);
        command.Parameters.AddWithValue("now", now);
        command.Parameters.AddWithValue("owner", ownerGitHubId);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<AdminMfaAttemptResult> RecordFailureAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        long ownerGitHubId,
        DateTimeOffset[] recentFailures,
        DateTimeOffset now,
        AdminMfaAttemptStatus failedStatus,
        CancellationToken cancellationToken)
    {
        var failures = recentFailures.Append(now).Order().ToArray();
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE administration.mfa_owner_state
            SET failure_timestamps = @failures,
                updated_at = @now
            WHERE owner_github_id = @owner
            """;
        command.Parameters.AddWithValue("failures", failures);
        command.Parameters.AddWithValue("now", now);
        command.Parameters.AddWithValue("owner", ownerGitHubId);
        await command.ExecuteNonQueryAsync(cancellationToken);
        return failures.Length >= MaximumFailures
            ? new AdminMfaAttemptResult(AdminMfaAttemptStatus.Locked, failures[0].Add(AttemptWindow))
            : new AdminMfaAttemptResult(failedStatus);
    }

    private static async Task AcceptAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        AdminMfaAttempt attempt,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE administration.mfa_challenges
            SET consumed_at = @now
            WHERE challenge_key_hash = @hash;
            UPDATE administration.mfa_owner_state
            SET last_accepted_time_step = @time_step,
                updated_at = @now
            WHERE owner_github_id = @owner;
            """;
        command.Parameters.AddWithValue("now", attempt.AttemptedAt);
        command.Parameters.AddWithValue("hash", attempt.ChallengeKeyHash);
        command.Parameters.AddWithValue("time_step", attempt.MatchedTimeStep!.Value);
        command.Parameters.AddWithValue("owner", attempt.OwnerGitHubId);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<AdminMfaAttemptResult> FinishAsync(
        NpgsqlTransaction transaction,
        AdminMfaAttemptResult result,
        CancellationToken cancellationToken)
    {
        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    private sealed record OwnerState(
        long OwnerGitHubId,
        int CredentialVersion,
        long? LastAcceptedTimeStep,
        DateTimeOffset[] FailureTimestamps);

    private sealed record ChallengeState(
        long OwnerGitHubId,
        int CredentialVersion,
        DateTimeOffset ExpiresAt,
        DateTimeOffset? ConsumedAt);
}
