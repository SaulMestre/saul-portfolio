using Portfolio.Application.Administration;
using Portfolio.Infrastructure.Administration;
using Xunit;

namespace Portfolio.Tests;

public sealed class AdminMfaTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 18, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ChallengeContainsOnlyAnOpaqueKeyAndExpiresAfterFiveMinutes()
    {
        var store = new RecordingMfaStore();
        var service = new AdminMfaService(store, new FixedVerifier(null), new FixedTimeProvider(Now));

        var issued = await service.IssueChallengeAsync(123456, 7, CancellationToken.None);

        Assert.Equal(64, issued.ChallengeKey.Length);
        Assert.Equal(Now.AddMinutes(5), issued.ExpiresAt);
        Assert.NotEqual(issued.ChallengeKey, store.Challenge?.ChallengeKeyHash);
        Assert.Equal(64, store.Challenge?.ChallengeKeyHash.Length);
        Assert.Equal(7, store.Challenge?.CredentialVersion);
    }

    [Fact]
    public async Task LeadingZeroCodeIsPassedUnchangedToTheReviewedVerifier()
    {
        var store = new RecordingMfaStore
        {
            AttemptResult = new AdminMfaAttemptResult(AdminMfaAttemptStatus.Succeeded)
        };
        var verifier = new FixedVerifier(42);
        var service = new AdminMfaService(store, verifier, new FixedTimeProvider(Now));

        var result = await service.VerifyAsync("challenge", 123456, 3, "012345", CancellationToken.None);

        Assert.Equal(AdminMfaAttemptStatus.Succeeded, result.Status);
        Assert.Equal("012345", verifier.Code);
        Assert.Equal(42, store.Attempt?.MatchedTimeStep);
    }

    [Theory]
    [InlineData("12345")]
    [InlineData("1234567")]
    [InlineData("12 456")]
    [InlineData("abcdef")]
    public async Task MalformedCodesAreRecordedAsFailedAttempts(string code)
    {
        var store = new RecordingMfaStore();
        var verifier = new FixedVerifier(42);
        var service = new AdminMfaService(store, verifier, new FixedTimeProvider(Now));

        await service.VerifyAsync("challenge", 123456, 3, code, CancellationToken.None);

        Assert.Null(verifier.Code);
        Assert.Null(store.Attempt?.MatchedTimeStep);
    }

    [Theory]
    [InlineData(59L, "287082")]
    [InlineData(1111111109L, "081804")]
    [InlineData(1111111111L, "050471")]
    public void TotpVerifierMatchesRfc6238Sha1VectorsTruncatedToSixDigits(long seconds, string code)
    {
        // RFC 6238 Appendix B uses the public ASCII test vector 12345678901234567890.
        var rfcFixture = OtpNet.Base32Encoding.ToString(
            System.Text.Encoding.ASCII.GetBytes("12345678901234567890"));
        var verifier = new OtpNetAdminTotpVerifier(rfcFixture);
        Assert.Equal(seconds / 30, verifier.MatchTimeStep(code, DateTimeOffset.FromUnixTimeSeconds(seconds)));
    }

    [Fact]
    public void TotpVerifierAcceptsOnlyTheBoundedClockWindow()
    {
        const string secret = "JBSWY3DPEHPK3PXPJBSWY3DPEHPK3PXP";
        var verifier = new OtpNetAdminTotpVerifier(secret);
        var generator = new OtpNet.Totp(OtpNet.Base32Encoding.ToBytes(secret));
        var currentCode = generator.ComputeTotp(Now.UtcDateTime);
        var previousCode = generator.ComputeTotp(Now.AddSeconds(-30).UtcDateTime);
        var futureCode = generator.ComputeTotp(Now.AddSeconds(30).UtcDateTime);
        var staleCode = generator.ComputeTotp(Now.AddSeconds(-60).UtcDateTime);

        Assert.Equal(Now.ToUnixTimeSeconds() / 30, verifier.MatchTimeStep(currentCode, Now));
        Assert.Equal(Now.ToUnixTimeSeconds() / 30 - 1, verifier.MatchTimeStep(previousCode, Now));
        Assert.Equal(Now.ToUnixTimeSeconds() / 30 + 1, verifier.MatchTimeStep(futureCode, Now));
        Assert.Null(verifier.MatchTimeStep(staleCode, Now));
        Assert.Null(verifier.MatchTimeStep("999999", Now));
    }

    private sealed class RecordingMfaStore : IAdminMfaStore
    {
        public AdminMfaChallenge? Challenge { get; private set; }
        public AdminMfaAttempt? Attempt { get; private set; }
        public AdminMfaAttemptResult AttemptResult { get; init; } =
            new(AdminMfaAttemptStatus.InvalidCode);

        public Task<bool> SynchronizeCredentialVersionAsync(
            long ownerGitHubId, int credentialVersion, DateTimeOffset now,
            CancellationToken cancellationToken) => Task.FromResult(true);

        public Task CreateChallengeAsync(
            AdminMfaChallenge challenge,
            CancellationToken cancellationToken)
        {
            Challenge = challenge;
            return Task.CompletedTask;
        }

        public Task<AdminMfaAttemptResult> CompleteAttemptAsync(
            AdminMfaAttempt attempt,
            CancellationToken cancellationToken)
        {
            Attempt = attempt;
            return Task.FromResult(AttemptResult);
        }
    }

    private sealed class FixedVerifier(long? matchedStep) : IAdminTotpVerifier
    {
        public string? Code { get; private set; }

        public long? MatchTimeStep(string code, DateTimeOffset timestamp)
        {
            Code = code;
            return matchedStep;
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
