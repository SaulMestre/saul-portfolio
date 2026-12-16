using Portfolio.Application.Administration;

namespace Portfolio.Tests;

// These endpoint fixtures exercise document authorization, not the MFA workflow.
internal sealed class CurrentCredentialMfaStore : IAdminMfaStore
{
    public Task<bool> SynchronizeCredentialVersionAsync(
        long ownerGitHubId, int credentialVersion, DateTimeOffset now,
        CancellationToken cancellationToken) => Task.FromResult(credentialVersion == 1);

    public Task CreateChallengeAsync(AdminMfaChallenge challenge, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<AdminMfaAttemptResult> CompleteAttemptAsync(
        AdminMfaAttempt attempt, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
}
