using Npgsql;
using Portfolio.Application.Administration;
using Portfolio.Infrastructure.Administration;
using Portfolio.Infrastructure.Knowledge.Persistence;
using Xunit;

namespace Portfolio.Tests;

public sealed class AdminPersistenceTests
{
    private static NpgsqlDataSource OpenTestSource(string variable)
    {
        var value = Environment.GetEnvironmentVariable(variable)
            ?? throw new InvalidOperationException("Run the isolated knowledge database test script.");
        var settings = new NpgsqlConnectionStringBuilder(value);
        if (settings.Host != "127.0.0.1" || settings.Database != "portfolio_knowledge_clean" ||
            settings.Username is not ("knowledge_test_operator" or "knowledge_test_public"))
        {
            throw new InvalidOperationException("Administration tests require the disposable local database.");
        }

        return NpgsqlDataSource.Create(value);
    }

    [Fact]
    public async Task ExpiredRowsRemainStorableAndLifetimeBoundsAreEnforced()
    {
        await using var source = OpenTestSource("KNOWLEDGE_TEST_OPERATOR");
        var now = DateTimeOffset.UtcNow;
        var issuedAt = now.AddHours(-10);
        var lastActivityAt = now.AddHours(-9);
        var expiredSession = source.CreateCommand("""
            INSERT INTO administration.admin_sessions
                (session_key_hash, protected_ticket, issued_at, last_activity_at, idle_expires_at, absolute_expires_at)
            VALUES (@hash, @ticket, @issued, @activity, @idle, @absolute)
            """);
        expiredSession.Parameters.AddWithValue("hash", Fingerprint());
        expiredSession.Parameters.AddWithValue("ticket", new byte[] { 1, 2, 3 });
        expiredSession.Parameters.AddWithValue("issued", issuedAt);
        expiredSession.Parameters.AddWithValue("activity", lastActivityAt);
        expiredSession.Parameters.AddWithValue("idle", lastActivityAt.AddMinutes(15));
        expiredSession.Parameters.AddWithValue("absolute", issuedAt.AddHours(8));
        Assert.Equal(1, await expiredSession.ExecuteNonQueryAsync());

        var createdAt = now.AddDays(-2);
        var expiredIdempotencyRecord = Record(
            Random.Shared.NextInt64(1, long.MaxValue), Guid.NewGuid(), createdAt) with
        {
            State = AdminIdempotencyState.Completed,
            ResultCode = "expired"
        };
        await InsertIdempotencyAsync(source, expiredIdempotencyRecord);
        var idempotencyStore = new Portfolio.Infrastructure.Administration.PostgresAdminIdempotencyStore(source);
        Assert.Equal(1, await idempotencyStore.PruneExpiredAsync(now, 1, CancellationToken.None));
        var expiredRecordQuery = source.CreateCommand(
            "SELECT count(*) FROM administration.idempotency_records WHERE record_id = @record");
        expiredRecordQuery.Parameters.AddWithValue("record", expiredIdempotencyRecord.RecordId);
        Assert.Equal(0L, await expiredRecordQuery.ExecuteScalarAsync());

        var invalidSession = source.CreateCommand("""
            INSERT INTO administration.admin_sessions
                (session_key_hash, protected_ticket, issued_at, last_activity_at, idle_expires_at, absolute_expires_at)
            VALUES (@hash, @ticket, @issued, @activity, @idle, @absolute)
            """);
        invalidSession.Parameters.AddWithValue("hash", Fingerprint());
        invalidSession.Parameters.AddWithValue("ticket", new byte[] { 4, 5, 6 });
        invalidSession.Parameters.AddWithValue("issued", now);
        invalidSession.Parameters.AddWithValue("activity", now);
        invalidSession.Parameters.AddWithValue("idle", now.AddMinutes(31));
        invalidSession.Parameters.AddWithValue("absolute", now.AddHours(8));
        var sessionError = await Assert.ThrowsAsync<PostgresException>(() => invalidSession.ExecuteNonQueryAsync());
        Assert.Equal(PostgresErrorCodes.CheckViolation, sessionError.SqlState);

        var invalidIdempotency = source.CreateCommand("""
            INSERT INTO administration.idempotency_records
                (record_id, owner_github_id, request_key, operation, request_fingerprint, state,
                 created_at, updated_at, expires_at)
            VALUES (@record, @owner, @key, 'admin.document.publish', @fingerprint, 'in_progress',
                    @created, @updated, @expires)
            """);
        invalidIdempotency.Parameters.AddWithValue("record", Guid.NewGuid());
        invalidIdempotency.Parameters.AddWithValue("owner", Random.Shared.NextInt64(1, long.MaxValue));
        invalidIdempotency.Parameters.AddWithValue("key", Guid.NewGuid());
        invalidIdempotency.Parameters.AddWithValue("fingerprint", Fingerprint());
        invalidIdempotency.Parameters.AddWithValue("created", now);
        invalidIdempotency.Parameters.AddWithValue("updated", now);
        invalidIdempotency.Parameters.AddWithValue("expires", now.AddHours(25));
        var idempotencyError = await Assert.ThrowsAsync<PostgresException>(() => invalidIdempotency.ExecuteNonQueryAsync());
        Assert.Equal(PostgresErrorCodes.CheckViolation, idempotencyError.SqlState);
    }

    [Fact]
    public async Task ConcurrentClaimsForAnOwnerAndRequestKeyAllowOnlyOneInsert()
    {
        await using var source = OpenTestSource("KNOWLEDGE_TEST_OPERATOR");
        var store = new PostgresAdminIdempotencyStore(source);
        var owner = Random.Shared.NextInt64(1, long.MaxValue);
        var key = Guid.NewGuid();
        var createdAt = DateTimeOffset.UtcNow;
        var proposed = Record(owner, key, createdAt);

        var results = await Task.WhenAll(
            store.TryClaimAsync(proposed, CancellationToken.None),
            store.TryClaimAsync(proposed with { RecordId = Guid.NewGuid() }, CancellationToken.None));

        Assert.Single(results, claim => claim.Status == AdminIdempotencyClaimStatus.Acquired);
        Assert.Single(results, claim => claim.Status == AdminIdempotencyClaimStatus.Existing);
    }

    [Fact]
    public async Task ExpiredInProgressClaimRemainsReservedUntilReconciled()
    {
        await using var source = OpenTestSource("KNOWLEDGE_TEST_OPERATOR");
        var store = new PostgresAdminIdempotencyStore(source);
        var now = DateTimeOffset.UtcNow;
        var expired = Record(Random.Shared.NextInt64(1, long.MaxValue), Guid.NewGuid(), now.AddDays(-2));
        await InsertIdempotencyAsync(source, expired);
        var proposed = expired with
        {
            RecordId = Guid.NewGuid(),
            CreatedAt = now,
            UpdatedAt = now,
            ExpiresAt = now.AddHours(24)
        };

        var claim = await store.TryClaimAsync(proposed, CancellationToken.None);
        Assert.Equal(AdminIdempotencyClaimStatus.Existing, claim.Status);
        Assert.Equal(0, await store.PruneExpiredAsync(now, 1000, CancellationToken.None));

        var recovered = await store.CompleteAsync(
            expired.RecordId,
            AdminIdempotencyState.Completed,
            new AdminCommandOutcome("published"),
            now,
            CancellationToken.None);
        Assert.Equal(AdminIdempotencyState.Completed, recovered.State);
        Assert.Equal("published", recovered.ResultCode);
    }

    [Fact]
    public async Task TicketAdapterPersistsAndRevokesGeneratedSessionKeys()
    {
        await using var source = OpenTestSource("KNOWLEDGE_TEST_OPERATOR");
        var store = new PostgresAdminTicketStore(source, new TestTicketProtector());
        var adapter = new Portfolio.Api.Administration.AdminTicketStoreAdapter(store);
        var identity = new System.Security.Claims.ClaimsIdentity(
            new[] { new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Name, "test-owner") },
            "test");
        var ticket = new Microsoft.AspNetCore.Authentication.AuthenticationTicket(
            new System.Security.Claims.ClaimsPrincipal(identity), "test");

        var key = await adapter.StoreAsync(ticket);
        try
        {
            var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(key))).ToLowerInvariant();
            Assert.NotNull(await store.GetAsync(hash, DateTimeOffset.UtcNow, CancellationToken.None));
            var retrieved = await adapter.RetrieveAsync(key);
            Assert.Equal("test-owner", retrieved?.Principal.Identity?.Name);
            await adapter.RenewAsync(key, ticket);
            Assert.NotNull(await adapter.RetrieveAsync(key));
        }
        finally
        {
            await adapter.RemoveAsync(key);
        }

        Assert.Null(await adapter.RetrieveAsync(key));
    }

    [Fact]
    public async Task TicketStoreHonorsExpiryRenewalAndRevocation()
    {
        await using var source = OpenTestSource("KNOWLEDGE_TEST_OPERATOR");
        var ticketProtector = new TestTicketProtector();
        var store = new PostgresAdminTicketStore(source, ticketProtector);
        var now = DateTimeOffset.UtcNow;
        var keyHash = Fingerprint();
        var ticket = new byte[] { 1, 2, 3 };
        await store.StoreAsync(new AdminTicketSession(
            keyHash,
            ticket,
            now,
            now,
            now.AddMinutes(30),
            now.AddHours(8)), CancellationToken.None);
        var persistedTicket = source.CreateCommand(
            "SELECT protected_ticket FROM administration.admin_sessions WHERE session_key_hash = @hash");
        persistedTicket.Parameters.AddWithValue("hash", keyHash);
        var encrypted = Assert.IsType<byte[]>(await persistedTicket.ExecuteScalarAsync());
        Assert.NotEqual(Convert.ToHexString(ticket), Convert.ToHexString(encrypted));

        Assert.Equal(ticket, (await store.GetAsync(keyHash, now.AddMinutes(1), CancellationToken.None))?.Ticket);
        Assert.True(await store.RenewAsync(
            keyHash, [4, 5, 6], now.AddMinutes(1), now.AddMinutes(31), CancellationToken.None));
        Assert.Null(await store.GetAsync(keyHash, now.AddMinutes(32), CancellationToken.None));
        Assert.True(await store.PruneExpiredAsync(now.AddMinutes(32), 1000, CancellationToken.None) > 0);
        Assert.False(await store.RemoveAsync(keyHash, CancellationToken.None));
    }

    [Fact]
    public async Task AuditEventsAreAppendOnlyForTheAdministrativeRole()
    {
        await using var source = OpenTestSource("KNOWLEDGE_TEST_OPERATOR");
        var eventId = Guid.NewGuid();
        var insert = source.CreateCommand("""
            INSERT INTO administration.audit_events
                (event_id, occurred_at, actor_github_id, operation, outcome)
            VALUES (@id, @occurred, @actor, 'admin.document.publish', 'completed')
            """);
        insert.Parameters.AddWithValue("id", eventId);
        insert.Parameters.AddWithValue("occurred", DateTimeOffset.UtcNow);
        insert.Parameters.AddWithValue("actor", Random.Shared.NextInt64(1, long.MaxValue));
        Assert.Equal(1, await insert.ExecuteNonQueryAsync());

        var update = source.CreateCommand(
            "UPDATE administration.audit_events SET outcome = 'changed' WHERE event_id = @id");
        update.Parameters.AddWithValue("id", eventId);
        var updateError = await Assert.ThrowsAsync<PostgresException>(() => update.ExecuteNonQueryAsync());
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, updateError.SqlState);

        var delete = source.CreateCommand("DELETE FROM administration.audit_events WHERE event_id = @id");
        delete.Parameters.AddWithValue("id", eventId);
        var deleteError = await Assert.ThrowsAsync<PostgresException>(() => delete.ExecuteNonQueryAsync());
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, deleteError.SqlState);
    }

    [Fact]
    public async Task ConcurrentRetentionCallsRemoveOnlyOldRowsWithoutOverlap()
    {
        await using var source = OpenTestSource("KNOWLEDGE_TEST_OPERATOR");
        await using var reader = OpenTestSource("KNOWLEDGE_TEST_READER");
        var token = CancellationToken.None;
        var marker = Guid.NewGuid();
        await using var insert = source.CreateCommand("""
            INSERT INTO administration.audit_events (event_id, occurred_at, operation, outcome, document_id)
            SELECT gen_random_uuid(), now() - interval '100 days', 'fixture', 'old', @marker
            FROM generate_series(1, 700)
            UNION ALL
            SELECT gen_random_uuid(), now(), 'fixture', 'recent', @marker
            """);
        insert.Parameters.AddWithValue("marker", marker);
        Assert.Equal(701, await insert.ExecuteNonQueryAsync(token));

        var store = new PostgresAdminAuditRetentionStore(source);
        var removed = await Task.WhenAll(store.PruneBatchAsync(token), store.PruneBatchAsync(token));
        Assert.All(removed, count => Assert.InRange(count, 0, 500));
        Assert.Equal(700, removed.Sum());
        Assert.Equal(0, await store.PruneBatchAsync(token));
        await using var remaining = source.CreateCommand("""
            SELECT outcome FROM administration.audit_events WHERE document_id = @marker
            """);
        remaining.Parameters.AddWithValue("marker", marker);
        Assert.Equal("recent", await remaining.ExecuteScalarAsync(token));

        var readerStore = new PostgresAdminAuditRetentionStore(reader);
        var denied = await Assert.ThrowsAsync<PostgresException>(() => readerStore.PruneBatchAsync(token));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, denied.SqlState);
    }

    [Fact]
    public async Task PublicReaderCannotAccessAdministrationSchema()
    {
        await using var source = OpenTestSource("KNOWLEDGE_TEST_READER");
        var query = source.CreateCommand("SELECT count(*) FROM administration.admin_sessions");
        var error = await Assert.ThrowsAsync<PostgresException>(() => query.ExecuteScalarAsync());
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, error.SqlState);
    }

    [Fact]
    public async Task MfaStoreSerializesReplayLockoutAndCredentialRotation()
    {
        await using var source = OpenTestSource("KNOWLEDGE_TEST_OPERATOR");
        var store = new PostgresAdminMfaStore(source);
        var owner = Random.Shared.NextInt64(1, long.MaxValue);
        var now = DateTimeOffset.UtcNow;
        var first = Challenge(owner, 1, now);
        await store.CreateChallengeAsync(first, CancellationToken.None);
        var acceptedStep = now.ToUnixTimeSeconds() / 30;
        var attempt = new AdminMfaAttempt(
            first.ChallengeKeyHash,
            owner,
            1,
            now.AddSeconds(1),
            acceptedStep);

        var concurrent = await Task.WhenAll(
            store.CompleteAttemptAsync(attempt, CancellationToken.None),
            store.CompleteAttemptAsync(attempt, CancellationToken.None));
        Assert.Single(concurrent, result => result.Status == AdminMfaAttemptStatus.Succeeded);
        Assert.Single(concurrent, result => result.Status == AdminMfaAttemptStatus.InvalidChallenge);

        var replay = Challenge(owner, 1, now.AddSeconds(2));
        await store.CreateChallengeAsync(replay, CancellationToken.None);
        var replayResult = await store.CompleteAttemptAsync(
            attempt with
            {
                ChallengeKeyHash = replay.ChallengeKeyHash,
                AttemptedAt = now.AddSeconds(3)
            },
            CancellationToken.None);
        Assert.Equal(AdminMfaAttemptStatus.Replayed, replayResult.Status);

        var failed = Challenge(owner, 1, now.AddSeconds(4));
        await store.CreateChallengeAsync(failed, CancellationToken.None);
        AdminMfaAttemptResult? failure = null;
        for (var index = 0; index < 5; index++)
        {
            failure = await store.CompleteAttemptAsync(
                new AdminMfaAttempt(
                    failed.ChallengeKeyHash,
                    owner,
                    1,
                    now.AddSeconds(5 + index),
                    null),
                CancellationToken.None);
        }

        Assert.Equal(AdminMfaAttemptStatus.Locked, failure?.Status);
        Assert.NotNull(failure?.RetryAt);

        var rotated = Challenge(owner, 2, now.AddMinutes(16));
        await store.CreateChallengeAsync(rotated, CancellationToken.None);
        var rotatedResult = await store.CompleteAttemptAsync(
            new AdminMfaAttempt(
                rotated.ChallengeKeyHash,
                owner,
                2,
                now.AddMinutes(16).AddSeconds(1),
                acceptedStep + 32),
            CancellationToken.None);
        Assert.Equal(AdminMfaAttemptStatus.Succeeded, rotatedResult.Status);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.CreateChallengeAsync(
                Challenge(owner, 1, now.AddMinutes(17)),
                CancellationToken.None));
    }

    [Fact]
    public async Task MfaFailuresUseARollingWindowAcrossChallengesAndStoreInstances()
    {
        await using var source = OpenTestSource("KNOWLEDGE_TEST_OPERATOR");
        var store = new PostgresAdminMfaStore(source);
        var owner = Random.Shared.NextInt64(1, long.MaxValue);
        var now = new DateTimeOffset(2026, 12, 16, 10, 0, 0, TimeSpan.Zero);

        async Task<AdminMfaAttemptResult> AttemptAtAsync(int minute)
        {
            var time = now.AddMinutes(minute);
            var challenge = Challenge(owner, 1, time);
            await store.CreateChallengeAsync(challenge, CancellationToken.None);
            // A new store instance simulates the absence of in-memory state after a restart.
            return await new PostgresAdminMfaStore(source).CompleteAttemptAsync(
                new AdminMfaAttempt(challenge.ChallengeKeyHash, owner, 1, time, null),
                CancellationToken.None);
        }

        foreach (var minute in new[] { 0, 11, 12, 13 })
        {
            Assert.Equal(AdminMfaAttemptStatus.InvalidCode, (await AttemptAtAsync(minute)).Status);
        }

        var initialLock = await AttemptAtAsync(14);
        Assert.Equal(AdminMfaAttemptStatus.Locked, initialLock.Status);
        Assert.Equal(now.AddMinutes(15), initialLock.RetryAt);

        // Only the failure at minute zero has expired; the other four still count.
        var nextLock = await AttemptAtAsync(15);
        Assert.Equal(AdminMfaAttemptStatus.Locked, nextLock.Status);
        Assert.Equal(now.AddMinutes(26), nextLock.RetryAt);
        var stillLocked = await AttemptAtAsync(16);
        Assert.Equal(nextLock, stillLocked);

        var afterExpiry = await AttemptAtAsync(30);
        Assert.Equal(AdminMfaAttemptStatus.InvalidCode, afterExpiry.Status);
    }

    [Fact]
    public async Task SuccessfulMfaDoesNotEraseRecentFailures()
    {
        await using var source = OpenTestSource("KNOWLEDGE_TEST_OPERATOR");
        var store = new PostgresAdminMfaStore(source);
        var owner = Random.Shared.NextInt64(1, long.MaxValue);
        var now = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        var challenge = Challenge(owner, 1, now);
        await store.CreateChallengeAsync(challenge, CancellationToken.None);
        var attempt = new AdminMfaAttempt(challenge.ChallengeKeyHash, owner, 1, now, null);

        var failures = await Task.WhenAll(Enumerable.Range(0, 4)
            .Select(_ => store.CompleteAttemptAsync(attempt, CancellationToken.None)));
        Assert.All(failures, failure => Assert.Equal(AdminMfaAttemptStatus.InvalidCode, failure.Status));
        var accepted = await store.CompleteAttemptAsync(
            attempt with { MatchedTimeStep = 42 }, CancellationToken.None);
        Assert.Equal(AdminMfaAttemptStatus.Succeeded, accepted.Status);

        var next = Challenge(owner, 1, now.AddSeconds(1));
        await store.CreateChallengeAsync(next, CancellationToken.None);
        var locked = await store.CompleteAttemptAsync(
            attempt with { ChallengeKeyHash = next.ChallengeKeyHash, AttemptedAt = next.IssuedAt },
            CancellationToken.None);
        Assert.Equal(AdminMfaAttemptStatus.Locked, locked.Status);
        Assert.Equal(now.AddMinutes(15), locked.RetryAt);
    }

    [Fact]
    public async Task CredentialVersionIsMonotonicAndInvalidatesPendingChallengesWithoutNewLogin()
    {
        await using var source = OpenTestSource("KNOWLEDGE_TEST_OPERATOR");
        var store = new PostgresAdminMfaStore(source);
        var owner = Random.Shared.NextInt64(1, long.MaxValue);
        var now = DateTimeOffset.UtcNow;
        var pending = Challenge(owner, 1, now);
        await store.CreateChallengeAsync(pending, CancellationToken.None);
        Assert.True(await store.SynchronizeCredentialVersionAsync(owner, 1, now, CancellationToken.None));

        Assert.True(await store.SynchronizeCredentialVersionAsync(
            owner, 2, now.AddSeconds(1), CancellationToken.None));
        var restartedStore = new PostgresAdminMfaStore(source);
        Assert.False(await restartedStore.SynchronizeCredentialVersionAsync(
            owner, 1, now.AddSeconds(2), CancellationToken.None));
        Assert.True(await restartedStore.SynchronizeCredentialVersionAsync(
            owner, 2, now.AddSeconds(2), CancellationToken.None));

        var staleAttempt = await restartedStore.CompleteAttemptAsync(
            new AdminMfaAttempt(pending.ChallengeKeyHash, owner, 1, now.AddSeconds(3), 42),
            CancellationToken.None);
        Assert.Equal(AdminMfaAttemptStatus.CredentialVersionMismatch, staleAttempt.Status);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            restartedStore.CreateChallengeAsync(Challenge(owner, 1, now.AddSeconds(4)), CancellationToken.None));
    }

    [Fact]
    public async Task CorrectCodeIsRejectedAtTheExactChallengeExpiryBoundary()
    {
        await using var source = OpenTestSource("KNOWLEDGE_TEST_OPERATOR");
        var store = new PostgresAdminMfaStore(source);
        var owner = Random.Shared.NextInt64(1, long.MaxValue);
        var now = new DateTimeOffset(2026, 12, 16, 10, 0, 0, TimeSpan.Zero);
        var expiring = Challenge(owner, 1, now);
        await store.CreateChallengeAsync(expiring, CancellationToken.None);
        var attempt = new AdminMfaAttempt(expiring.ChallengeKeyHash, owner, 1, expiring.ExpiresAt, 42);

        var expired = await store.CompleteAttemptAsync(attempt, CancellationToken.None);
        Assert.Equal(AdminMfaAttemptStatus.Expired, expired.Status);
        var fresh = Challenge(owner, 1, expiring.ExpiresAt);
        await store.CreateChallengeAsync(fresh, CancellationToken.None);
        var accepted = await store.CompleteAttemptAsync(
            attempt with { ChallengeKeyHash = fresh.ChallengeKeyHash },
            CancellationToken.None);
        Assert.Equal(AdminMfaAttemptStatus.Succeeded, accepted.Status);
    }

    private static async Task InsertIdempotencyAsync(NpgsqlDataSource source, AdminIdempotencyRecord record)
    {
        await using var command = source.CreateCommand("""
            INSERT INTO administration.idempotency_records
                (record_id, owner_github_id, request_key, operation, target_document_id, target_revision_id,
                 request_fingerprint, state, result_code, result_document_id, result_revision_id,
                 created_at, updated_at, expires_at)
            VALUES (@record, @owner, @key, @operation, @document, @revision, @fingerprint, @state, @result,
                    @resultDocument, @resultRevision, @created, @updated, @expires)
            """);
        command.Parameters.AddWithValue("record", record.RecordId);
        command.Parameters.AddWithValue("owner", record.OwnerGitHubId);
        command.Parameters.AddWithValue("key", record.RequestKey);
        command.Parameters.AddWithValue("operation", record.Operation);
        command.Parameters.AddWithValue("document", (object?)record.TargetDocumentId ?? DBNull.Value);
        command.Parameters.AddWithValue("revision", (object?)record.TargetRevisionId ?? DBNull.Value);
        command.Parameters.AddWithValue("fingerprint", record.RequestFingerprint);
        command.Parameters.AddWithValue("state", record.State switch
        {
            AdminIdempotencyState.InProgress => "in_progress",
            AdminIdempotencyState.Completed => "completed",
            AdminIdempotencyState.Failed => "failed",
            _ => throw new ArgumentOutOfRangeException(nameof(record))
        });
        command.Parameters.AddWithValue("result", (object?)record.ResultCode ?? DBNull.Value);
        command.Parameters.AddWithValue("resultDocument", (object?)record.ResultDocumentId ?? DBNull.Value);
        command.Parameters.AddWithValue("resultRevision", (object?)record.ResultRevisionId ?? DBNull.Value);
        command.Parameters.AddWithValue("created", record.CreatedAt);
        command.Parameters.AddWithValue("updated", record.UpdatedAt);
        command.Parameters.AddWithValue("expires", record.ExpiresAt);
        Assert.Equal(1, await command.ExecuteNonQueryAsync());
    }

    private static string Fingerprint() => Convert.ToHexString(Guid.NewGuid().ToByteArray()).ToLowerInvariant()
        + Convert.ToHexString(Guid.NewGuid().ToByteArray()).ToLowerInvariant();

    private static AdminIdempotencyRecord Record(long owner, Guid key, DateTimeOffset createdAt) =>
        new(Guid.NewGuid(), owner, key, "admin.document.publish", Guid.NewGuid(), Guid.NewGuid(),
            Fingerprint(), AdminIdempotencyState.InProgress, null, null, null, createdAt, createdAt,
            createdAt.AddHours(24));

    private static AdminMfaChallenge Challenge(long owner, int version, DateTimeOffset issuedAt) =>
        new(Fingerprint(), owner, version, issuedAt, issuedAt.AddMinutes(5));

    private sealed class TestTicketProtector : IAdminTicketProtector
    {
        public byte[] Protect(byte[] ticket) => [0xA5, .. ticket];

        public byte[] Unprotect(byte[] protectedTicket) =>
            protectedTicket.Length > 0 && protectedTicket[0] == 0xA5
                ? protectedTicket[1..]
                : throw new InvalidOperationException("Invalid test ticket protection.");
    }
}
