using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Portfolio.Tests;

public sealed class PublicReadSecurityTests
{
    [Theory]
    [InlineData("/mcp")]
    [InlineData("/api/portfolio/projects?locale=en")]
    public async Task RejectsUnexpectedHostAndOrigin(string path)
    {
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        using var host = new HttpRequestMessage(HttpMethod.Get, path);
        host.Headers.Host = "unexpected.example";
        using var hostResponse = await client.SendAsync(host);
        Assert.Equal(HttpStatusCode.BadRequest, hostResponse.StatusCode);

        using var origin = new HttpRequestMessage(HttpMethod.Get, path);
        origin.Headers.TryAddWithoutValidation("Origin", "https://unexpected.example");
        using var originResponse = await client.SendAsync(origin);
        Assert.Equal(HttpStatusCode.Forbidden, originResponse.StatusCode);
    }

    [Fact]
    public async Task AcceptsConfiguredHostAndOrigin()
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("PublicPortfolio:AllowedHosts:0", "portfolio.example");
            builder.UseSetting("PublicPortfolio:AllowedOrigins:0", "https://assistant.example");
        });
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/portfolio/projects?locale=en");
        request.Headers.Host = "portfolio.example";
        request.Headers.TryAddWithoutValidation("Origin", "https://assistant.example");
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task OnlyConfiguredOriginsCanPreflightMcpRequests()
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.UseSetting("PublicPortfolio:AllowedOrigins:0", "http://localhost:8080"));
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Options, "/mcp");
        request.Headers.TryAddWithoutValidation("Origin", "http://localhost:8080");
        request.Headers.TryAddWithoutValidation("Access-Control-Request-Method", "POST");
        request.Headers.TryAddWithoutValidation("Access-Control-Request-Headers", "content-type,mcp-protocol-version");
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("http://localhost:8080", Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
        Assert.False(response.Headers.Contains("Access-Control-Allow-Credentials"));

        using var rejected = new HttpRequestMessage(HttpMethod.Options, "/mcp");
        rejected.Headers.TryAddWithoutValidation("Origin", "https://unexpected.example");
        rejected.Headers.TryAddWithoutValidation("Access-Control-Request-Method", "POST");
        using var rejectedResponse = await client.SendAsync(rejected);
        Assert.Equal(HttpStatusCode.Forbidden, rejectedResponse.StatusCode);
        Assert.False(rejectedResponse.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task RejectsOversizedRequestBeforeMcpProcessing()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        using var content = new ByteArrayContent(new byte[65537]);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        using var response = await client.PostAsync("/mcp", content);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    [Fact]
    public async Task PublicReadBudgetIsSharedAcrossTransportsAndDoesNotBlockHealth()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        for (var index = 0; index < 60; index++)
        {
            using var response = await client.GetAsync("/api/portfolio/projects?locale=en");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        using var rejected = await client.GetAsync("/api/portfolio/projects?locale=en");
        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        using var mcp = await client.PostAsync("/mcp", new StringContent("{}"));
        Assert.Equal(HttpStatusCode.TooManyRequests, mcp.StatusCode);
        using var health = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
    }
}
