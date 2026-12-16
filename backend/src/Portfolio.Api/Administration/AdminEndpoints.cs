using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Portfolio.Application.Administration;

namespace Portfolio.Api.Administration;

public static class AdminEndpoints
{
    public static void MapAdminEndpoints(this WebApplication app, AdminOptions options)
    {
        app.MapAdminKnowledgeListEndpoints();
        app.MapAdminKnowledgeImportEndpoints();
        app.MapAdminKnowledgeLifecycleEndpoints();

        var auth = app.MapGroup("/api/admin/auth");
        auth.MapGet("/github", (HttpContext context, string? locale) =>
            {
                if (!AdminAuthentication.HasExpectedBackendOrigin(context.Request, options))
                {
                    return Results.Problem(
                        statusCode: StatusCodes.Status400BadRequest,
                        title: "invalid_request",
                        extensions: new Dictionary<string, object?> { ["code"] = "invalid_request" });
                }

                if (locale is not ("es" or "en"))
                {
                    return Results.Problem(
                        statusCode: StatusCodes.Status400BadRequest,
                        title: "invalid_request",
                        extensions: new Dictionary<string, object?> { ["code"] = "invalid_request" });
                }

                var properties = new AuthenticationProperties
                {
                    RedirectUri = $"{options.FrontendOrigin}/{locale}/admin/mfa"
                };
                properties.Items[AdminAuthentication.LocaleProperty] = locale;
                return Results.Challenge(properties, [AdminAuthentication.GitHubScheme]);
            })
            .AllowAnonymous()
            .RequireRateLimiting(AdminRequestSecurity.AnonymousSignInRateLimitPolicy);

        auth.MapGet("/mfa/challenge", async (HttpContext context, IAntiforgery antiforgery) =>
            {
                var pending = await context.AuthenticateAsync(AdminAuthentication.PendingCookieScheme);
                if (!TryReadPendingChallenge(pending, options, out _, out _, out var expiresAt))
                {
                    return Results.Problem(
                        statusCode: StatusCodes.Status401Unauthorized,
                        title: "mfa_challenge_invalid",
                        extensions: new Dictionary<string, object?> { ["code"] = "mfa_challenge_invalid" });
                }

                var tokens = antiforgery.GetAndStoreTokens(context);
                return Results.Ok(new AdminMfaChallengeResponse(expiresAt, tokens.RequestToken));
            })
            .AllowAnonymous()
            .RequireRateLimiting(AdminRequestSecurity.AnonymousSignInRateLimitPolicy);

        auth.MapPost("/mfa/verify", async (
                HttpContext context,
                AdminMfaVerifyRequest request,
                [FromServices] AdminMfaService mfaService,
                [FromServices] IAdminAuditStore auditStore) =>
            {
                var pending = await context.AuthenticateAsync(AdminAuthentication.PendingCookieScheme);
                if (!TryReadPendingChallenge(
                        pending,
                        options,
                        out var challengeKey,
                        out var ownerId,
                        out _))
                {
                    return MfaFailure(StatusCodes.Status401Unauthorized, "mfa_challenge_invalid");
                }

                var result = await mfaService.VerifyAsync(
                    challengeKey,
                    ownerId,
                    options.Mfa.CredentialVersion,
                    request.Code ?? string.Empty,
                    context.RequestAborted);
                await auditStore.AppendAsync(new AdminAuditEvent(
                    Guid.NewGuid(),
                    DateTimeOffset.UtcNow,
                    ownerId,
                    "mfa.verify",
                    MfaAuditOutcome(result.Status),
                    null,
                    null,
                    null), context.RequestAborted);
                if (result.Status != AdminMfaAttemptStatus.Succeeded)
                {
                    return result.Status switch
                    {
                        AdminMfaAttemptStatus.Locked => MfaFailure(
                            StatusCodes.Status429TooManyRequests,
                            "mfa_locked"),
                        AdminMfaAttemptStatus.Expired => MfaFailure(
                            StatusCodes.Status401Unauthorized,
                            "mfa_challenge_expired"),
                        AdminMfaAttemptStatus.InvalidChallenge => MfaFailure(
                            StatusCodes.Status401Unauthorized,
                            "mfa_challenge_invalid"),
                        AdminMfaAttemptStatus.CredentialVersionMismatch => MfaFailure(
                            StatusCodes.Status503ServiceUnavailable,
                            "admin_unavailable"),
                        AdminMfaAttemptStatus.Replayed => MfaFailure(
                            StatusCodes.Status400BadRequest,
                            "mfa_code_reused"),
                        _ => MfaFailure(StatusCodes.Status400BadRequest, "mfa_code_invalid")
                    };
                }

                var displayName = pending.Principal?.FindFirstValue(ClaimTypes.Name) ?? "owner";
                var principal = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(
                        ClaimTypes.NameIdentifier,
                        ownerId.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                    new Claim(ClaimTypes.Name, displayName),
                    new Claim(AdminAuthentication.MfaVerifiedClaim, "true"),
                    new Claim(
                        AdminAuthentication.CredentialVersionClaim,
                        options.Mfa.CredentialVersion.ToString(
                            System.Globalization.CultureInfo.InvariantCulture))
                ], AdminAuthentication.CookieScheme));
                await context.SignOutAsync(AdminAuthentication.PendingCookieScheme);
                await context.SignInAsync(
                    AdminAuthentication.CookieScheme,
                    principal,
                    new AuthenticationProperties
                    {
                        IssuedUtc = DateTimeOffset.UtcNow,
                        IsPersistent = false
                    });
                return Results.NoContent();
            })
            .AllowAnonymous()
            .RequireRateLimiting(AdminRequestSecurity.AnonymousSignInRateLimitPolicy);

        auth.MapGet("/session", (HttpContext context, IAntiforgery antiforgery) =>
            {
                var tokens = antiforgery.GetAndStoreTokens(context);
                return Results.Ok(new AdminSessionResponse(
                    true,
                    context.User.FindFirstValue(ClaimTypes.Name),
                    tokens.RequestToken));
            })
            .RequireAuthorization(AdminAuthentication.OwnerPolicy)
            .RequireRateLimiting(AdminRequestSecurity.OwnerOperationRateLimitPolicy);

        auth.MapPost("/logout", async (
                HttpContext context,
                [FromServices] IAdminAuditStore auditStore) =>
            {
                var ownerId = long.Parse(
                    context.User.FindFirstValue(ClaimTypes.NameIdentifier)!,
                    System.Globalization.CultureInfo.InvariantCulture);
                await auditStore.AppendAsync(new AdminAuditEvent(
                    Guid.NewGuid(),
                    DateTimeOffset.UtcNow,
                    ownerId,
                    "sign_out",
                    "succeeded",
                    null,
                    null,
                    null), CancellationToken.None);
                await context.SignOutAsync(AdminAuthentication.CookieScheme);
                return Results.NoContent();
            })
            .RequireAuthorization(AdminAuthentication.OwnerPolicy)
            .RequireRateLimiting(AdminRequestSecurity.OwnerOperationRateLimitPolicy);
    }

    private sealed record AdminSessionResponse(
        bool Authenticated,
        string? DisplayName,
        string? RequestToken);

    private sealed record AdminMfaChallengeResponse(
        DateTimeOffset ExpiresAt,
        string? RequestToken);

    private sealed record AdminMfaVerifyRequest(string? Code);

    private static bool TryReadPendingChallenge(
        AuthenticateResult pending,
        AdminOptions options,
        out string challengeKey,
        out long ownerId,
        out DateTimeOffset expiresAt)
    {
        challengeKey = pending.Principal?.FindFirstValue(AdminAuthentication.ChallengeKeyClaim) ?? "";
        var ownerClaim = pending.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        var versionClaim = pending.Principal?.FindFirstValue(AdminAuthentication.CredentialVersionClaim);
        expiresAt = pending.Properties?.ExpiresUtc ?? DateTimeOffset.MinValue;
        var parsedOwnerId = 0L;
        var isValid = pending.Succeeded &&
            long.TryParse(
                ownerClaim,
                System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture,
                out parsedOwnerId) &&
            parsedOwnerId > 0 &&
            string.Equals(
                versionClaim,
                options.Mfa.CredentialVersion.ToString(
                    System.Globalization.CultureInfo.InvariantCulture),
                StringComparison.Ordinal) &&
            challengeKey.Length == 64 &&
            expiresAt > DateTimeOffset.UtcNow;
        ownerId = parsedOwnerId;
        return isValid;
    }

    private static IResult MfaFailure(int statusCode, string code) =>
        Results.Problem(
            statusCode: statusCode,
            title: code,
            extensions: new Dictionary<string, object?> { ["code"] = code });

    private static string MfaAuditOutcome(AdminMfaAttemptStatus status) => status switch
    {
        AdminMfaAttemptStatus.Succeeded => "succeeded",
        AdminMfaAttemptStatus.InvalidCode => "invalid",
        AdminMfaAttemptStatus.InvalidChallenge => "challenge_invalid",
        AdminMfaAttemptStatus.Expired => "expired",
        AdminMfaAttemptStatus.Replayed => "replayed",
        AdminMfaAttemptStatus.Locked => "locked",
        AdminMfaAttemptStatus.CredentialVersionMismatch => "version_mismatch",
        _ => "failed"
    };
}
