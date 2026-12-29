using System.Net;
using System.Text;
using System.Text.Json;
using Portfolio.Application.Ai;
using Portfolio.Infrastructure.Ai.Gemini;
using Xunit;

namespace Portfolio.Tests.Ai;

public sealed class GeminiProviderTests
{
    [Theory]
    [InlineData("synthetic")]
    [InlineData("gemini-3.5-flash-lite")]
    public async Task GenerationMapsStructuredAnswerAndUsage(string modelId)
    {
        var id = Guid.NewGuid();
        var answer = JsonSerializer.Serialize(new { outcome = "supported", answer = "Synthetic answer", sourceIds = new[] { id } });
        var response = JsonSerializer.Serialize(new
        {
            candidates = new[] { new { finishReason = "STOP", content = new { parts = new[] { new { text = answer } } } } },
            usageMetadata = new { promptTokenCount = 12, candidatesTokenCount = 3 }
        });
        var handler = new StubHandler(response);
        using var transport = new GeminiTransport(new HttpClient(handler), "synthetic");
        var provider = new GeminiLanguageModelProvider(transport, new LanguageModelOptions { Model = modelId });

        var result = await provider.GenerateAsync(new LanguageModelRequest("system", "en", [], "question",
            [new LanguageModelEvidence(id, "approved", "content")]), default);

        Assert.True(result.Succeeded);
        Assert.Equal(id, Assert.Single(result.SourceIds));
        Assert.Equal(12, result.Usage.InputTokens);
        Assert.Equal($"/v1beta/models/{modelId}:generateContent", handler.Path);
        Assert.Contains("systemInstruction", handler.Body, StringComparison.Ordinal);
        Assert.Contains("responseJsonSchema", handler.Body, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""[{"kind":"projectDetail","projectIds":["alpha"]}]""", 1)]
    [InlineData("""[{"kind":"projectDetail"},{"kind":"technologies","projectIds":["alpha"]}]""", 1)]
    [InlineData("""[{"kind":7,"projectIds":["alpha"]},"text"]""", 0)]
    [InlineData("""{"kind":"projectDetail"}""", 0)]
    [InlineData("null", 0)]
    public async Task MalformedPresentationProposalsNeverInvalidateTheAnswer(string proposals, int expected)
    {
        var id = Guid.NewGuid();
        var answer = $$"""{"outcome":"supported","answer":"Synthetic","sourceIds":["{{id}}"],"presentations":{{proposals}}}""";
        var handler = new StubHandler(JsonSerializer.Serialize(new
        {
            candidates = new[] { new { finishReason = "STOP", content = new { parts = new[] { new { text = answer } } } } }
        }));
        using var transport = new GeminiTransport(new HttpClient(handler), "synthetic");
        var provider = new GeminiLanguageModelProvider(transport, new LanguageModelOptions { Model = "synthetic" });
        var request = new LanguageModelRequest("system", "en", [], "question", [new LanguageModelEvidence(id, "a", "b")]);

        var result = await provider.GenerateAsync(
            request with { Projects = [new LanguageModelProject("alpha", "Alpha")] }, default);

        Assert.True(result.Succeeded);
        Assert.Equal(expected, result.Presentations.Count);
        Assert.Contains("\"maxItems\":2", handler.Body, StringComparison.Ordinal);
        await provider.GenerateAsync(request, default);
        Assert.DoesNotContain("maxItems", handler.Body, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(EmbeddingPurpose.Document, "RETRIEVAL_DOCUMENT")]
    [InlineData(EmbeddingPurpose.Query, "RETRIEVAL_QUERY")]
    public async Task EmbeddingsUseCorrectTaskAndDimensions(EmbeddingPurpose purpose, string task)
    {
        var handler = new StubHandler("""{"embeddings":[{"values":[0.1,0.2,0.3]}]}""");
        using var transport = new GeminiTransport(new HttpClient(handler), "synthetic");
        var provider = new GeminiEmbeddingProvider(transport, new EmbeddingOptions
        {
            Model = "synthetic-1.0", ModelVersion = "v1", Dimensions = 3
        });
        var result = await new EmbeddingGenerator(provider).EmbedAsync(["text"], purpose, default);

        Assert.True(result.Succeeded);
        Assert.Equal(3, Assert.Single(result.Vectors).Values.Count);
        Assert.Contains(task, handler.Body, StringComparison.Ordinal);
        Assert.Equal("/v1beta/models/synthetic-1.0:batchEmbedContents", handler.Path);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData(".gemini")]
    [InlineData("gemini.")]
    [InlineData("gemini..3")]
    [InlineData("models/gemini-3.5-flash-lite")]
    [InlineData("../other")]
    [InlineData("gemini\\other")]
    [InlineData("https://example.test/gemini")]
    [InlineData("gemini%2Fother")]
    [InlineData("gemini?query")]
    [InlineData("gemini#fragment")]
    [InlineData("gemini:other")]
    [InlineData("gemini model")]
    public async Task InvalidModelIdsFailBeforeAnyHttpRequest(string modelId)
    {
        var handler = new StubHandler("{}");
        using var transport = new GeminiTransport(new HttpClient(handler), "synthetic");

        var exception = await Assert.ThrowsAsync<AiProviderException>(() =>
            transport.PostAsync(modelId, "generateContent", new { }, 20, default));

        Assert.Equal(AiProviderFailureKind.Misconfigured, exception.Kind);
        Assert.Empty(handler.Path);
    }

    [Fact]
    public async Task ProviderErrorsAreTypedAndInvalidVectorsAreRejected()
    {
        using var denied = new GeminiTransport(new HttpClient(new StubHandler("{}", HttpStatusCode.TooManyRequests)), "synthetic");
        var model = new GeminiLanguageModelProvider(denied, new LanguageModelOptions { Model = "synthetic" });
        var result = await AiProviderGuard.GenerateAsync(model, new LanguageModelRequest("system", "en", [], "question", []), default);
        Assert.Equal(AiProviderFailureKind.RateLimited, result.Failure!.Kind);

        using var invalid = new GeminiTransport(new HttpClient(new StubHandler("""{"embeddings":[{"values":[0.1]}]}""")), "synthetic");
        var embedding = new GeminiEmbeddingProvider(invalid, new EmbeddingOptions
        {
            Model = "synthetic", ModelVersion = "v1", Dimensions = 3
        });
        var vectors = await embedding.EmbedAsync(new EmbeddingRequest(["text"], EmbeddingPurpose.Query), default);
        Assert.Equal(AiProviderFailureKind.InvalidResponse, vectors.Failure!.Kind);
    }

    [Theory]
    [InlineData(429, "30", AiProviderFailureKind.RateLimited, 30)]
    [InlineData(429, "9999", AiProviderFailureKind.RateLimited, 300)]
    [InlineData(429, "0", AiProviderFailureKind.RateLimited, 1)]
    [InlineData(429, "soon", AiProviderFailureKind.RateLimited, null)]
    [InlineData(429, null, AiProviderFailureKind.RateLimited, null)]
    [InlineData(503, "20", AiProviderFailureKind.Unavailable, 20)]
    [InlineData(500, null, AiProviderFailureKind.Unavailable, null)]
    [InlineData(504, "20", AiProviderFailureKind.Timeout, null)]
    [InlineData(401, "20", AiProviderFailureKind.Misconfigured, null)]
    [InlineData(404, null, AiProviderFailureKind.Misconfigured, null)]
    [InlineData(400, null, AiProviderFailureKind.InvalidRequest, null)]
    public async Task UpstreamFailuresAreCategorizedOnceWithoutTheirBody(
        int status, string? retryAfter, AiProviderFailureKind kind, int? wait)
    {
        var handler = new StubHandler("synthetic-secret-body", (HttpStatusCode)status, retryAfter);
        using var transport = new GeminiTransport(new HttpClient(handler), "synthetic");

        var exception = await Assert.ThrowsAsync<AiProviderException>(() =>
            transport.PostAsync("synthetic", "generateContent", new { }, 20, default));

        Assert.Equal(new AiProviderFailure(kind, status, wait), exception.Failure);
        Assert.DoesNotContain("synthetic-secret-body", exception.ToString(), StringComparison.Ordinal);
        Assert.Equal(1, handler.Calls);
    }

    private sealed class StubHandler(
        string json, HttpStatusCode status = HttpStatusCode.OK, string? retryAfter = null) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        public string Body { get; private set; } = "";
        public string Path { get; private set; } = "";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            var uri = request.RequestUri!;
            Assert.Equal("https", uri.Scheme);
            Assert.Equal("generativelanguage.googleapis.com", uri.Host);
            Path = uri.AbsolutePath;
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            Assert.Equal("synthetic", Assert.Single(request.Headers.GetValues("x-goog-api-key")));
            var response = new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
            if (retryAfter is not null)
            {
                response.Headers.TryAddWithoutValidation("Retry-After", retryAfter);
            }

            return response;
        }
    }
}
