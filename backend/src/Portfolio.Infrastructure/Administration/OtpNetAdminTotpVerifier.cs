using OtpNet;
using Portfolio.Application.Administration;

namespace Portfolio.Infrastructure.Administration;

public sealed class OtpNetAdminTotpVerifier : IAdminTotpVerifier
{
    private static readonly VerificationWindow AcceptedWindow = new(previous: 1, future: 1);
    private readonly Totp _totp;

    public OtpNetAdminTotpVerifier(string base32Secret)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(base32Secret);
        _totp = new Totp(
            Base32Encoding.ToBytes(base32Secret),
            step: 30,
            mode: OtpHashMode.Sha1,
            totpSize: 6);
    }

    public long? MatchTimeStep(string code, DateTimeOffset timestamp) =>
        _totp.VerifyTotp(timestamp.UtcDateTime, code, out var timeStep, AcceptedWindow)
            ? timeStep
            : null;
}
