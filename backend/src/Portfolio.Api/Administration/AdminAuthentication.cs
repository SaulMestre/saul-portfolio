using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OAuth;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Portfolio.Application.Administration;
using Portfolio.Infrastructure.Administration;

namespace Portfolio.Api.Administration;

public static class AdminAuthentication
{
    public const string CookieScheme = "PortfolioAdminCookie";
    public const string PendingCookieScheme = "PortfolioAdminPendingCookie";
    public const string GitHubScheme = "PortfolioAdminGitHub";
    public const string OwnerPolicy = "PortfolioAdminOwner";
    public const string LocaleProperty = "portfolio_admin_locale";
    public const string ChallengeKeyClaim = "portfolio_mfa_challenge";
    public const string MfaVerifiedClaim = "portfolio_mfa_verified";
    public const string CredentialVersionClaim = "portfolio_mfa_credential_version";

    private const string CallbackPath = "/signin-github";
    private const string LocaleCookieName = "portfolio.admin.oauth.locale";
    private const string RequiredScope = "read:user";

    public static void AddAdminAuthentication(
        this WebApplicationBuilder builder,
        AdminOptions adminOptions,
        AdminAvailability availability)
    {
        builder.Services.AddAuthentication();
        builder.Services.AddAuthorization();
        if (!availability.IsAvailable)
        {
            return;
        }

        var ownerId = long.Parse(
            adminOptions.GitHub.OwnerUserId!,
            System.Globalization.CultureInfo.InvariantCulture);

        builder.Services.AddDataProtection();
        builder.Services.AddSingleton<IAdminTicketProtector, AdminTicketProtector>();
        builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(adminOptions.DatabaseConnection!));
        builder.Services.AddSingleton<IAdminTicketStore, PostgresAdminTicketStore>();
        builder.Services.AddSingleton<AdminTicketStoreAdapter>();
        builder.Services.AddSingleton<Microsoft.AspNetCore.Authentication.Cookies.ITicketStore>(
            services => services.GetRequiredService<AdminTicketStoreAdapter>());
        builder.Services.AddSingleton<IAdminAuditStore, PostgresAdminAuditStore>();
        builder.Services.TryAddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<IAdminMfaStore, PostgresAdminMfaStore>();
        builder.Services.AddSingleton<IAdminTotpVerifier>(
            _ => new OtpNetAdminTotpVerifier(adminOptions.Mfa.Secret!));
        builder.Services.AddSingleton<AdminMfaService>();
        builder.Services.AddAuthorization(options =>
            options.AddPolicy(OwnerPolicy, policy =>
                policy.AddAuthenticationSchemes(CookieScheme)
                    .RequireAuthenticatedUser()
                    .RequireClaim(ClaimTypes.NameIdentifier, ownerId.ToString(
                        System.Globalization.CultureInfo.InvariantCulture))
                    .RequireClaim(MfaVerifiedClaim, "true")
                    .RequireClaim(
                        CredentialVersionClaim,
                        adminOptions.Mfa.CredentialVersion.ToString(
                            System.Globalization.CultureInfo.InvariantCulture))));
        builder.Services
            .AddAuthentication(options =>
            {
                options.DefaultSignInScheme = PendingCookieScheme;
                options.DefaultChallengeScheme = GitHubScheme;
            })
            .AddCookie(CookieScheme, options =>
            {
                options.Cookie.Name = "portfolio.admin.session";
                options.Cookie.HttpOnly = true;
                options.Cookie.IsEssential = true;
                options.Cookie.Path = "/";
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.Cookie.SecurePolicy = adminOptions.HostedMode
                    ? CookieSecurePolicy.Always
                    : CookieSecurePolicy.SameAsRequest;
                options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
                options.SlidingExpiration = true;
                options.Events.OnValidatePrincipal = context =>
                    ValidateFullSessionVersionAsync(context, ownerId, adminOptions.Mfa.CredentialVersion);

                options.Events.OnRedirectToLogin = context =>
                {
                    return AuditDeniedAccessAsync(
                        context.HttpContext,
                        "authentication_required",
                        StatusCodes.Status401Unauthorized);
                };
                options.Events.OnRedirectToAccessDenied = context =>
                    AuditDeniedAccessAsync(
                        context.HttpContext,
                        "owner_only",
                        StatusCodes.Status403Forbidden);
            })
            .AddCookie(PendingCookieScheme, options =>
            {
                options.Cookie.Name = "portfolio.admin.mfa";
                options.Cookie.HttpOnly = true;
                options.Cookie.IsEssential = true;
                options.Cookie.Path = "/api/admin/auth/mfa";
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.Cookie.SecurePolicy = adminOptions.HostedMode
                    ? CookieSecurePolicy.Always
                    : CookieSecurePolicy.SameAsRequest;
                options.ExpireTimeSpan = AdminMfaService.ChallengeLifetime;
                options.SlidingExpiration = false;
                options.Events.OnRedirectToLogin = context =>
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return Task.CompletedTask;
                };
                options.Events.OnRedirectToAccessDenied = context =>
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return Task.CompletedTask;
                };
            })
            .AddOAuth(GitHubScheme, options => ConfigureGitHubOAuth(options, adminOptions));
        builder.Services.AddOptions<CookieAuthenticationOptions>(CookieScheme)
            .Configure<Microsoft.AspNetCore.Authentication.Cookies.ITicketStore>(
                (options, ticketStore) => options.SessionStore = ticketStore);
    }

    private static async Task ValidateFullSessionVersionAsync(
        CookieValidatePrincipalContext context,
        long ownerId,
        int configuredVersion)
    {
        var principal = context.Principal;
        var ownerClaim = ownerId.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (principal is null || !principal.HasClaim(ClaimTypes.NameIdentifier, ownerClaim) ||
            !principal.HasClaim(MfaVerifiedClaim, "true"))
        {
            // The owner policy already rejects these tickets without accessing MFA state.
            return;
        }

        var services = context.HttpContext.RequestServices;
        var isCurrent = await services.GetRequiredService<IAdminMfaStore>()
            .SynchronizeCredentialVersionAsync(
                ownerId, configuredVersion, services.GetRequiredService<TimeProvider>().GetUtcNow(),
                context.HttpContext.RequestAborted);
        if (!isCurrent || !principal.HasClaim(CredentialVersionClaim,
                configuredVersion.ToString(System.Globalization.CultureInfo.InvariantCulture)))
        {
            context.RejectPrincipal();
        }
    }

    public static bool HasExpectedBackendOrigin(HttpRequest request, AdminOptions adminOptions)
    {
        var callback = new Uri(adminOptions.GitHub.CallbackUrl!, UriKind.Absolute);
        // A default port can be explicit or implicit; non-default ports remain mandatory.
        // Match only the canonical authority forms of the configured callback.
        return string.Equals(request.Scheme, callback.Scheme, StringComparison.OrdinalIgnoreCase) &&
            (string.Equals(request.Host.Value, callback.Authority, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(
                    request.Host.Value,
                    callback.GetComponents(UriComponents.HostAndPort, UriFormat.UriEscaped),
                    StringComparison.OrdinalIgnoreCase));
    }

    private static Task AuditDeniedAccessAsync(HttpContext context, string outcome, int statusCode)
    {
        var actorClaim = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        long? actorId = long.TryParse(actorClaim, out var parsedActorId) ? parsedActorId : null;
        var auditStore = context.RequestServices.GetRequiredService<IAdminAuditStore>();
        return AuditAndSetStatusAsync(auditStore, context, actorId, outcome, statusCode);
    }

    private static async Task AuditAndSetStatusAsync(
        IAdminAuditStore auditStore,
        HttpContext context,
        long? actorId,
        string outcome,
        int statusCode)
    {
        await auditStore.AppendAsync(new AdminAuditEvent(
            Guid.NewGuid(),
            DateTimeOffset.UtcNow,
            actorId,
            "access_denied",
            outcome,
            null,
            null,
            null), context.RequestAborted);
        context.Response.StatusCode = statusCode;
    }

    public static void UseCallbackOriginValidation(
        this WebApplication app,
        AdminOptions adminOptions,
        AdminAvailability availability)
    {
        app.Use(async (context, next) =>
        {
            if (!context.Request.Path.Equals(CallbackPath, StringComparison.OrdinalIgnoreCase))
            {
                await next(context);
                return;
            }

            context.Response.Headers.CacheControl = "no-store";
            context.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
            if (!availability.IsAvailable)
            {
                context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                await context.Response.WriteAsJsonAsync(new
                {
                    type = "about:blank",
                    title = AdminOptions.DisabledReasonCode,
                    status = StatusCodes.Status503ServiceUnavailable,
                    code = availability.ReasonCode ?? AdminOptions.IncompleteConfigurationReasonCode
                }, cancellationToken: context.RequestAborted);
                return;
            }

            var callback = new Uri(adminOptions.GitHub.CallbackUrl!, UriKind.Absolute);
            if (!HasExpectedBackendOrigin(context.Request, adminOptions) ||
                !string.Equals(context.Request.Path.Value, callback.AbsolutePath, StringComparison.Ordinal))
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }

            await next(context);
        });
    }

    public static void UseAdminCookieAuthentication(
        this WebApplication app,
        AdminAvailability availability)
    {
        if (!availability.IsAvailable)
        {
            return;
        }

        app.Use(async (context, next) =>
        {
            if (context.Request.Path.StartsWithSegments("/api/admin"))
            {
                try
                {
                    var result = await context.AuthenticateAsync(CookieScheme);
                    if (result.Succeeded && result.Principal is not null)
                    {
                        context.User = result.Principal;
                    }
                }
                catch (NpgsqlException)
                {
                    await WritePersistenceUnavailableAsync(context);
                    return;
                }
                catch (TimeoutException)
                {
                    await WritePersistenceUnavailableAsync(context);
                    return;
                }
            }

            await next(context);
        });
    }

    private static async Task WritePersistenceUnavailableAsync(HttpContext context)
    {
        context.RequestServices.GetRequiredService<ILoggerFactory>()
            .CreateLogger("Portfolio.Api.Administration")
            .LogWarning("Administration is unavailable because its session store cannot be reached.");
        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
        context.Response.ContentType = "application/problem+json";
        await context.Response.WriteAsJsonAsync(new
        {
            type = "about:blank",
            title = "admin_unavailable",
            status = StatusCodes.Status503ServiceUnavailable,
            code = "admin_unavailable"
        }, cancellationToken: context.RequestAborted);
    }

    private static void ConfigureGitHubOAuth(OAuthOptions options, AdminOptions adminOptions)
    {
        options.ClientId = adminOptions.GitHub.ClientId!;
        options.ClientSecret = adminOptions.GitHub.ClientSecret!;
        options.CallbackPath = CallbackPath;
        options.AuthorizationEndpoint = "https://github.com/login/oauth/authorize";
        options.TokenEndpoint = "https://github.com/login/oauth/access_token";
        options.UserInformationEndpoint = "https://api.github.com/user";
        options.SignInScheme = PendingCookieScheme;
        options.SaveTokens = false;
        options.UsePkce = true;
        options.Scope.Clear();
        options.Scope.Add(RequiredScope);
        options.CorrelationCookie.SameSite = SameSiteMode.Lax;
        options.CorrelationCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.Events.OnRedirectToAuthorizationEndpoint = context =>
        {
            if (context.Properties.Items.TryGetValue(LocaleProperty, out var locale) &&
                (locale == "es" || locale == "en"))
            {
                var callback = new Uri(adminOptions.GitHub.CallbackUrl!, UriKind.Absolute);
                context.Response.Cookies.Append(LocaleCookieName, locale, new CookieOptions
                {
                    HttpOnly = true,
                    SameSite = SameSiteMode.Lax,
                    Secure = callback.Scheme == Uri.UriSchemeHttps,
                    Path = CallbackPath,
                    IsEssential = true
                });
            }

            var redirectUri = QueryHelpers.AddQueryString(context.RedirectUri, "allow_signup", "false");
            context.Response.Redirect(redirectUri);
            return Task.CompletedTask;
        };
        options.Events.OnCreatingTicket = context =>
            ValidateRevokeAndCreateChallengeAsync(context, adminOptions);
        options.Events.OnTicketReceived = context => AuditSignInAsync(context);
        options.Events.OnRemoteFailure = context => HandleRemoteFailureAsync(context, adminOptions);
    }

    private static async Task ValidateRevokeAndCreateChallengeAsync(
        OAuthCreatingTicketContext context,
        AdminOptions adminOptions)
    {
        var accessToken = context.AccessToken;
        if (string.IsNullOrWhiteSpace(accessToken))
        {
            throw new AuthenticationFailureException("GitHub did not issue an access token.");
        }

        var result = await new GitHubIdentityClient().VerifyAndRevokeAsync(
            context.Backchannel,
            accessToken,
            GetGrantedScope(context.TokenResponse.Response),
            adminOptions,
            context.HttpContext.RequestAborted);
        if (!result.IsValid || result.Identity is null)
        {
            throw new AuthenticationFailureException(
                $"GitHub sign-in rejected: {result.ErrorCode ?? "profile_rejected"}.");
        }

        var identity = context.Identity
            ?? throw new AuthenticationFailureException("The administrator identity is invalid.");
        identity.AddClaim(new Claim(
            ClaimTypes.NameIdentifier,
            result.Identity.UserId.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        identity.AddClaim(new Claim(ClaimTypes.Name, result.Identity.Login));
        var challenge = await context.HttpContext.RequestServices
            .GetRequiredService<AdminMfaService>()
            .IssueChallengeAsync(
                result.Identity.UserId,
                adminOptions.Mfa.CredentialVersion,
                context.HttpContext.RequestAborted);
        identity.AddClaim(new Claim(ChallengeKeyClaim, challenge.ChallengeKey));
        identity.AddClaim(new Claim(
            CredentialVersionClaim,
            adminOptions.Mfa.CredentialVersion.ToString(
                System.Globalization.CultureInfo.InvariantCulture)));
        context.Properties.IssuedUtc = DateTimeOffset.UtcNow;
        context.Properties.ExpiresUtc = challenge.ExpiresAt;
        context.Properties.IsPersistent = false;
    }

    private static string? GetGrantedScope(JsonDocument? tokenResponse)
    {
        if (tokenResponse is null ||
            tokenResponse.RootElement.ValueKind != JsonValueKind.Object ||
            !tokenResponse.RootElement.TryGetProperty("scope", out var scopeElement) ||
            scopeElement.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        return scopeElement.GetString();
    }

    private static async Task AuditSignInAsync(TicketReceivedContext context)
    {
        context.HttpContext.Response.Cookies.Delete(LocaleCookieName, new CookieOptions
        {
            Path = CallbackPath,
            SameSite = SameSiteMode.Lax,
            Secure = context.HttpContext.Request.Scheme == Uri.UriSchemeHttps
        });
        var ownerId = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!long.TryParse(ownerId, out var actorId))
        {
            context.Fail("The administrator identity is invalid.");
            return;
        }

        await context.HttpContext.RequestServices.GetRequiredService<IAdminAuditStore>()
            .AppendAsync(new AdminAuditEvent(
                Guid.NewGuid(),
                DateTimeOffset.UtcNow,
                actorId,
                "sign_in",
                "mfa_pending",
                null,
                null,
                null),
                context.HttpContext.RequestAborted);
    }

    private static async Task HandleRemoteFailureAsync(
        RemoteFailureContext context,
        AdminOptions adminOptions)
    {
        await context.HttpContext.RequestServices.GetRequiredService<IAdminAuditStore>()
            .AppendAsync(new AdminAuditEvent(
                Guid.NewGuid(),
                DateTimeOffset.UtcNow,
                null,
                "sign_in",
                "failed",
                null,
                null,
                null),
                context.HttpContext.RequestAborted);

        var locale = context.Request.Cookies.TryGetValue(LocaleCookieName, out var value) &&
            (value == "es" || value == "en")
            ? value
            : "es";
        context.Response.Cookies.Delete(LocaleCookieName, new CookieOptions
        {
            Path = CallbackPath,
            SameSite = SameSiteMode.Lax,
            Secure = context.HttpContext.Request.Scheme == Uri.UriSchemeHttps
        });
        context.Response.Redirect(
            $"{adminOptions.FrontendOrigin}/{locale}/admin/login?error=denied");
        context.HandleResponse();
    }
}
