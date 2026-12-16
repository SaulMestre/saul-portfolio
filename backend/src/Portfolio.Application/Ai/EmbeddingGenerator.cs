namespace Portfolio.Application.Ai;

public static class EmbeddingCompatibility
{
    public static EmbeddingCompatibilityStatus Evaluate(EmbeddingModelDescriptor stored, EmbeddingModelDescriptor query) =>
        string.Equals(stored.ModelId, query.ModelId, StringComparison.Ordinal) &&
        string.Equals(stored.ModelVersion, query.ModelVersion, StringComparison.Ordinal) &&
        stored.Dimensions == query.Dimensions
            ? EmbeddingCompatibilityStatus.Compatible
            : EmbeddingCompatibilityStatus.ReindexRequired;

    public static void EnsureComparable(EmbeddedVector stored, EmbeddedVector query)
    {
        if (Evaluate(stored.Model, query.Model) != EmbeddingCompatibilityStatus.Compatible ||
            stored.Values.Count != stored.Model.Dimensions || query.Values.Count != query.Model.Dimensions)
        {
            throw new IncompatibleEmbeddingException();
        }
    }

    public static float CosineSimilarity(EmbeddedVector stored, EmbeddedVector query)
    {
        EnsureComparable(stored, query);
        double dot = 0, storedNorm = 0, queryNorm = 0;
        for (var index = 0; index < stored.Values.Count; index++)
        {
            dot += stored.Values[index] * query.Values[index];
            storedNorm += stored.Values[index] * stored.Values[index];
            queryNorm += query.Values[index] * query.Values[index];
        }

        return storedNorm == 0 || queryNorm == 0 ? 0 : (float)(dot / Math.Sqrt(storedNorm * queryNorm));
    }
}

/// <summary>Validates and batches embedding requests independently of retrieval and answer generation.</summary>
public sealed class EmbeddingGenerator(IEmbeddingProvider provider)
{
    public const int MaximumInputLength = 8000;

    public EmbeddingModelDescriptor Model => provider.Model;

    public async Task<EmbeddingResult> EmbedAsync(
        IReadOnlyList<string> inputs,
        EmbeddingPurpose purpose,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (inputs.Count == 0 || inputs.Any(input => string.IsNullOrWhiteSpace(input) || input.Length > MaximumInputLength))
        {
            return EmbeddingResult.Failed(AiProviderFailureKind.InvalidRequest);
        }

        var batchSize = Math.Max(1, provider.MaximumBatchSize);
        var vectors = new List<IReadOnlyList<float>>(inputs.Count);
        var usage = AiUsage.None;
        for (var offset = 0; offset < inputs.Count; offset += batchSize)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var batch = inputs.Skip(offset).Take(batchSize).ToArray();
            var result = await AiProviderGuard.EmbedAsync(provider, new EmbeddingRequest(batch, purpose), cancellationToken);
            if (!result.Succeeded)
            {
                return result;
            }

            if (!IsValid(result, batch.Length))
            {
                return EmbeddingResult.Failed(AiProviderFailureKind.InvalidResponse);
            }

            vectors.AddRange(result.Vectors.Select(vector => vector.Values));
            usage = new AiUsage(usage.InputTokens + result.Usage.InputTokens, usage.OutputTokens + result.Usage.OutputTokens);
        }

        return EmbeddingResult.Success(provider.Model, vectors, usage);
    }

    private bool IsValid(EmbeddingResult result, int expectedCount) =>
        result.Vectors.Count == expectedCount &&
        result.Model is not null &&
        EmbeddingCompatibility.Evaluate(provider.Model, result.Model) == EmbeddingCompatibilityStatus.Compatible &&
        result.Vectors.All(vector => vector.Values.Count == provider.Model.Dimensions &&
            vector.Values.All(float.IsFinite));
}
