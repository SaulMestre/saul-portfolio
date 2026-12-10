using Portfolio.Application.Administration;
using Xunit;

namespace Portfolio.Tests;

public sealed class AdminCommandCoordinatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task SameKeyAndFingerprintReplayTheRecordedOutcome()
    {
        var store = new InMemoryIdempotencyStore();
        var coordinator = new AdminCommandCoordinator(store, new FixedTimeProvider(Now));
        var request = Request();
        var calls = 0;
        var outcome = new AdminCommandOutcome("published", Guid.NewGuid(), Guid.NewGuid());

        var first = await coordinator.ExecuteAsync(request, _ =>
        {
            calls++;
            return Task.FromResult(outcome);
        }, _ => Task.FromResult<AdminCommandOutcome?>(null), CancellationToken.None);
        var replay = await coordinator.ExecuteAsync(request, _ =>
        {
            calls++;
            return Task.FromResult(new AdminCommandOutcome("unexpected"));
        }, _ => Task.FromResult<AdminCommandOutcome?>(null), CancellationToken.None);

        Assert.Equal(AdminCommandDisposition.Executed, first.Disposition);
        Assert.Equal(AdminCommandDisposition.Replayed, replay.Disposition);
        Assert.Equal(outcome, replay.Outcome);
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task SameKeyWithChangedFingerprintReturnsConflictWithoutExecuting()
    {
        var coordinator = new AdminCommandCoordinator(new InMemoryIdempotencyStore(), new FixedTimeProvider(Now));
        var request = Request();
        var calls = 0;
        await coordinator.ExecuteAsync(request, _ =>
        {
            calls++;
            return Task.FromResult(new AdminCommandOutcome("published"));
        }, _ => Task.FromResult<AdminCommandOutcome?>(null), CancellationToken.None);

        var conflict = await coordinator.ExecuteAsync(request with { RequestFingerprint = Fingerprint('b') }, _ =>
        {
            calls++;
            return Task.FromResult(new AdminCommandOutcome("unexpected"));
        }, _ => Task.FromResult<AdminCommandOutcome?>(null), CancellationToken.None);

        Assert.Equal(AdminCommandDisposition.Conflict, conflict.Disposition);
        Assert.Equal("idempotency_conflict", conflict.Outcome?.Code);
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task ConcurrentDuplicateDoesNotExecuteWhileTheFirstCommandIsInProgress()
    {
        var coordinator = new AdminCommandCoordinator(new InMemoryIdempotencyStore(), new FixedTimeProvider(Now));
        var request = Request();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        var firstCommand = coordinator.ExecuteAsync(request, async cancellationToken =>
        {
            Interlocked.Increment(ref calls);
            entered.SetResult();
            await release.Task.WaitAsync(cancellationToken);
            return new AdminCommandOutcome("published");
        }, _ => Task.FromResult<AdminCommandOutcome?>(null), CancellationToken.None);
        await entered.Task;

        var duplicate = await coordinator.ExecuteAsync(request, _ =>
        {
            Interlocked.Increment(ref calls);
            return Task.FromResult(new AdminCommandOutcome("unexpected"));
        }, _ => Task.FromResult<AdminCommandOutcome?>(null), CancellationToken.None);

        Assert.Equal(AdminCommandDisposition.InProgress, duplicate.Disposition);
        Assert.Equal(1, calls);
        release.SetResult();
        Assert.Equal(AdminCommandDisposition.Executed, (await firstCommand).Disposition);
    }

    [Fact]
    public async Task StaleOperationIsReconciledWithoutExecutingAgain()
    {
        var store = new InMemoryIdempotencyStore();
        var coordinator = new AdminCommandCoordinator(store, new FixedTimeProvider(Now));
        var request = Request();
        store.Seed(Record(request, Now.AddMinutes(-6)));
        var commandCalls = 0;
        var recoveryCalls = 0;
        var outcome = new AdminCommandOutcome("published", Guid.NewGuid(), Guid.NewGuid());

        var result = await coordinator.ExecuteAsync(request, _ =>
        {
            commandCalls++;
            return Task.FromResult(new AdminCommandOutcome("unexpected"));
        }, _ =>
        {
            recoveryCalls++;
            return Task.FromResult<AdminCommandOutcome?>(outcome);
        }, CancellationToken.None);

        Assert.Equal(AdminCommandDisposition.Replayed, result.Disposition);
        Assert.Equal(outcome, result.Outcome);
        Assert.Equal(0, commandCalls);
        Assert.Equal(1, recoveryCalls);
        Assert.Equal(AdminIdempotencyState.Completed, store.Get(request).State);
    }

    private static AdminCommandRequest Request() =>
        new(123456, Guid.NewGuid(), "admin.document.publish", Fingerprint('a'),
            Guid.NewGuid(), Guid.NewGuid());

    private static string Fingerprint(char value) => new(value, 64);

    private static AdminIdempotencyRecord Record(AdminCommandRequest request, DateTimeOffset updatedAt) =>
        new(Guid.NewGuid(), request.OwnerGitHubId, request.RequestKey, request.Operation,
            request.TargetDocumentId, request.TargetRevisionId, request.RequestFingerprint,
            AdminIdempotencyState.InProgress, null, null, null, Now.AddMinutes(-10), updatedAt,
            Now.AddHours(1));

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class InMemoryIdempotencyStore : IAdminIdempotencyStore
    {
        private readonly Dictionary<(long Owner, Guid Key), AdminIdempotencyRecord> _records = [];

        public Task<AdminIdempotencyClaim> TryClaimAsync(
            AdminIdempotencyRecord proposed,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var key = (proposed.OwnerGitHubId, proposed.RequestKey);
            if (!_records.TryGetValue(key, out var existing))
            {
                _records.Add(key, proposed);
                return Task.FromResult(new AdminIdempotencyClaim(AdminIdempotencyClaimStatus.Acquired, proposed));
            }

            var status = existing.Operation == proposed.Operation &&
                existing.RequestFingerprint == proposed.RequestFingerprint
                ? AdminIdempotencyClaimStatus.Existing
                : AdminIdempotencyClaimStatus.Conflict;
            return Task.FromResult(new AdminIdempotencyClaim(status, existing));
        }

        public Task<AdminIdempotencyRecord> CompleteAsync(
            Guid recordId,
            AdminIdempotencyState state,
            AdminCommandOutcome outcome,
            DateTimeOffset updatedAt,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var key = _records.Single(pair => pair.Value.RecordId == recordId).Key;
            var completed = _records[key] with
            {
                State = state,
                ResultCode = outcome.Code,
                ResultDocumentId = outcome.DocumentId,
                ResultRevisionId = outcome.RevisionId,
                UpdatedAt = updatedAt
            };
            _records[key] = completed;
            return Task.FromResult(completed);
        }

        public Task<int> PruneExpiredAsync(
            DateTimeOffset now,
            int batchSize,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(0);
        }

        public void Seed(AdminIdempotencyRecord record) =>
            _records.Add((record.OwnerGitHubId, record.RequestKey), record);

        public AdminIdempotencyRecord Get(AdminCommandRequest request) =>
            _records[(request.OwnerGitHubId, request.RequestKey)];
    }
}
