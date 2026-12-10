using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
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
                    RedirectUri = $"{options.FrontendOrigin}/{locale}/admin"
                };
                properties.Items[AdminAuthentication.LocaleProperty] = locale;
                return Results.Challenge(properties, [AdminAuthentication.GitHubScheme]);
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
                IAdminAuditStore auditStore) =>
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
}
