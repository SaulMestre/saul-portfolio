using System.Net;
using System.Text;
using System.Text.Json;
using Portfolio.Application.Ai;
using Portfolio.Infrastructure.Ai.Gemini;
using Xunit;

namespace Portfolio.Tests.Ai;

public sealed class GeminiProviderTests
{
    [Fact]
    public async Task GenerationMapsStructuredAnswerAndUsage()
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
        var provider = new GeminiLanguageModelProvider(transport, new LanguageModelOptions { Model = "synthetic" });

        var result = await provider.GenerateAsync(new LanguageModelRequest("system", "en", [], "question",
            [new LanguageModelEvidence(id, "approved", "content")]), default);

        Assert.True(result.Succeeded);
        Assert.Equal(id, Assert.Single(result.SourceIds));
        Assert.Equal(12, result.Usage.InputTokens);
        Assert.Contains("generateContent", handler.Path, StringComparison.Ordinal);
        Assert.Contains("systemInstruction", handler.Body, StringComparison.Ordinal);
        Assert.Contains("responseJsonSchema", handler.Body, StringComparison.Ordinal);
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
            Model = "synthetic", ModelVersion = "v1", Dimensions = 3
        });
        var result = await new EmbeddingGenerator(provider).EmbedAsync(["text"], purpose, default);

        Assert.True(result.Succeeded);
        Assert.Equal(3, Assert.Single(result.Vectors).Values.Count);
        Assert.Contains(task, handler.Body, StringComparison.Ordinal);
        Assert.Contains("batchEmbedContents", handler.Path, StringComparison.Ordinal);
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

    private sealed class StubHandler(string json, HttpStatusCode status = HttpStatusCode.OK) : HttpMessageHandler
    {
        public string Body { get; private set; } = "";
        public string Path { get; private set; } = "";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Path = request.RequestUri!.AbsolutePath;
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            Assert.Equal("synthetic", Assert.Single(request.Headers.GetValues("x-goog-api-key")));
            return new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        }
    }
}
