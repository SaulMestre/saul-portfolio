using Portfolio.Application.Ai;
using Xunit;

namespace Portfolio.Tests.Ai;

public sealed class EmbeddingProviderTests
{
    private static readonly EmbeddingModelDescriptor Model = new("test-embed", "1", 4);

    [Fact]
    public void DescriptorsAreCompatibleOnlyWhenModelVersionAndDimensionsMatch()
    {
        Assert.Equal(EmbeddingCompatibilityStatus.Compatible, EmbeddingCompatibility.Evaluate(Model, Model with { }));
        Assert.Equal(EmbeddingCompatibilityStatus.ReindexRequired,
            EmbeddingCompatibility.Evaluate(Model, Model with { ModelId = "other" }));
        Assert.Equal(EmbeddingCompatibilityStatus.ReindexRequired,
            EmbeddingCompatibility.Evaluate(Model, Model with { ModelVersion = "2" }));
        Assert.Equal(EmbeddingCompatibilityStatus.ReindexRequired,
            EmbeddingCompatibility.Evaluate(Model, Model with { Dimensions = 8 }));
    }

    [Fact]
    public void ComparableVectorsRefuseToMixIncompatibleModels()
    {
        var stored = new EmbeddedVector(Model, new float[] { 1, 0, 0, 0 });
        var query = new EmbeddedVector(Model with { ModelVersion = "2" }, new float[] { 1, 0, 0, 0 });

        Assert.Throws<IncompatibleEmbeddingException>(() => EmbeddingCompatibility.EnsureComparable(stored, query));
        Assert.Equal(1f, EmbeddingCompatibility.CosineSimilarity(stored, stored with { }), 3);
    }

    [Fact]
    public async Task GeneratorSplitsInputsIntoProviderSizedBatchesAndPreservesOrder()
    {
        var provider = new RecordingProvider(Model, maximumBatchSize: 2);
        var generator = new EmbeddingGenerator(provider);

        var result = await generator.EmbedAsync(["a", "bb", "ccc", "dddd", "eeeee"], EmbeddingPurpose.Document, default);

        Assert.True(result.Succeeded);
        Assert.Equal([2, 2, 1], provider.BatchSizes);
        Assert.Equal([1f, 2f, 3f, 4f, 5f], result.Vectors.Select(vector => vector.Values[0]).ToArray());
        Assert.All(result.Vectors, vector => Assert.Equal(Model, vector.Model));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void DescriptorRejectsInvalidDimensions(int dimensions) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new EmbeddingModelDescriptor("m", "1", dimensions));

    [Fact]
    public async Task GeneratorRejectsInvalidInputsBeforeCallingTheProvider()
    {
        var provider = new RecordingProvider(Model, 2);
        var generator = new EmbeddingGenerator(provider);

        Assert.Equal(AiProviderFailureKind.InvalidRequest,
            (await generator.EmbedAsync([], EmbeddingPurpose.Query, default)).Failure!.Kind);
        Assert.Equal(AiProviderFailureKind.InvalidRequest,
            (await generator.EmbedAsync(["ok", " "], EmbeddingPurpose.Query, default)).Failure!.Kind);
        Assert.Empty(provider.BatchSizes);
    }

    [Theory]
    [InlineData("count")]
    [InlineData("dimensions")]
    [InlineData("nan")]
    [InlineData("model")]
    public async Task GeneratorTranslatesMalformedProviderOutputToInvalidResponse(string defect)
    {
        var provider = new RecordingProvider(Model, 4) { Defect = defect };
        var generator = new EmbeddingGenerator(provider);

        var result = await generator.EmbedAsync(["a", "b"], EmbeddingPurpose.Query, default);

        Assert.False(result.Succeeded);
        Assert.Equal(AiProviderFailureKind.InvalidResponse, result.Failure!.Kind);
    }

    [Fact]
    public async Task GeneratorTranslatesForeignExceptionsAndStopsAtFirstFailedBatch()
    {
        var provider = new RecordingProvider(Model, 1) { ThrowOnCall = 2 };
        var generator = new EmbeddingGenerator(provider);

        var result = await generator.EmbedAsync(["a", "b", "c"], EmbeddingPurpose.Document, default);

        Assert.Equal(AiProviderFailureKind.Unavailable, result.Failure!.Kind);
        Assert.Equal(2, provider.BatchSizes.Count);
    }

    [Fact]
    public async Task GeneratorHonorsCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var generator = new EmbeddingGenerator(new RecordingProvider(Model, 2));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => generator.EmbedAsync(["a"], EmbeddingPurpose.Query, cancellation.Token));
    }

    [Fact]
    public void EmbeddingSelectionIsIndependentFromLanguageModelSelection()
    {
        var selector = new AiProviderSelector(
            [], [new EmbeddingFactory("vec")]);
        var options = new EmbeddingOptions
        {
            Provider = "vec",
            Model = "test-embed",
            ModelVersion = "1",
            Dimensions = 4,
            TimeoutSeconds = 5,
            MaximumBatchSize = 8
        };

        Assert.NotNull(selector.SelectEmbedding(options));
        Assert.Null(selector.SelectLanguageModel(new LanguageModelOptions { Provider = "vec", Model = "m" }));
        Assert.Null(selector.SelectEmbedding(options with { Dimensions = 0 }));
        Assert.Null(selector.SelectEmbedding(options with { MaximumBatchSize = 0 }));
        Assert.Null(selector.SelectEmbedding(options with { ModelVersion = "" }));
    }

    private sealed class RecordingProvider(EmbeddingModelDescriptor model, int maximumBatchSize) : IEmbeddingProvider
    {
        public EmbeddingModelDescriptor Model { get; } = model;

        public int MaximumBatchSize { get; } = maximumBatchSize;

        public List<int> BatchSizes { get; } = [];

        public string? Defect { get; init; }

        public int ThrowOnCall { get; init; }

        public Task<EmbeddingResult> EmbedAsync(EmbeddingRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            BatchSizes.Add(request.Inputs.Count);
            if (ThrowOnCall == BatchSizes.Count)
            {
                throw new InvalidOperationException("vendor failure detail");
            }

            var vectors = request.Inputs
                .Select(input => new float[] { input.Length, 0, 0, 0 })
                .ToList();
            if (Defect == "count") { vectors.RemoveAt(0); }
            if (Defect == "dimensions") { vectors[0] = [1f]; }
            if (Defect == "nan") { vectors[0][1] = float.NaN; }
            var descriptor = Defect == "model" ? Model with { ModelVersion = "9" } : Model;
            return Task.FromResult(EmbeddingResult.Success(descriptor, vectors, new AiUsage(request.Inputs.Count, 0)));
        }
    }

    private sealed class EmbeddingFactory(string providerId) : IEmbeddingProviderFactory
    {
        public string ProviderId { get; } = providerId;

        public IEmbeddingProvider Create(EmbeddingOptions options) =>
            new RecordingProvider(new EmbeddingModelDescriptor(options.Model, options.ModelVersion, options.Dimensions),
                options.MaximumBatchSize);
    }
}
