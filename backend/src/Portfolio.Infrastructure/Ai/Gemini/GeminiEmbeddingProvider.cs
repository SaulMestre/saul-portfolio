using System.Text.Json;
using Portfolio.Application.Ai;

namespace Portfolio.Infrastructure.Ai.Gemini;

public sealed class GeminiEmbeddingProvider(GeminiTransport transport, EmbeddingOptions options) : IEmbeddingProvider
{
    public EmbeddingModelDescriptor Model { get; } = new(
        $"gemini/{options.Model}", options.ModelVersion, options.Dimensions);
    public int MaximumBatchSize => Math.Min(options.MaximumBatchSize, 100);

    public async Task<EmbeddingResult> EmbedAsync(EmbeddingRequest request, CancellationToken cancellationToken)
    {
        var taskType = request.Purpose == EmbeddingPurpose.Document ? "RETRIEVAL_DOCUMENT" : "RETRIEVAL_QUERY";
        using var result = await transport.PostAsync(options.Model, "batchEmbedContents", new
        {
            requests = request.Inputs.Select(input => new
            {
                model = $"models/{options.Model}",
                content = GeminiTransport.Content(input),
                taskType,
                outputDimensionality = options.Dimensions
            }).ToArray()
        }, options.TimeoutSeconds, cancellationToken);

        try
        {
            var vectors = result.RootElement.GetProperty("embeddings").EnumerateArray()
                .Select(item => (IReadOnlyList<float>)item.GetProperty("values").EnumerateArray()
                    .Select(value => value.GetSingle()).ToArray()).ToArray();
            if (vectors.Length != request.Inputs.Count || vectors.Any(vector =>
                vector.Count != Model.Dimensions || vector.Any(value => !float.IsFinite(value))))
            {
                return EmbeddingResult.Failed(AiProviderFailureKind.InvalidResponse);
            }

            return EmbeddingResult.Success(Model, vectors, AiUsage.None);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or
            KeyNotFoundException or FormatException)
        {
            return EmbeddingResult.Failed(AiProviderFailureKind.InvalidResponse);
        }
    }
}
