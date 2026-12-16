using System.Security.Cryptography;
using System.Text;
using Portfolio.Application.Ai;

namespace Portfolio.Tests.Ai;

/// <summary>Test-only provider. It must never be referenced by production assemblies.</summary>
public sealed class DeterministicLanguageModelProvider : ILanguageModelProvider
{
    private int _calls;

    public int Calls => Volatile.Read(ref _calls);

    public LanguageModelRequest? LastRequest { get; private set; }

    public Func<LanguageModelRequest, CancellationToken, Task<LanguageModelResult>>? Behavior { get; init; }

    public Task<LanguageModelResult> GenerateAsync(LanguageModelRequest request, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _calls);
        LastRequest = request;
        if (Behavior is not null)
        {
            return Behavior(request, cancellationToken);
        }

        var first = request.Evidence[0];
        return Task.FromResult(LanguageModelResult.Success(
            AssistantAnswerKind.Supported, $"Synthetic answer based on {first.Title}.", [first.Id], new AiUsage(10, 5)));
    }
}

public sealed class DeterministicLanguageModelProviderFactory(DeterministicLanguageModelProvider? provider = null)
    : ILanguageModelProviderFactory
{
    public const string Id = "deterministic-test";

    public string ProviderId => Id;

    public ILanguageModelProvider Create(LanguageModelOptions options) =>
        provider ?? new DeterministicLanguageModelProvider();
}

public sealed class DeterministicEmbeddingProvider(EmbeddingModelDescriptor model, int maximumBatchSize = 16)
    : IEmbeddingProvider
{
    public EmbeddingModelDescriptor Model { get; } = model;

    public int MaximumBatchSize { get; } = maximumBatchSize;

    public Task<EmbeddingResult> EmbedAsync(EmbeddingRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var vectors = request.Inputs.Select(input => Vectorize(input, Model.Dimensions)).ToArray();
        return Task.FromResult(EmbeddingResult.Success(Model, vectors, new AiUsage(request.Inputs.Count, 0)));
    }

    private static float[] Vectorize(string input, int dimensions)
    {
        var vector = new float[dimensions];
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        for (var index = 0; index < dimensions; index++)
        {
            vector[index] = hash[index % hash.Length] / 255f + 0.001f;
        }

        return vector;
    }
}

public sealed class DeterministicEmbeddingProviderFactory : IEmbeddingProviderFactory
{
    public const string Id = "deterministic-test";

    public string ProviderId => Id;

    public IEmbeddingProvider Create(EmbeddingOptions options) =>
        new DeterministicEmbeddingProvider(
            new EmbeddingModelDescriptor(options.Model, options.ModelVersion, options.Dimensions),
            options.MaximumBatchSize);
}
