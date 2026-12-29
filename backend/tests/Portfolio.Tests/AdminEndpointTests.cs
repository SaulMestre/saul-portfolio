using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OAuth;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Portfolio.Api.Administration;
using Portfolio.Api.Security;
using Portfolio.Application.Administration;
using Xunit;

namespace Portfolio.Tests;

public sealed class AdminEndpointTests
{
    [Fact]
    public async Task LoginChallengeUsesReadUserPkceStateAndDisablesSignup()
    {
        await using var app = await StartTestApp();
        using var client = CreateClient(app);

        using var response = await client.GetAsync("/api/admin/auth/github?locale=en");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = Assert.IsType<Uri>(response.Headers.Location);
        var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(location.Query);
        Assert.Equal("https://github.com/login/oauth/authorize", location.GetLeftPart(UriPartial.Path));
        Assert.Equal("read:user", query["scope"].ToString());
        Assert.Equal("false", query["allow_signup"].ToString());
        Assert.False(string.IsNullOrWhiteSpace(query["state"].ToString()));
        Assert.Equal("S256", query["code_challenge_method"].ToString());
        Assert.False(string.IsNullOrWhiteSpace(query["code_challenge"].ToString()));
    }

    [Theory]
    [InlineData("attacker.example")]
    [InlineData("127.0.0.1:5081")]
    public async Task LoginChallengeRejectsAnUnconfiguredOrigin(string host)
    {
        await using var app = await StartTestApp();
        using var client = CreateClient(app);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/admin/auth/github?locale=es");
        request.Headers.Host = host;

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("invalid_request", body.RootElement.GetProperty("code").GetString());
    }

    [Theory]
    [InlineData("attacker.example")]
    [InlineData("127.0.0.1:5081")]
    public async Task OAuthCallbackRejectsAnUnconfiguredOrigin(string host)
    {
        await using var app = await StartTestApp();
        using var client = CreateClient(app);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/signin-github?code=synthetic-code&state=tampered");
        request.Headers.Host = host;

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie"));
    }

    [Theory]
    [InlineData("https://portfolio.example", "es")]
    [InlineData("https://portfolio.example:8443", "en")]
    public async Task HostedOAuthAndMfaUseTheConfiguredPublicCallback(string origin, string locale)
    {
        var provider = new FakeGitHubHandler(revokeSuccessfully: true);
        using var providerClient = new HttpClient(provider, disposeHandler: false);
        await using var app = await StartTestApp(providerClient, hostedOrigin: origin);
        using var client = CreateClient(app);
        var options = app.Services.GetRequiredService<AdminOptions>();
        client.DefaultRequestHeaders.Add(AdminProxySecurity.AuthenticationHeader, options.ProxySharedSecret);
        client.DefaultRequestHeaders.Add(AdminProxySecurity.ExternalOriginHeader, origin);

        using var challenge = await client.GetAsync($"/api/admin/auth/github?locale={locale}");

        Assert.Equal(HttpStatusCode.Redirect, challenge.StatusCode);
        var authorizationUrl = Assert.IsType<Uri>(challenge.Headers.Location);
        Assert.Equal("https://github.com/login/oauth/authorize", authorizationUrl.GetLeftPart(UriPartial.Path));
        var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(authorizationUrl.Query);
        Assert.Equal($"{origin}/signin-github", query["redirect_uri"].ToString());
        Assert.Equal("S256", query["code_challenge_method"].ToString());
        Assert.False(string.IsNullOrWhiteSpace(query["state"].ToString()));
        Assert.Contains(
            challenge.Headers.GetValues("Set-Cookie"),
            value => value.StartsWith(".AspNetCore.Correlation.", StringComparison.Ordinal) &&
                value.Contains("; secure", StringComparison.OrdinalIgnoreCase));

        using var callback = new HttpRequestMessage(
            HttpMethod.Get,
            $"/signin-github?code=synthetic-code&state={Uri.EscapeDataString(query["state"].ToString())}");
        callback.Headers.Add("Cookie", GetOAuthCookies(challenge));
        using var response = await client.SendAsync(callback);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal($"{origin}/{locale}/admin/mfa", response.Headers.Location?.ToString());
        Assert.Equal($"{origin}/signin-github", provider.RedirectUri);
        Assert.False(string.IsNullOrWhiteSpace(provider.CodeVerifier));
        Assert.True(provider.RevocationAttempted);
        Assert.Empty(app.Services.GetRequiredService<FakeAdminTicketStore>().SessionKeys);
        Assert.Contains(
            response.Headers.GetValues("Set-Cookie"),
            value => value.StartsWith("portfolio.admin.mfa=", StringComparison.Ordinal) &&
                value.Contains("; secure", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(
            response.Headers.GetValues("Set-Cookie"),
            value => value.StartsWith("portfolio.admin.session=", StringComparison.Ordinal));

        var pendingCookie = GetCookie(response, "portfolio.admin.mfa");
        using var mfaChallenge = new HttpRequestMessage(HttpMethod.Get, "/api/admin/auth/mfa/challenge");
        mfaChallenge.Headers.Add("Cookie", pendingCookie);
        using var mfaChallengeResponse = await client.SendAsync(mfaChallenge);
        Assert.Equal(HttpStatusCode.OK, mfaChallengeResponse.StatusCode);
        using var mfaBody = JsonDocument.Parse(await mfaChallengeResponse.Content.ReadAsStringAsync());
        var requestToken = mfaBody.RootElement.GetProperty("requestToken").GetString();
        var antiforgeryCookie = GetCookieByPrefix(mfaChallengeResponse, ".AspNetCore.Antiforgery");
        var code = new OtpNet.Totp(OtpNet.Base32Encoding.ToBytes(SyntheticMfaOptions().Secret!))
            .ComputeTotp(DateTime.UtcNow);
        using var verify = new HttpRequestMessage(HttpMethod.Post, "/api/admin/auth/mfa/verify")
        {
            Content = JsonContent.Create(new { code })
        };
        verify.Headers.Add("Cookie", $"{pendingCookie}; {antiforgeryCookie}");
        verify.Headers.Add("Origin", origin);
        verify.Headers.Add(AdminRequestSecurity.AntiforgeryHeaderName, requestToken);
        using var verified = await client.SendAsync(verify);

        Assert.Equal(HttpStatusCode.NoContent, verified.StatusCode);
        Assert.Single(app.Services.GetRequiredService<FakeAdminTicketStore>().SessionKeys);
        using var session = new HttpRequestMessage(HttpMethod.Get, "/api/admin/auth/session");
        session.Headers.Add("Cookie", GetCookie(verified, "portfolio.admin.session"));
        using var sessionResponse = await client.SendAsync(session);
        Assert.Equal(HttpStatusCode.OK, sessionResponse.StatusCode);
    }

    [Fact]
    public async Task TamperedOAuthStateFailsAndDoesNotIssueAnAdministratorCookie()
    {
        await using var app = await StartTestApp();
        using var client = CreateClient(app);
        using var response = await client.GetAsync("/signin-github?code=synthetic-code&state=tampered");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(
            "http://127.0.0.1:3000/es/admin/login?error=denied",
            response.Headers.Location?.ToString());
        Assert.Contains("no-store", response.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(
            response.Headers.TryGetValues("Set-Cookie", out var cookies) ? cookies : [],
            value => value.StartsWith("portfolio.admin.session=", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("es")]
    [InlineData("en")]
    public async Task OAuthCallbackUsesThePkceVerifierAndRevokesTheTemporaryToken(string locale)
    {
        var provider = new FakeGitHubHandler(revokeSuccessfully: true);
        using var providerClient = new HttpClient(provider, disposeHandler: false);
        await using var app = await StartTestApp(providerClient);
        using var client = CreateClient(app);
        using var challenge = await client.GetAsync($"/api/admin/auth/github?locale={locale}");
        var authorizationUrl = Assert.IsType<Uri>(challenge.Headers.Location);
        var state = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(authorizationUrl.Query)["state"]
            .ToString();
        var correlationCookie = GetOAuthCookies(challenge);

        using var callback = new HttpRequestMessage(
            HttpMethod.Get,
            $"/signin-github?code=synthetic-code&state={Uri.EscapeDataString(state)}");
        callback.Headers.Add("Cookie", correlationCookie);
        using var response = await client.SendAsync(callback);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal($"http://127.0.0.1:3000/{locale}/admin/mfa", response.Headers.Location?.ToString());
        Assert.False(string.IsNullOrWhiteSpace(provider.CodeVerifier));
        Assert.True(provider.RevocationAttempted);
        Assert.Empty(app.Services.GetRequiredService<FakeAdminTicketStore>().SessionKeys);
        Assert.Contains(
            response.Headers.GetValues("Set-Cookie"),
            value => value.StartsWith("portfolio.admin.mfa=", StringComparison.Ordinal));
        Assert.DoesNotContain(
            response.Headers.GetValues("Set-Cookie"),
            value => value.StartsWith("portfolio.admin.session=", StringComparison.Ordinal));
    }

    [Fact]
    public async Task OAuthCallbackDoesNotIssueASessionWhenTokenRevocationFails()
    {
        var provider = new FakeGitHubHandler(revokeSuccessfully: false);
        using var providerClient = new HttpClient(provider, disposeHandler: false);
        await using var app = await StartTestApp(providerClient);
        using var client = CreateClient(app);
        using var challenge = await client.GetAsync("/api/admin/auth/github?locale=en");
        var authorizationUrl = Assert.IsType<Uri>(challenge.Headers.Location);
        var state = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(authorizationUrl.Query)["state"]
            .ToString();
        var correlationCookie = GetOAuthCookies(challenge);

        using var callback = new HttpRequestMessage(
            HttpMethod.Get,
            $"/signin-github?code=synthetic-code&state={Uri.EscapeDataString(state)}");
        callback.Headers.Add("Cookie", correlationCookie);
        using var response = await client.SendAsync(callback);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(
            "http://127.0.0.1:3000/en/admin/login?error=denied",
            response.Headers.Location?.ToString());
        Assert.Empty(app.Services.GetRequiredService<FakeAdminTicketStore>().SessionKeys);
        Assert.True(provider.RevocationAttempted);
        Assert.DoesNotContain(
            response.Headers.TryGetValues("Set-Cookie", out var cookies) ? cookies : [],
            value => value.StartsWith("portfolio.admin.session=", StringComparison.Ordinal));
    }

    [Fact]
    public async Task OAuthCallbackFailsClosedWhenTheProviderRejectsThePkceVerifier()
    {
        var provider = new FakeGitHubHandler(revokeSuccessfully: true, rejectPkceVerifier: true);
        using var providerClient = new HttpClient(provider, disposeHandler: false);
        await using var app = await StartTestApp(providerClient);
        using var client = CreateClient(app);
        using var challenge = await client.GetAsync("/api/admin/auth/github?locale=es");
        var authorizationUrl = Assert.IsType<Uri>(challenge.Headers.Location);
        var state = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(authorizationUrl.Query)["state"]
            .ToString();
        using var callback = new HttpRequestMessage(
            HttpMethod.Get,
            $"/signin-github?code=synthetic-code&state={Uri.EscapeDataString(state)}");
        callback.Headers.Add("Cookie", GetOAuthCookies(challenge));

        using var response = await client.SendAsync(callback);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(
            "http://127.0.0.1:3000/es/admin/login?error=denied",
            response.Headers.Location?.ToString());
        Assert.False(string.IsNullOrWhiteSpace(provider.CodeVerifier));
        Assert.Empty(app.Services.GetRequiredService<FakeAdminTicketStore>().SessionKeys);
    }

    [Fact]
    public async Task PendingGitHubIdentityRequiresFreshMfaBeforeAFullSessionIsIssued()
    {
        var provider = new FakeGitHubHandler(revokeSuccessfully: true);
        using var providerClient = new HttpClient(provider, disposeHandler: false);
        await using var app = await StartTestApp(providerClient);
        using var client = CreateClient(app);
        using var challenge = await client.GetAsync("/api/admin/auth/github?locale=en");
        var authorizationUrl = Assert.IsType<Uri>(challenge.Headers.Location);
        var state = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(authorizationUrl.Query)["state"]
            .ToString();
        using var callback = new HttpRequestMessage(
            HttpMethod.Get,
            $"/signin-github?code=synthetic-code&state={Uri.EscapeDataString(state)}");
        callback.Headers.Add("Cookie", GetOAuthCookies(challenge));
        using var callbackResponse = await client.SendAsync(callback);
        var pendingCookie = GetCookie(callbackResponse, "portfolio.admin.mfa");

        await AssertProtectedRoutesDeniedAsync(client, pendingCookie, HttpStatusCode.Unauthorized);

        using var challengeRequest = new HttpRequestMessage(
            HttpMethod.Get,
            "/api/admin/auth/mfa/challenge");
        challengeRequest.Headers.Add("Cookie", pendingCookie);
        using var challengeResponse = await client.SendAsync(challengeRequest);
        challengeResponse.EnsureSuccessStatusCode();
        using var challengeBody = JsonDocument.Parse(await challengeResponse.Content.ReadAsStringAsync());
        var requestToken = challengeBody.RootElement.GetProperty("requestToken").GetString();
        var antiforgeryCookie = GetCookieByPrefix(challengeResponse, ".AspNetCore.Antiforgery");
        var code = new OtpNet.Totp(OtpNet.Base32Encoding.ToBytes(SyntheticMfaOptions().Secret!))
            .ComputeTotp(DateTime.UtcNow);
        using var verify = new HttpRequestMessage(HttpMethod.Post, "/api/admin/auth/mfa/verify")
        {
            Content = JsonContent.Create(new { code })
        };
        verify.Headers.Add("Cookie", $"{pendingCookie}; {antiforgeryCookie}");
        verify.Headers.Add("Origin", "http://127.0.0.1:3000");
        verify.Headers.Add(AdminRequestSecurity.AntiforgeryHeaderName, requestToken);

        using var verified = await client.SendAsync(verify);

        Assert.Equal(HttpStatusCode.NoContent, verified.StatusCode);
        Assert.Contains(
            verified.Headers.GetValues("Set-Cookie"),
            value => value.StartsWith("portfolio.admin.session=", StringComparison.Ordinal));
        Assert.Single(app.Services.GetRequiredService<FakeAdminTicketStore>().SessionKeys);
    }

    [Fact]
    public async Task AnonymousSessionRequestIsUnauthorizedAndNotCached()
    {
        await using var app = await StartTestApp();
        using var client = CreateClient(app);

        using var response = await client.GetAsync("/api/admin/auth/session");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains("no-store", response.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
        Assert.Equal("noindex, nofollow", response.Headers.GetValues("X-Robots-Tag").Single());
    }

    [Fact]
    public async Task NonOwnerCannotReadTheSessionEndpoint()
    {
        await using var app = await StartTestApp();
        using var client = CreateClient(app);
        using var signIn = await client.GetAsync("/test/sign-in/654321");
        var sessionCookie = GetCookie(signIn, "portfolio.admin.session");
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/admin/auth/session");
        request.Headers.Add("Cookie", sessionCookie);

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task LegacyGitHubOnlySessionCannotReadTheSessionEndpoint()
    {
        await using var app = await StartTestApp();
        using var client = CreateClient(app);
        using var signIn = await client.GetAsync("/test/sign-in-legacy");
        var sessionCookie = GetCookie(signIn, "portfolio.admin.session");
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/admin/auth/session");
        request.Headers.Add("Cookie", sessionCookie);

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        await AssertProtectedRoutesDeniedAsync(client, sessionCookie, HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task FullSessionCannotBeReusedAfterPersistedVersionAdvances()
    {
        await using var app = await StartTestApp();
        using var client = CreateClient(app);
        using var signIn = await client.GetAsync("/test/sign-in/123456");
        var sessionCookie = GetCookie(signIn, "portfolio.admin.session");
        using var before = new HttpRequestMessage(HttpMethod.Get, "/api/admin/auth/session");
        before.Headers.Add("Cookie", sessionCookie);
        using var accepted = await client.SendAsync(before);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);

        // Simulate a newer instance committing rotation, while this instance still has version 1.
        app.Services.GetRequiredService<FakeAdminMfaStore>().CurrentVersion = 2;
        using var after = new HttpRequestMessage(HttpMethod.Get, "/api/admin/auth/session");
        after.Headers.Add("Cookie", sessionCookie);
        using var rejected = await client.SendAsync(after);
        Assert.Equal(HttpStatusCode.Unauthorized, rejected.StatusCode);
        await AssertProtectedRoutesDeniedAsync(client, sessionCookie, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task OlderFullSessionTriggersDurableRotationButCannotAuthenticate()
    {
        await using var app = await StartTestApp(configuredVersion: 2);
        using var client = CreateClient(app);
        using var signIn = await client.GetAsync("/test/sign-in/123456");
        var sessionCookie = GetCookie(signIn, "portfolio.admin.session");
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/admin/auth/session");
        request.Headers.Add("Cookie", sessionCookie);

        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(2, app.Services.GetRequiredService<FakeAdminMfaStore>().CurrentVersion);
    }

    [Fact]
    public async Task SessionResponseContainsOnlySafeIdentityAndAntiforgeryData()
    {
        await using var app = await StartTestApp();
        using var client = CreateClient(app);
        using var signIn = await client.GetAsync("/test/sign-in/123456");
        var sessionCookie = GetCookie(signIn, "portfolio.admin.session");
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/admin/auth/session");
        request.Headers.Add("Cookie", sessionCookie);

        using var response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(
            new[] { "authenticated", "displayName", "requestToken" },
            body.RootElement.EnumerateObject()
                .Select(property => property.Name)
                .Order(StringComparer.Ordinal)
                .ToArray());
        Assert.True(body.RootElement.GetProperty("authenticated").GetBoolean());
        Assert.Equal("synthetic-owner", body.RootElement.GetProperty("displayName").GetString());
        Assert.False(string.IsNullOrWhiteSpace(body.RootElement.GetProperty("requestToken").GetString()));
        Assert.Contains("no-store", response.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task LogoutRemovesTheServerTicketAndRejectsCookieReplay()
    {
        await using var app = await StartTestApp();
        using var client = CreateClient(app);
        using var signIn = await client.GetAsync("/test/sign-in/123456");
        var sessionCookie = GetCookie(signIn, "portfolio.admin.session");
        using var sessionRequest = new HttpRequestMessage(HttpMethod.Get, "/api/admin/auth/session");
        sessionRequest.Headers.Add("Cookie", sessionCookie);
        using var session = await client.SendAsync(sessionRequest);
        using var sessionBody = JsonDocument.Parse(await session.Content.ReadAsStringAsync());
        var requestToken = sessionBody.RootElement.GetProperty("requestToken").GetString()
            ?? throw new InvalidOperationException("The test antiforgery token is missing.");
        var antiforgeryCookie = GetCookieByPrefix(session, ".AspNetCore.Antiforgery");

        using var missingToken = new HttpRequestMessage(HttpMethod.Post, "/api/admin/auth/logout");
        missingToken.Headers.Add("Cookie", $"{sessionCookie}; {antiforgeryCookie}");
        missingToken.Headers.Add("Origin", "http://127.0.0.1:3000");
        using var missingTokenResponse = await client.SendAsync(missingToken);
        Assert.Equal(HttpStatusCode.Forbidden, missingTokenResponse.StatusCode);
        using var missingTokenBody = JsonDocument.Parse(await missingTokenResponse.Content.ReadAsStringAsync());
        Assert.Equal("csrf_rejected", missingTokenBody.RootElement.GetProperty("code").GetString());

        using var wrongOrigin = new HttpRequestMessage(HttpMethod.Post, "/api/admin/auth/logout");
        wrongOrigin.Headers.Add("Cookie", $"{sessionCookie}; {antiforgeryCookie}");
        wrongOrigin.Headers.Add("Origin", "http://localhost:3000");
        wrongOrigin.Headers.Add(AdminRequestSecurity.AntiforgeryHeaderName, requestToken);
        using var wrongOriginResponse = await client.SendAsync(wrongOrigin);
        Assert.Equal(HttpStatusCode.Forbidden, wrongOriginResponse.StatusCode);
        using var wrongOriginBody = JsonDocument.Parse(await wrongOriginResponse.Content.ReadAsStringAsync());
        Assert.Equal("origin_rejected", wrongOriginBody.RootElement.GetProperty("code").GetString());

        using var validLogout = new HttpRequestMessage(HttpMethod.Post, "/api/admin/auth/logout");
        validLogout.Headers.Add("Cookie", $"{sessionCookie}; {antiforgeryCookie}");
        validLogout.Headers.Add("Origin", "http://127.0.0.1:3000");
        validLogout.Headers.Add(AdminRequestSecurity.AntiforgeryHeaderName, requestToken);
        using var validLogoutResponse = await client.SendAsync(validLogout);
        Assert.Equal(HttpStatusCode.NoContent, validLogoutResponse.StatusCode);

        using var replay = new HttpRequestMessage(HttpMethod.Get, "/api/admin/auth/session");
        replay.Headers.Add("Cookie", sessionCookie);
        using var replayResponse = await client.SendAsync(replay);
        Assert.Equal(HttpStatusCode.Unauthorized, replayResponse.StatusCode);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task ExpiredIdleOrAbsoluteSessionIsRejected(
        bool expireIdle,
        bool expireAbsolute)
    {
        await using var app = await StartTestApp();
        using var client = CreateClient(app);
        using var signIn = await client.GetAsync("/test/sign-in/123456");
        var sessionCookie = GetCookie(signIn, "portfolio.admin.session");
        app.Services.GetRequiredService<FakeAdminTicketStore>()
            .ExpireAll(expireIdle, expireAbsolute);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/admin/auth/session");
        request.Headers.Add("Cookie", sessionCookie);

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static async Task<WebApplication> StartTestApp(
        HttpClient? providerClient = null,
        int configuredVersion = 1,
        string? hostedOrigin = null)
    {
        var originalOptions = CreateAdminOptions();
        if (hostedOrigin is not null)
        {
            originalOptions = originalOptions with
            {
                HostedMode = true,
                FrontendOrigin = hostedOrigin,
                GitHub = originalOptions.GitHub with { CallbackUrl = $"{hostedOrigin}/signin-github" },
                ProxySharedSecret = "synthetic-proxy-secret-32-characters"
            };
        }

        var options = originalOptions with
        {
            Mfa = originalOptions.Mfa with { CredentialVersion = configuredVersion }
        };
        var availability = options.GetAvailability();
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton(options);
        builder.Services.AddSingleton(availability);
        builder.AddPublicReadSecurity();
        builder.AddAdminRequestSecurity(options);
        builder.AddAdminAuthentication(options, availability);
        builder.Services.RemoveAll<IAdminTicketStore>();
        builder.Services.AddSingleton<FakeAdminTicketStore>();
        builder.Services.AddSingleton<IAdminTicketStore>(
            services => services.GetRequiredService<FakeAdminTicketStore>());
        builder.Services.RemoveAll<IAdminAuditStore>();
        builder.Services.AddSingleton<FakeAdminAuditStore>();
        builder.Services.AddSingleton<IAdminAuditStore>(
            services => services.GetRequiredService<FakeAdminAuditStore>());
        builder.Services.RemoveAll<IAdminMfaStore>();
        builder.Services.AddSingleton<FakeAdminMfaStore>();
        builder.Services.AddSingleton<IAdminMfaStore>(services => services.GetRequiredService<FakeAdminMfaStore>());
        if (providerClient is not null)
        {
            builder.Services.PostConfigure<OAuthOptions>(
                AdminAuthentication.GitHubScheme,
                oauthOptions => oauthOptions.Backchannel = providerClient);
        }

        var app = builder.Build();
        app.UseRouting();
        app.UseAdminProxySecurity(options, availability);
        app.UseCallbackOriginValidation(options, availability);
        app.UseAuthentication();
        app.UseAdminCookieAuthentication(availability);
        app.UsePublicReadSecurity();
        app.UseAdminRequestSecurity(options, availability);
        app.UseAuthorization();
        app.MapAdminEndpoints(options);
        app.MapGet("/test/sign-in/{userId:long}", async (HttpContext context, long userId) =>
        {
            var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, userId.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                new Claim(ClaimTypes.Name, "synthetic-owner"),
                new Claim(AdminAuthentication.MfaVerifiedClaim, "true"),
                new Claim(AdminAuthentication.CredentialVersionClaim, "1")
            ], AdminAuthentication.CookieScheme));
            await context.SignInAsync(
                AdminAuthentication.CookieScheme,
                principal,
                new AuthenticationProperties { IssuedUtc = DateTimeOffset.UtcNow });
            return Results.NoContent();
        });
        app.MapGet("/test/sign-in-legacy", async (HttpContext context) =>
        {
            var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, "123456"),
                new Claim(ClaimTypes.Name, "synthetic-owner")
            ], AdminAuthentication.CookieScheme));
            await context.SignInAsync(
                AdminAuthentication.CookieScheme,
                principal,
                new AuthenticationProperties { IssuedUtc = DateTimeOffset.UtcNow });
            return Results.NoContent();
        });
        // Test-only token endpoint: exercise authorization after the request passes CSRF.
        app.MapGet("/api/admin/test/antiforgery", (HttpContext context, IAntiforgery antiforgery) =>
            Results.Ok(new { requestToken = antiforgery.GetAndStoreTokens(context).RequestToken }));
        await app.StartAsync();
        return app;
    }

    private static async Task AssertProtectedRoutesDeniedAsync(
        HttpClient client,
        string sessionCookie,
        HttpStatusCode expectedStatus)
    {
        using var tokenRequest = new HttpRequestMessage(HttpMethod.Get, "/api/admin/test/antiforgery");
        tokenRequest.Headers.Add("Cookie", sessionCookie);
        using var tokenResponse = await client.SendAsync(tokenRequest);
        tokenResponse.EnsureSuccessStatusCode();
        using var body = JsonDocument.Parse(await tokenResponse.Content.ReadAsStringAsync());
        var token = body.RootElement.GetProperty("requestToken").GetString();
        var antiforgeryCookie = GetCookieByPrefix(tokenResponse, ".AspNetCore.Antiforgery");
        var documentPath = $"/api/admin/knowledge/documents/{Guid.NewGuid()}";
        var revisionPath = $"{documentPath}/revisions/{Guid.NewGuid()}";
        (HttpMethod Method, string Path)[] routes =
        [
            (HttpMethod.Get, "/api/admin/auth/session"),
            (HttpMethod.Post, "/api/admin/auth/logout"),
            (HttpMethod.Get, "/api/admin/knowledge/documents"),
            (HttpMethod.Post, "/api/admin/knowledge/documents"),
            (HttpMethod.Get, revisionPath),
            (HttpMethod.Post, $"{revisionPath}/publish"),
            (HttpMethod.Post, $"{revisionPath}/reindex"),
            (HttpMethod.Post, $"{documentPath}/retract")
        ];

        foreach (var route in routes)
        {
            using var request = new HttpRequestMessage(route.Method, route.Path);
            request.Headers.Add("Cookie", $"{sessionCookie}; {antiforgeryCookie}");
            request.Headers.Add("Origin", "http://127.0.0.1:3000");
            request.Headers.Add(AdminRequestSecurity.AntiforgeryHeaderName, token);
            using var response = await client.SendAsync(request);
            Assert.Equal(expectedStatus, response.StatusCode);
            Assert.Contains("no-store", response.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
        }
    }

    private static HttpClient CreateClient(WebApplication app)
    {
        var client = app.GetTestClient();
        client.BaseAddress = new Uri("http://127.0.0.1:5080");
        return client;
    }

    private static AdminOptions CreateAdminOptions() => new()
    {
        Enabled = true,
        GitHub = new AdminGitHubOptions
        {
            ClientId = "synthetic-client",
            ClientSecret = "synthetic-secret",
            OwnerUserId = "123456",
            CallbackUrl = "http://127.0.0.1:5080/signin-github"
        },
        Mfa = SyntheticMfaOptions(),
        FrontendOrigin = "http://127.0.0.1:3000",
        DatabaseConnection = "Host=127.0.0.1;Database=portfolio_test;Username=test;Password=synthetic"
    };

    private static AdminMfaOptions SyntheticMfaOptions() => new()
    {
        Secret = "JBSWY3DPEHPK3PXPJBSWY3DPEHPK3PXP",
        CredentialVersion = 1
    };

    private static string GetCookie(HttpResponseMessage response, string name)
    {
        var cookie = Assert.Single(
            response.Headers.GetValues("Set-Cookie"),
            value => value.StartsWith($"{name}=", StringComparison.Ordinal));
        return cookie.Split(';', 2)[0];
    }

    private static string GetCookieByPrefix(HttpResponseMessage response, string prefix)
    {
        var cookie = Assert.Single(
            response.Headers.GetValues("Set-Cookie"),
            value => value.StartsWith(prefix, StringComparison.Ordinal));
        return cookie.Split(';', 2)[0];
    }

    private static string GetOAuthCookies(HttpResponseMessage response) =>
        string.Join("; ", response.Headers.GetValues("Set-Cookie")
            .Where(value =>
                value.StartsWith(".AspNetCore.Correlation.", StringComparison.Ordinal) ||
                value.StartsWith("portfolio.admin.oauth.locale=", StringComparison.Ordinal))
            .Select(value => value.Split(';', 2)[0]));

    private sealed class FakeGitHubHandler(
        bool revokeSuccessfully,
        bool rejectPkceVerifier = false) : HttpMessageHandler
    {
        public string? CodeVerifier { get; private set; }
        public string? RedirectUri { get; private set; }
        public bool RevocationAttempted { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            if (request.RequestUri?.AbsolutePath == "/login/oauth/access_token")
            {
                var form = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(
                    $"?{await request.Content!.ReadAsStringAsync(cancellationToken)}");
                CodeVerifier = form["code_verifier"].ToString();
                RedirectUri = form["redirect_uri"].ToString();
                if (rejectPkceVerifier)
                {
                    return new HttpResponseMessage(HttpStatusCode.BadRequest)
                    {
                        Content = new StringContent(
                            """{"error":"incorrect_verifier"}""",
                            System.Text.Encoding.UTF8,
                            "application/json")
                    };
                }

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        """{"access_token":"synthetic-access-token","scope":"read:user","token_type":"bearer"}""",
                        System.Text.Encoding.UTF8,
                        "application/json")
                };
            }

            if (request.RequestUri?.AbsolutePath == "/user")
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        """{"id":123456,"login":"synthetic-owner","two_factor_authentication":true}""",
                        System.Text.Encoding.UTF8,
                        "application/json")
                };
            }

            if (request.RequestUri?.AbsolutePath == "/applications/synthetic-client/token")
            {
                RevocationAttempted = true;
                return new HttpResponseMessage(
                    revokeSuccessfully ? HttpStatusCode.NoContent : HttpStatusCode.Unauthorized);
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }
    }

    private sealed class FakeAdminMfaStore : IAdminMfaStore
    {
        public int CurrentVersion { get; set; } = 1;

        public Task<bool> SynchronizeCredentialVersionAsync(
            long ownerGitHubId, int credentialVersion, DateTimeOffset now,
            CancellationToken cancellationToken)
        {
            if (credentialVersion < CurrentVersion)
            {
                return Task.FromResult(false);
            }

            CurrentVersion = credentialVersion;
            return Task.FromResult(true);
        }

        public Task CreateChallengeAsync(
            AdminMfaChallenge challenge,
            CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<AdminMfaAttemptResult> CompleteAttemptAsync(
            AdminMfaAttempt attempt,
            CancellationToken cancellationToken) => Task.FromResult(
                new AdminMfaAttemptResult(AdminMfaAttemptStatus.Succeeded));
    }

    private sealed class FakeAdminTicketStore : IAdminTicketStore
    {
        private readonly ConcurrentDictionary<string, AdminTicketSession> _sessions = new();
        public IEnumerable<string> SessionKeys => _sessions.Keys;

        public Task<AdminTicketSession?> GetAsync(
            string sessionKeyHash,
            DateTimeOffset now,
            CancellationToken cancellationToken)
        {
            _sessions.TryGetValue(sessionKeyHash, out var session);
            return Task.FromResult(session is not null &&
                session.IdleExpiresAt > now &&
                session.AbsoluteExpiresAt > now
                ? session
                : null);
        }

        public Task StoreAsync(AdminTicketSession session, CancellationToken cancellationToken)
        {
            if (!_sessions.TryAdd(session.SessionKeyHash, session))
            {
                throw new InvalidOperationException("The test session key was duplicated.");
            }

            return Task.CompletedTask;
        }

        public Task<bool> RenewAsync(
            string sessionKeyHash,
            byte[] ticket,
            DateTimeOffset lastActivityAt,
            DateTimeOffset idleExpiresAt,
            CancellationToken cancellationToken)
        {
            if (!_sessions.TryGetValue(sessionKeyHash, out var session) ||
                session.AbsoluteExpiresAt <= lastActivityAt)
            {
                return Task.FromResult(false);
            }

            _sessions[sessionKeyHash] = session with
            {
                Ticket = ticket,
                LastActivityAt = lastActivityAt,
                IdleExpiresAt = idleExpiresAt
            };
            return Task.FromResult(true);
        }

        public Task<bool> RemoveAsync(string sessionKeyHash, CancellationToken cancellationToken) =>
            Task.FromResult(_sessions.TryRemove(sessionKeyHash, out _));

        public Task<int> PruneExpiredAsync(
            DateTimeOffset now,
            int batchSize,
            CancellationToken cancellationToken)
        {
            var expired = _sessions.Where(pair =>
                pair.Value.IdleExpiresAt <= now || pair.Value.AbsoluteExpiresAt <= now)
                .Take(batchSize)
                .Select(pair => pair.Key)
                .ToArray();
            foreach (var key in expired)
            {
                _sessions.TryRemove(key, out _);
            }

            return Task.FromResult(expired.Length);
        }

        public void ExpireAll(bool expireIdle, bool expireAbsolute)
        {
            foreach (var (key, session) in _sessions)
            {
                _sessions[key] = session with
                {
                    IdleExpiresAt = expireIdle ? DateTimeOffset.UtcNow.AddSeconds(-1) : session.IdleExpiresAt,
                    AbsoluteExpiresAt = expireAbsolute
                        ? DateTimeOffset.UtcNow.AddSeconds(-1)
                        : session.AbsoluteExpiresAt
                };
            }
        }
    }

    private sealed class FakeAdminAuditStore : IAdminAuditStore
    {
        public Task AppendAsync(AdminAuditEvent auditEvent, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task<AdminAuditEvent?> FindByRequestAsync(
            long actorGitHubId,
            Guid requestId,
            CancellationToken cancellationToken) => Task.FromResult<AdminAuditEvent?>(null);
    }
}
