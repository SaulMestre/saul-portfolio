using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Portfolio.Application.Projects;
using Xunit;

namespace Portfolio.Tests;

public sealed class ProjectEndpointTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Theory]
    [InlineData("es", "Portfolio profesional")]
    [InlineData("en", "Professional portfolio")]
    public async Task ListAndDetailsReturnTheSameApprovedContent(string locale, string title)
    {
        using var client = factory.CreateClient();
        var list = await client.GetFromJsonAsync<ProjectListResult>($"/api/portfolio/projects?locale={locale}");
        Assert.NotNull(list);
        var summary = Assert.Single(list.Projects);
        Assert.Equal(title, summary.Title);
        var detail = await client.GetFromJsonAsync<PublicProjectDetail>(
            $"/api/portfolio/projects/{summary.Id}?locale={locale}");
        Assert.NotNull(detail);
        Assert.Equal(summary.Title, detail.Title);
        Assert.Equal(summary.Summary, detail.Summary);
        Assert.Contains("React", detail.Technologies);
    }

    [Theory]
    [InlineData("/api/portfolio/projects")]
    [InlineData("/api/portfolio/projects?locale=fr")]
    [InlineData("/api/portfolio/projects/professional-portfolio?locale=fr")]
    [InlineData("/api/portfolio/projects/INVALID?locale=en")]
    public async Task InvalidInputReturnsBadRequest(string path)
    {
        using var client = factory.CreateClient();
        using var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task UnknownProjectReturnsNotFound()
    {
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/api/portfolio/projects/unknown?locale=en");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ConfiguredReaderFailureReturnsServiceUnavailable()
    {
        using var configured = factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
                services.AddSingleton<IPublishedProjectReader>(
                    new FailingPublishedProjectReader())));
        using var client = configured.CreateClient();

        using var response = await client.GetAsync("/api/portfolio/projects?locale=en");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    private sealed class FailingPublishedProjectReader : IPublishedProjectReader
    {
        public Task<IReadOnlyList<PublishedProject>> ListAsync(CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Synthetic published project read failure.");
    }
}
