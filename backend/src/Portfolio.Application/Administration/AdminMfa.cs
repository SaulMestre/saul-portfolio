using System.Security.Cryptography;
using System.Text;

namespace Portfolio.Application.Administration;

public enum AdminMfaAttemptStatus
{
    Succeeded,
    InvalidCode,
    InvalidChallenge,
    Expired,
    Replayed,
    Locked,
    CredentialVersionMismatch
}

public sealed record AdminMfaChallenge(
    string ChallengeKeyHash,
    long OwnerGitHubId,
    int CredentialVersion,
    DateTimeOffset IssuedAt,
    DateTimeOffset ExpiresAt);

public sealed record AdminMfaAttempt(
    string ChallengeKeyHash,
    long OwnerGitHubId,
    int CredentialVersion,
    DateTimeOffset AttemptedAt,
    long? MatchedTimeStep);

public sealed record AdminMfaAttemptResult(
    AdminMfaAttemptStatus Status,
    DateTimeOffset? RetryAt = null);

public sealed record IssuedAdminMfaChallenge(
    string ChallengeKey,
    DateTimeOffset ExpiresAt);

public interface IAdminMfaStore
{
    Task<bool> SynchronizeCredentialVersionAsync(
        long ownerGitHubId,
        int credentialVersion,
        DateTimeOffset now,
        CancellationToken cancellationToken);

    Task CreateChallengeAsync(AdminMfaChallenge challenge, CancellationToken cancellationToken);

    Task<AdminMfaAttemptResult> CompleteAttemptAsync(
        AdminMfaAttempt attempt,
        CancellationToken cancellationToken);
}

public interface IAdminTotpVerifier
{
    long? MatchTimeStep(string code, DateTimeOffset timestamp);
}

public sealed class AdminMfaService(
    IAdminMfaStore store,
    IAdminTotpVerifier verifier,
    TimeProvider timeProvider)
{
    public static readonly TimeSpan ChallengeLifetime = TimeSpan.FromMinutes(5);

    public async Task<IssuedAdminMfaChallenge> IssueChallengeAsync(
        long ownerGitHubId,
        int credentialVersion,
        CancellationToken cancellationToken)
    {
        if (ownerGitHubId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(ownerGitHubId));
        }

        if (credentialVersion <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(credentialVersion));
        }

        var issuedAt = timeProvider.GetUtcNow();
        var challengeKey = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        var challenge = new AdminMfaChallenge(
            HashChallengeKey(challengeKey),
            ownerGitHubId,
            credentialVersion,
            issuedAt,
            issuedAt.Add(ChallengeLifetime));
        await store.CreateChallengeAsync(challenge, cancellationToken);
        return new IssuedAdminMfaChallenge(challengeKey, challenge.ExpiresAt);
    }

    public Task<AdminMfaAttemptResult> VerifyAsync(
        string challengeKey,
        long ownerGitHubId,
        int credentialVersion,
        string code,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(challengeKey);
        ArgumentNullException.ThrowIfNull(code);

        var now = timeProvider.GetUtcNow();
        var matchedStep = IsSixDigitCode(code)
            ? verifier.MatchTimeStep(code, now)
            : null;
        return store.CompleteAttemptAsync(
            new AdminMfaAttempt(
                HashChallengeKey(challengeKey),
                ownerGitHubId,
                credentialVersion,
                now,
                matchedStep),
            cancellationToken);
    }

    private static bool IsSixDigitCode(string code) =>
        code.Length == 6 && code.All(character => character is >= '0' and <= '9');

    private static string HashChallengeKey(string challengeKey) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(challengeKey))).ToLowerInvariant();
}
