using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Portfolio.Api.Administration;
using Xunit;

namespace Portfolio.Tests;

public sealed class AdminAuthenticationTests
{
    private const long OwnerId = 123456;

    [Theory]
    [InlineData("https", "portfolio.example", "https://portfolio.example/signin-github", true)]
    [InlineData("https", "portfolio.example:443", "https://portfolio.example/signin-github", true)]
    [InlineData("https", "PORTFOLIO.EXAMPLE:443", "https://portfolio.example/signin-github", true)]
    [InlineData("https", "portfolio.example:8443", "https://portfolio.example:8443/signin-github", true)]
    [InlineData("http", "127.0.0.1:5080", "http://127.0.0.1:5080/signin-github", true)]
    [InlineData("http", "localhost:80", "http://localhost/signin-github", true)]
    [InlineData("http", "portfolio.example:443", "https://portfolio.example/signin-github", false)]
    [InlineData("https", "untrusted.example:443", "https://portfolio.example/signin-github", false)]
    [InlineData("https", "portfolio.example:444", "https://portfolio.example/signin-github", false)]
    [InlineData("https", "portfolio.example", "https://portfolio.example:8443/signin-github", false)]
    [InlineData("https", "portfolio.example:invalid", "https://portfolio.example/signin-github", false)]
    [InlineData("https", "untrusted@portfolio.example", "https://portfolio.example/signin-github", false)]
    public void OAuthOriginChecksTheSchemeHostAndEffectivePort(
        string scheme, string host, string callbackUrl, bool accepted)
    {
        var originalOptions = CreateAdminOptions();
        var options = originalOptions with
        {
            GitHub = originalOptions.GitHub with { CallbackUrl = callbackUrl }
        };
        var request = new DefaultHttpContext().Request;
        request.Scheme = scheme;
        request.Host = new HostString(host);

        Assert.Equal(accepted, AdminAuthentication.HasExpectedBackendOrigin(request, options));
    }

    [Fact]
    public void AcceptsOnlyConfiguredNumericOwnerWithExactReadUserScopeAndExplicitTwoFactor()
    {
        using var profile = JsonDocument.Parse("""
            {
              "id": 123456,
              "login": "portfolio-owner",
              "two_factor_authentication": true,
              "email": "must-not-be-retained@example.invalid"
            }
            """);

        var result = GitHubProfileValidator.Validate(profile.RootElement, OwnerId, "read:user");

        Assert.True(result.IsValid);
        Assert.Equal(OwnerId, result.Identity?.UserId);
        Assert.Equal("portfolio-owner", result.Identity?.Login);
    }

    [Theory]
    [InlineData(654321, "read:user", true, "owner_only")]
    [InlineData(123456, "user", true, "scope_rejected")]
    [InlineData(123456, "read:user user:email", true, "scope_rejected")]
    [InlineData(123456, null, true, "scope_rejected")]
    [InlineData(123456, "read:user", false, "two_factor_required")]
    public void RejectsWrongOwnerScopeOrTwoFactor(
        long userId,
        string? scope,
        bool twoFactorEnabled,
        string expectedCode)
    {
        using var profile = JsonDocument.Parse($$"""
            {
              "id": {{userId}},
              "login": "synthetic-owner",
              "two_factor_authentication": {{twoFactorEnabled.ToString().ToLowerInvariant()}}
            }
            """);

        var result = GitHubProfileValidator.Validate(profile.RootElement, OwnerId, scope);

        Assert.False(result.IsValid);
        Assert.Equal(expectedCode, result.ErrorCode);
        Assert.Null(result.Identity);
    }

    [Theory]
    [InlineData("""{"id":"123456","login":"owner","two_factor_authentication":true}""")]
    [InlineData("""{"id":123456,"login":"owner"}""")]
    [InlineData("""{"id":123456,"login":"","two_factor_authentication":true}""")]
    [InlineData("""{"id":0,"login":"owner","two_factor_authentication":true}""")]
    public void RejectsMalformedOrIncompleteProfile(string json)
    {
        using var profile = JsonDocument.Parse(json);

        var result = GitHubProfileValidator.Validate(profile.RootElement, OwnerId, "read:user");

        Assert.False(result.IsValid);
        Assert.Equal("profile_rejected", result.ErrorCode);
        Assert.Null(result.Identity);
    }

    [Fact]
    public void DoesNotAcceptNonBooleanTwoFactorValues()
    {
        using var profile = JsonDocument.Parse("""
            {"id":123456,"login":"owner","two_factor_authentication":"true"}
            """);

        var result = GitHubProfileValidator.Validate(profile.RootElement, OwnerId, "read:user");

        Assert.False(result.IsValid);
        Assert.Equal("profile_rejected", result.ErrorCode);
    }

    [Fact]
    public async Task ValidatesTheOwnerAndRevokesOnlyTheTemporaryOAuthToken()
    {
        var requests = new List<HttpRequestMessage>();
        using var client = new HttpClient(new RecordingHandler(request =>
        {
            requests.Add(CloneRequest(request));
            return request.Method == HttpMethod.Get
                ? JsonResponse("""{"id":123456,"login":"portfolio-owner","two_factor_authentication":true}""")
                : new HttpResponseMessage(HttpStatusCode.NoContent);
        }));

        var result = await new GitHubIdentityClient().VerifyAndRevokeAsync(
            client,
            "synthetic-token",
            "read:user",
            CreateAdminOptions(),
            CancellationToken.None);

        Assert.True(result.IsValid);
        Assert.Equal(OwnerId, result.Identity?.UserId);
        Assert.Collection(
            requests,
            profile =>
            {
                Assert.Equal(HttpMethod.Get, profile.Method);
                Assert.Equal("Bearer", profile.Headers.Authorization?.Scheme);
                Assert.Equal("synthetic-token", profile.Headers.Authorization?.Parameter);
                Assert.Equal("/user", profile.RequestUri?.AbsolutePath);
            },
            revoke =>
            {
                Assert.Equal(HttpMethod.Delete, revoke.Method);
                Assert.Equal("/applications/synthetic-client/token", revoke.RequestUri?.AbsolutePath);
                Assert.Equal("Basic", revoke.Headers.Authorization?.Scheme);
                Assert.Contains("synthetic-token", revoke.Content!.ReadAsStringAsync().GetAwaiter().GetResult());
            });
    }

    [Fact]
    public async Task DoesNotCreateIdentityWhenSingleTokenRevocationFails()
    {
        var requestCount = 0;
        using var client = new HttpClient(new RecordingHandler(request =>
        {
            requestCount++;
            return request.Method == HttpMethod.Get
                ? JsonResponse("""{"id":123456,"login":"portfolio-owner","two_factor_authentication":true}""")
                : new HttpResponseMessage(HttpStatusCode.Unauthorized);
        }));

        var result = await new GitHubIdentityClient().VerifyAndRevokeAsync(
            client,
            "synthetic-token",
            "read:user",
            CreateAdminOptions(),
            CancellationToken.None);

        Assert.False(result.IsValid);
        Assert.Equal("token_revocation_failed", result.ErrorCode);
        Assert.Null(result.Identity);
        Assert.Equal(2, requestCount);
    }

    [Fact]
    public async Task AttemptsTokenRevocationWhenTheProfileIsRejected()
    {
        var requestCount = 0;
        using var client = new HttpClient(new RecordingHandler(request =>
        {
            requestCount++;
            return request.Method == HttpMethod.Get
                ? new HttpResponseMessage(HttpStatusCode.Forbidden)
                : new HttpResponseMessage(HttpStatusCode.NoContent);
        }));

        var result = await new GitHubIdentityClient().VerifyAndRevokeAsync(
            client,
            "synthetic-token",
            "read:user",
            CreateAdminOptions(),
            CancellationToken.None);

        Assert.False(result.IsValid);
        Assert.Equal("profile_rejected", result.ErrorCode);
        Assert.Equal(2, requestCount);
    }

    private static AdminOptions CreateAdminOptions() => new()
    {
        GitHub = new AdminGitHubOptions
        {
            ClientId = "synthetic-client",
            ClientSecret = "synthetic-secret",
            OwnerUserId = "123456"
        }
    };

    private static HttpResponseMessage JsonResponse(string json) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json")
    };

    private static HttpRequestMessage CloneRequest(HttpRequestMessage request)
    {
        var clone = new HttpRequestMessage(request.Method, request.RequestUri);
        if (request.Headers.Authorization is not null)
        {
            clone.Headers.Authorization = request.Headers.Authorization;
        }

        if (request.Content is not null)
        {
            clone.Content = new StringContent(
                request.Content.ReadAsStringAsync().GetAwaiter().GetResult(),
                System.Text.Encoding.UTF8,
                "application/json");
        }

        return clone;
    }

    private sealed class RecordingHandler(Func<HttpRequestMessage, HttpResponseMessage> respond)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            Task.FromResult(respond(request));
    }
}
