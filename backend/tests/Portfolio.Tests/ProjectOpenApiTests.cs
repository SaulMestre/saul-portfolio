using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Portfolio.Tests;

public sealed class ProjectOpenApiTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Theory]
    [InlineData("es")]
    [InlineData("en")]
    public async Task PublishedContractMatchesActualPublicResponses(string locale)
    {
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/api/portfolio/openapi.json");
        response.EnsureSuccessStatusCode();
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var document = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("3.1.0", document.GetProperty("openapi").GetString());

        var paths = document.GetProperty("paths");
        var listPath = "/api/portfolio/projects";
        var detailPath = listPath + "/{id}";
        Assert.Equal(new[] { listPath, detailPath },
            paths.EnumerateObject().Select(path => path.Name).ToArray());
        var components = document.GetProperty("components");
        var schemas = components.GetProperty("schemas");
        var languageParameter = components.GetProperty("parameters").GetProperty("Locale");
        Assert.Equal("locale", languageParameter.GetProperty("name").GetString());
        Assert.True(languageParameter.GetProperty("required").GetBoolean());
        Assert.Contains(locale, languageParameter.GetProperty("schema").GetProperty("enum")
            .EnumerateArray().Select(value => value.GetString()));

        var listOperation = paths.GetProperty(listPath).GetProperty("get");
        var detailOperation = paths.GetProperty(detailPath).GetProperty("get");
        AssertResponseSchema(listOperation, "ProjectListResult");
        AssertResponseSchema(detailOperation, "PublicProjectDetail");

        var list = await client.GetFromJsonAsync<JsonElement>($"{listPath}?locale={locale}");
        AssertShape(schemas.GetProperty("ProjectListResult"), list);
        Assert.Equal(locale, list.GetProperty("locale").GetString());
        var summary = Assert.Single(list.GetProperty("projects").EnumerateArray());
        AssertShape(schemas.GetProperty("PublicProjectSummary"), summary);

        var id = summary.GetProperty("id").GetString();
        var detail = await client.GetFromJsonAsync<JsonElement>($"{listPath}/{id}?locale={locale}");
        AssertShape(schemas.GetProperty("PublicProjectDetail"), detail);
        Assert.Equal(id, detail.GetProperty("id").GetString());

        using var invalid = await client.GetAsync($"{listPath}?locale=invalid");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.True(listOperation.GetProperty("responses").TryGetProperty("400", out _));
        using var missing = await client.GetAsync($"{listPath}/missing?locale={locale}");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.True(detailOperation.GetProperty("responses").TryGetProperty("404", out _));
    }

    [Fact]
    public async Task ContractUsesPublicReadHostRestrictions()
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/portfolio/openapi.json");
        request.Headers.Host = "unexpected.example";
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static void AssertResponseSchema(JsonElement operation, string name)
    {
        Assert.Equal($"#/components/schemas/{name}",
            operation.GetProperty("responses").GetProperty("200").GetProperty("content")
                .GetProperty("application/json").GetProperty("schema").GetProperty("$ref").GetString());
    }

    private static void AssertShape(JsonElement schema, JsonElement value)
    {
        var actual = value.EnumerateObject().Select(property => property.Name).Order().ToArray();
        var required = schema.GetProperty("required").EnumerateArray()
            .Select(property => property.GetString()).Order().ToArray();
        Assert.Equal(required, actual);
        Assert.Equal(actual, schema.GetProperty("properties").EnumerateObject()
            .Select(property => property.Name).Order().ToArray());
        Assert.False(schema.GetProperty("additionalProperties").GetBoolean());
    }
}
