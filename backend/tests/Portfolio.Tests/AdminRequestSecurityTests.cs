using System.Net;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;
using Portfolio.Api.Administration;
using Portfolio.Api.Security;
using Xunit;

namespace Portfolio.Tests;

public sealed class AdminRequestSecurityTests
{
    private const string FrontendOrigin = "http://127.0.0.1:3000";

    [Fact]
    public void OriginMustBeExactlyOneConfiguredOrigin()
    {
        Assert.True(AdminRequestSecurity.HasExactOrigin(new StringValues(FrontendOrigin), FrontendOrigin));
        Assert.False(AdminRequestSecurity.HasExactOrigin(StringValues.Empty, FrontendOrigin));
        Assert.False(AdminRequestSecurity.HasExactOrigin(
            new StringValues(["http://127.0.0.1:3000", "http://localhost:3000"]), FrontendOrigin));
        Assert.False(AdminRequestSecurity.HasExactOrigin(
            new StringValues("http://127.0.0.1:3000/"), FrontendOrigin));
    }

    [Fact]
    public async Task DisabledAdministrationReturnsOnlyASafeUnavailableCode()
    {
        await using var app = await StartTestApp(new AdminOptions());
        using var client = app.GetTestClient();

        using var response = await client.GetAsync("/api/admin/auth/github");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("admin_disabled", body.RootElement.GetProperty("code").GetString());
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task MutationsRequireBothTheExactOriginAndAntiforgeryToken()
    {
        await using var app = await StartTestApp(EnabledOptions());
        using var client = app.GetTestClient();
        var (token, cookie) = await GetAntiforgeryAsync(client);

        using var missingToken = CreateMutation(token: null, cookie, FrontendOrigin);
        using var missingTokenResponse = await client.SendAsync(missingToken);
        Assert.Equal(HttpStatusCode.Forbidden, missingTokenResponse.StatusCode);

        using var wrongOrigin = CreateMutation(token, cookie, "http://localhost:3000");
        using var wrongOriginResponse = await client.SendAsync(wrongOrigin);
        Assert.Equal(HttpStatusCode.Forbidden, wrongOriginResponse.StatusCode);
        using var wrongOriginBody = JsonDocument.Parse(await wrongOriginResponse.Content.ReadAsStringAsync());
        Assert.Equal("origin_rejected", wrongOriginBody.RootElement.GetProperty("code").GetString());

        using var valid = CreateMutation(token, cookie, FrontendOrigin);
        using var validResponse = await client.SendAsync(valid);
        Assert.Equal(HttpStatusCode.NoContent, validResponse.StatusCode);
    }

    [Fact]
    public async Task AnonymousAndOwnerRequestsHaveIndependentRateLimits()
    {
        await using var app = await StartTestApp(EnabledOptions());
        using var client = app.GetTestClient();

        for (var index = 0; index < 10; index++)
        {
            using var response = await client.GetAsync("/api/admin/auth/github");
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        }

        using var anonymousRejected = await client.GetAsync("/api/admin/auth/github");
        Assert.Equal(HttpStatusCode.TooManyRequests, anonymousRejected.StatusCode);

        for (var index = 0; index < 60; index++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/api/admin/operations/test");
            request.Headers.Add("X-Test-Owner", "123456");
            using var response = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        using var ownerRejectedRequest = new HttpRequestMessage(HttpMethod.Get, "/api/admin/operations/test");
        ownerRejectedRequest.Headers.Add("X-Test-Owner", "123456");
        using var ownerRejected = await client.SendAsync(ownerRejectedRequest);
        Assert.Equal(HttpStatusCode.TooManyRequests, ownerRejected.StatusCode);
    }

    [Fact]
    public async Task AdminUploadEnvelopeIsLargerWithoutIncreasingPublicReadLimit()
    {
        await using var app = await StartTestApp(EnabledOptions());
        using var client = app.GetTestClient();
        var (token, cookie) = await GetAntiforgeryAsync(client);

        using var allowedUpload = CreateUpload(
            token, cookie, FrontendOrigin, AdminRequestSecurity.MaximumUploadEnvelopeBytes - 1);
        using var allowedResponse = await client.SendAsync(allowedUpload);
        Assert.Equal(HttpStatusCode.NoContent, allowedResponse.StatusCode);

        using var oversizedUpload = CreateUpload(
            token, cookie, FrontendOrigin, AdminRequestSecurity.MaximumUploadEnvelopeBytes + 1);
        using var oversizedResponse = await client.SendAsync(oversizedUpload);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, oversizedResponse.StatusCode);

        using var oversizedPublicRead = new HttpRequestMessage(
            HttpMethod.Post,
            "/api/portfolio/projects/test")
        {
            Content = new ByteArrayContent(new byte[64 * 1024 + 1])
        };
        using var publicResponse = await client.SendAsync(oversizedPublicRead);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, publicResponse.StatusCode);
    }

    private static async Task<WebApplication> StartTestApp(AdminOptions options)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton(options);
        builder.Services.AddSingleton(options.GetAvailability());
        builder.AddPublicReadSecurity();
        builder.AddAdminRequestSecurity(options);
        var app = builder.Build();
        app.UseRouting();
        app.Use(async (context, next) =>
        {
            if (context.Request.Headers.TryGetValue("X-Test-Owner", out var owner))
            {
                context.User = new ClaimsPrincipal(new ClaimsIdentity(
                    [new Claim(ClaimTypes.NameIdentifier, owner.ToString())],
                    "test"));
            }

            await next(context);
        });
        app.UsePublicReadSecurity();
        app.UseAdminRequestSecurity(options, options.GetAvailability());
        app.MapGet("/api/admin/auth/github", () => Results.NoContent())
            .RequireRateLimiting(AdminRequestSecurity.AnonymousSignInRateLimitPolicy);
        app.MapGet("/api/admin/operations/test", () => Results.Ok())
            .RequireRateLimiting(AdminRequestSecurity.OwnerOperationRateLimitPolicy);
        app.MapGet("/api/admin/test/antiforgery", (HttpContext context, IAntiforgery antiforgery) =>
        {
            var tokens = antiforgery.GetAndStoreTokens(context);
            return Results.Json(new { token = tokens.RequestToken });
        });
        app.MapPost("/api/admin/test/mutation", () => Results.NoContent());
        app.MapPost("/api/admin/knowledge/documents", () => Results.NoContent());
        app.MapPost("/api/portfolio/projects/test", () => Results.NoContent());
        await app.StartAsync();
        return app;
    }

    private static AdminOptions EnabledOptions() => new()
    {
        Enabled = true,
        GitHub = new AdminGitHubOptions
        {
            ClientId = "synthetic-client",
            ClientSecret = "synthetic-secret",
            OwnerUserId = "123456",
            CallbackUrl = "http://127.0.0.1:5080/signin-github"
        },
        Mfa = new AdminMfaOptions
        {
            Secret = "JBSWY3DPEHPK3PXPJBSWY3DPEHPK3PXP",
            CredentialVersion = 1
        },
        FrontendOrigin = FrontendOrigin,
        DatabaseConnection = "Host=127.0.0.1;Database=portfolio_knowledge_clean;Username=knowledge_test_operator;Password=synthetic"
    };

    private static async Task<(string Token, string Cookie)> GetAntiforgeryAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/api/admin/test/antiforgery");
        response.EnsureSuccessStatusCode();
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var token = body.RootElement.GetProperty("token").GetString()
            ?? throw new InvalidOperationException("The test antiforgery token is missing.");
        var cookieHeader = Assert.Single(response.Headers.GetValues("Set-Cookie"));
        return (token, cookieHeader.Split(';', 2)[0]);
    }

    private static HttpRequestMessage CreateMutation(string? token, string cookie, string origin)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/admin/test/mutation")
        {
            Content = new ByteArrayContent([])
        };
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Cookie", cookie);
        if (token is not null)
        {
            request.Headers.Add(AdminRequestSecurity.AntiforgeryHeaderName, token);
        }

        return request;
    }

    private static HttpRequestMessage CreateUpload(
        string token,
        string cookie,
        string origin,
        int contentLength)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/admin/knowledge/documents")
        {
            Content = new ByteArrayContent(new byte[contentLength])
        };
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Cookie", cookie);
        request.Headers.Add(AdminRequestSecurity.AntiforgeryHeaderName, token);
        return request;
    }
}
