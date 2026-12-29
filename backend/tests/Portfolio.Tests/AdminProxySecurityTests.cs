using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Portfolio.Api.Administration;
using Xunit;

namespace Portfolio.Tests;

public sealed class AdminProxySecurityTests
{
    [Fact]
    public async Task HostedPrivateRoutesRequireTheFixedProxyAndExternalOrigin()
    {
        var options = HostedOptions();
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        var app = builder.Build();
        app.UseAdminProxySecurity(options, options.GetAvailability());
        app.MapGet("/api/admin/auth/session", (HttpContext context) =>
            Results.Ok(new { origin = $"{context.Request.Scheme}://{context.Request.Host}" }));
        app.MapGet("/health", () => Results.NoContent());
        await app.StartAsync();
        await using var disposable = app;
        using var client = app.GetTestClient();

        using var direct = await client.GetAsync("/api/admin/auth/session");
        Assert.Equal(HttpStatusCode.Forbidden, direct.StatusCode);

        using var wrong = new HttpRequestMessage(HttpMethod.Get, "/api/admin/auth/session");
        wrong.Headers.Add(AdminProxySecurity.AuthenticationHeader, "x".PadLeft(32, 'x'));
        wrong.Headers.Add(AdminProxySecurity.ExternalOriginHeader, "https://portfolio.example");
        using var wrongResponse = await client.SendAsync(wrong);
        Assert.Equal(HttpStatusCode.Forbidden, wrongResponse.StatusCode);

        using var valid = new HttpRequestMessage(HttpMethod.Get, "/api/admin/auth/session");
        valid.Headers.Add(AdminProxySecurity.AuthenticationHeader, options.ProxySharedSecret);
        valid.Headers.Add(AdminProxySecurity.ExternalOriginHeader, options.FrontendOrigin);
        valid.Headers.Add("Forwarded", "host=attacker.example;proto=http");
        using var validResponse = await client.SendAsync(valid);
        Assert.Equal(HttpStatusCode.OK, validResponse.StatusCode);
        using var body = JsonDocument.Parse(await validResponse.Content.ReadAsStringAsync());
        Assert.Equal(options.FrontendOrigin, body.RootElement.GetProperty("origin").GetString());

        using var health = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.NoContent, health.StatusCode);
    }

    private static AdminOptions HostedOptions() => new()
    {
        Enabled = true,
        HostedMode = true,
        GitHub = new AdminGitHubOptions
        {
            ClientId = "synthetic-client",
            ClientSecret = "synthetic-secret",
            OwnerUserId = "123456",
            CallbackUrl = "https://portfolio.example/signin-github"
        },
        Mfa = new AdminMfaOptions
        {
            Secret = "JBSWY3DPEHPK3PXPJBSWY3DPEHPK3PXP",
            CredentialVersion = 1
        },
        FrontendOrigin = "https://portfolio.example",
        ProxySharedSecret = "synthetic-proxy-secret-32-characters",
        DatabaseConnection = "Host=127.0.0.1;Database=portfolio_test;Username=test;Password=test"
    };
}
