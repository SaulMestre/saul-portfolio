using System.Data;
using Npgsql;
using NpgsqlTypes;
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

        await using (var ensureOwner = connection.CreateCommand())
        {
            ensureOwner.Transaction = transaction;
            ensureOwner.CommandText = """
                INSERT INTO administration.mfa_owner_state
                    (owner_github_id, credential_version, failed_attempts, updated_at)
                VALUES (@owner, @version, 0, @now)
                ON CONFLICT (owner_github_id) DO NOTHING
                """;
            ensureOwner.Parameters.AddWithValue("owner", challenge.OwnerGitHubId);
            ensureOwner.Parameters.AddWithValue("version", challenge.CredentialVersion);
            ensureOwner.Parameters.AddWithValue("now", challenge.IssuedAt);
            await ensureOwner.ExecuteNonQueryAsync(cancellationToken);
        }

        var currentVersion = await LockOwnerVersionAsync(
            connection,
            transaction,
            challenge.OwnerGitHubId,
            cancellationToken);
        if (currentVersion > challenge.CredentialVersion)
        {
            throw new InvalidOperationException("The configured MFA credential version is stale.");
        }

        if (currentVersion < challenge.CredentialVersion)
        {
            await RotateCredentialAsync(connection, transaction, challenge, cancellationToken);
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

        if (owner.LockedUntil is not null && owner.LockedUntil > attempt.AttemptedAt)
        {
            return await FinishAsync(
                transaction,
                new AdminMfaAttemptResult(AdminMfaAttemptStatus.Locked, owner.LockedUntil),
                cancellationToken);
        }

        if (attempt.MatchedTimeStep is null)
        {
            var failure = await RecordFailureAsync(
                connection,
                transaction,
                owner,
                attempt.AttemptedAt,
                cancellationToken);
            return await FinishAsync(transaction, failure, cancellationToken);
        }

        if (owner.LastAcceptedTimeStep is not null &&
            attempt.MatchedTimeStep <= owner.LastAcceptedTimeStep)
        {
            return await FinishAsync(
                transaction,
                new AdminMfaAttemptResult(AdminMfaAttemptStatus.Replayed),
                cancellationToken);
        }

        await AcceptAsync(connection, transaction, attempt, cancellationToken);
        return await FinishAsync(
            transaction,
            new AdminMfaAttemptResult(AdminMfaAttemptStatus.Succeeded),
            cancellationToken);
    }

    private static async Task<int> LockOwnerVersionAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        long ownerGitHubId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT credential_version
            FROM administration.mfa_owner_state
            WHERE owner_github_id = @owner
            FOR UPDATE
            """;
        command.Parameters.AddWithValue("owner", ownerGitHubId);
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken),
            System.Globalization.CultureInfo.InvariantCulture);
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
            SELECT credential_version, last_accepted_time_step, failed_attempts,
                   failure_window_started_at, locked_until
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
            reader.GetInt32(2),
            reader.IsDBNull(3) ? null : reader.GetFieldValue<DateTimeOffset>(3),
            reader.IsDBNull(4) ? null : reader.GetFieldValue<DateTimeOffset>(4));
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
        AdminMfaChallenge challenge,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE administration.mfa_owner_state
            SET credential_version = @version,
                last_accepted_time_step = NULL,
                failed_attempts = 0,
                failure_window_started_at = NULL,
                locked_until = NULL,
                updated_at = @now
            WHERE owner_github_id = @owner;
            UPDATE administration.mfa_challenges
            SET consumed_at = COALESCE(consumed_at, @now)
            WHERE owner_github_id = @owner;
            """;
        command.Parameters.AddWithValue("version", challenge.CredentialVersion);
        command.Parameters.AddWithValue("now", challenge.IssuedAt);
        command.Parameters.AddWithValue("owner", challenge.OwnerGitHubId);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<AdminMfaAttemptResult> RecordFailureAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        OwnerState owner,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var startsNewWindow = owner.FailureWindowStartedAt is null ||
            owner.FailureWindowStartedAt <= now.Subtract(AttemptWindow);
        var windowStartedAt = startsNewWindow ? now : owner.FailureWindowStartedAt!.Value;
        var failedAttempts = startsNewWindow ? 1 : owner.FailedAttempts + 1;
        var lockedUntil = failedAttempts >= MaximumFailures
            ? windowStartedAt.Add(AttemptWindow)
            : (DateTimeOffset?)null;

        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE administration.mfa_owner_state
            SET failed_attempts = @attempts,
                failure_window_started_at = @window_started,
                locked_until = @locked_until,
                updated_at = @now
            WHERE owner_github_id = @owner
            """;
        command.Parameters.AddWithValue("attempts", failedAttempts);
        command.Parameters.AddWithValue("window_started", windowStartedAt);
        command.Parameters.Add(new NpgsqlParameter("locked_until", NpgsqlDbType.TimestampTz)
        {
            Value = lockedUntil is null ? DBNull.Value : lockedUntil.Value
        });
        command.Parameters.AddWithValue("now", now);
        command.Parameters.AddWithValue("owner", owner.OwnerGitHubId);
        await command.ExecuteNonQueryAsync(cancellationToken);
        return lockedUntil is null
            ? new AdminMfaAttemptResult(AdminMfaAttemptStatus.InvalidCode)
            : new AdminMfaAttemptResult(AdminMfaAttemptStatus.Locked, lockedUntil);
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
                failed_attempts = 0,
                failure_window_started_at = NULL,
                locked_until = NULL,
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
        int FailedAttempts,
        DateTimeOffset? FailureWindowStartedAt,
        DateTimeOffset? LockedUntil);

    private sealed record ChallengeState(
        long OwnerGitHubId,
        int CredentialVersion,
        DateTimeOffset ExpiresAt,
        DateTimeOffset? ConsumedAt);
}
