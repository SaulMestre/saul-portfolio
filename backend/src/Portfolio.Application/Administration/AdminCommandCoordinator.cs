namespace Portfolio.Application.Administration;

public sealed class AdminCommandCoordinator(
    IAdminIdempotencyStore store,
    TimeProvider timeProvider)
{
    private static readonly TimeSpan StaleOperationThreshold = TimeSpan.FromMinutes(5);

    public async Task<AdminCommandResult> ExecuteAsync(
        AdminCommandRequest request,
        Func<CancellationToken, Task<AdminCommandOutcome>> execute,
        Func<CancellationToken, Task<AdminCommandOutcome?>> reconcile,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(execute);
        ArgumentNullException.ThrowIfNull(reconcile);
        ValidateRequest(request);

        var now = timeProvider.GetUtcNow();
        var proposed = new AdminIdempotencyRecord(
            Guid.NewGuid(),
            request.OwnerGitHubId,
            request.RequestKey,
            request.Operation,
            request.TargetDocumentId,
            request.TargetRevisionId,
            request.RequestFingerprint,
            AdminIdempotencyState.InProgress,
            null,
            null,
            null,
            now,
            now,
            now.AddHours(24));
        var claim = await store.TryClaimAsync(proposed, cancellationToken);

        if (claim.Status == AdminIdempotencyClaimStatus.Conflict)
        {
            return new AdminCommandResult(
                AdminCommandDisposition.Conflict,
                new AdminCommandOutcome("idempotency_conflict", IsFailure: true));
        }

        if (claim.Status == AdminIdempotencyClaimStatus.Acquired)
        {
            var outcome = await execute(cancellationToken);
            ValidateOutcome(outcome);
            var completed = await store.CompleteAsync(
                claim.Record.RecordId,
                outcome.IsFailure ? AdminIdempotencyState.Failed : AdminIdempotencyState.Completed,
                outcome,
                timeProvider.GetUtcNow(),
                cancellationToken);
            return new AdminCommandResult(AdminCommandDisposition.Executed, ReadOutcome(completed));
        }

        if (claim.Record.State != AdminIdempotencyState.InProgress)
        {
            return new AdminCommandResult(
                AdminCommandDisposition.Replayed,
                ReadOutcome(claim.Record));
        }

        now = timeProvider.GetUtcNow();
        if (claim.Record.UpdatedAt > now - StaleOperationThreshold)
        {
            return InProgress();
        }

        var recovered = await reconcile(cancellationToken);
        if (recovered is null)
        {
            return InProgress();
        }

        ValidateOutcome(recovered);
        var completedRecord = await store.CompleteAsync(
            claim.Record.RecordId,
            recovered.IsFailure ? AdminIdempotencyState.Failed : AdminIdempotencyState.Completed,
            recovered,
            timeProvider.GetUtcNow(),
            cancellationToken);
        return new AdminCommandResult(AdminCommandDisposition.Replayed, ReadOutcome(completedRecord));
    }

    private static AdminCommandResult InProgress() =>
        new(AdminCommandDisposition.InProgress, new AdminCommandOutcome("operation_in_progress"));

    private static AdminCommandOutcome ReadOutcome(AdminIdempotencyRecord record)
    {
        if (record.ResultCode is null)
        {
            throw new InvalidOperationException("A terminal idempotency record must contain a result code.");
        }

        return new AdminCommandOutcome(
            record.ResultCode,
            record.ResultDocumentId,
            record.ResultRevisionId,
            record.State == AdminIdempotencyState.Failed);
    }

    private static void ValidateRequest(AdminCommandRequest request)
    {
        if (request.OwnerGitHubId <= 0 ||
            request.RequestKey == Guid.Empty ||
            !IsStableCode(request.Operation, 120) ||
            request.RequestFingerprint is null ||
            request.RequestFingerprint.Length != 64 ||
            request.RequestFingerprint.Any(character => !IsLowerHex(character)))
        {
            throw new ArgumentException("The administrative command request is invalid.", nameof(request));
        }
    }

    private static void ValidateOutcome(AdminCommandOutcome outcome)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        if (!IsStableCode(outcome.Code, 80))
        {
            throw new ArgumentException("The administrative command outcome is invalid.", nameof(outcome));
        }
    }

    private static bool IsStableCode(string? value, int maximumLength) =>
        !string.IsNullOrEmpty(value) &&
        value.Length is > 0 && value.Length <= maximumLength &&
        value[0] is >= 'a' and <= 'z' &&
        value.All(character =>
            character is >= 'a' and <= 'z' or
                >= '0' and <= '9' or '.' or '_' or '-');

    private static bool IsLowerHex(char value) =>
        value is >= '0' and <= '9' or >= 'a' and <= 'f';
}
