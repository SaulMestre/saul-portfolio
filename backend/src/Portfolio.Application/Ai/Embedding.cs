namespace Portfolio.Application.Ai;

public enum EmbeddingPurpose
{
    Document,
    Query
}

public enum EmbeddingCompatibilityStatus
{
    Compatible,
    ReindexRequired
}

public sealed record EmbeddingModelDescriptor
{
    public const int MaximumDimensions = 8192;

    public EmbeddingModelDescriptor(string modelId, string modelVersion, int dimensions)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(modelId);
        ArgumentException.ThrowIfNullOrWhiteSpace(modelVersion);
        ArgumentOutOfRangeException.ThrowIfLessThan(dimensions, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(dimensions, MaximumDimensions);
        ModelId = modelId;
        ModelVersion = modelVersion;
        Dimensions = dimensions;
    }

    public string ModelId { get; init; }

    public string ModelVersion { get; init; }

    public int Dimensions { get; init; }
}

public sealed record EmbeddedVector(EmbeddingModelDescriptor Model, IReadOnlyList<float> Values);

public sealed class IncompatibleEmbeddingException()
    : InvalidOperationException("Embeddings come from incompatible models; reindexing is required.");

public sealed record EmbeddingRequest(IReadOnlyList<string> Inputs, EmbeddingPurpose Purpose);

public sealed class EmbeddingResult
{
    private EmbeddingResult()
    {
    }

    public bool Succeeded => Failure is null;

    public AiProviderFailure? Failure { get; private init; }

    public IReadOnlyList<EmbeddedVector> Vectors { get; private init; } = [];

    public AiUsage Usage { get; private init; } = AiUsage.None;

    public EmbeddingModelDescriptor? Model { get; private init; }

    public static EmbeddingResult Success(
        EmbeddingModelDescriptor model, IReadOnlyList<IReadOnlyList<float>> vectors, AiUsage usage) =>
        new()
        {
            Model = model,
            Usage = usage,
            Vectors = vectors.Select(values => new EmbeddedVector(model, values)).ToArray()
        };

    public static EmbeddingResult Failed(AiProviderFailureKind kind) => Failed(new AiProviderFailure(kind));

    public static EmbeddingResult Failed(AiProviderFailure failure) => new() { Failure = failure };
}

public interface IEmbeddingProvider
{
    EmbeddingModelDescriptor Model { get; }

    int MaximumBatchSize { get; }

    Task<EmbeddingResult> EmbedAsync(EmbeddingRequest request, CancellationToken cancellationToken);
}

public interface IEmbeddingProviderFactory
{
    string ProviderId { get; }

    IEmbeddingProvider Create(EmbeddingOptions options);
}

public sealed record EmbeddingOptions
{
    public string Provider { get; init; } = string.Empty;

    public string Model { get; init; } = string.Empty;

    public string ModelVersion { get; init; } = string.Empty;

    public int Dimensions { get; init; }

    public string? Endpoint { get; init; }

    public int TimeoutSeconds { get; init; } = 20;

    public int MaximumBatchSize { get; init; } = 16;

    public IReadOnlyDictionary<string, string> Parameters { get; init; } = new Dictionary<string, string>();

    public bool IsComplete => !string.IsNullOrWhiteSpace(Provider) && !string.IsNullOrWhiteSpace(Model) &&
        !string.IsNullOrWhiteSpace(ModelVersion) &&
        Dimensions is >= 1 and <= EmbeddingModelDescriptor.MaximumDimensions &&
        TimeoutSeconds is >= 1 and <= LanguageModelOptions.MaximumTimeoutSeconds &&
        MaximumBatchSize is >= 1 and <= 2048;
}
