using Portfolio.Application.Ai;
using Xunit;

namespace Portfolio.Tests.Ai;

public sealed class LanguageModelProviderTests
{
    private static readonly LanguageModelRequest Request = new(
        "Answer only from evidence.", "en", [], "What is published?",
        [new LanguageModelEvidence(Guid.NewGuid(), "Title", "Text")]);

    [Fact]
    public async Task GuardReturnsProviderResultUnchanged()
    {
        var expected = LanguageModelResult.Success(
            AssistantAnswerKind.Supported, "Answer", [Guid.NewGuid()], new AiUsage(3, 4));

        var result = await AiProviderGuard.GenerateAsync(new DelegateProvider(_ => expected), Request, default);

        Assert.Same(expected, result);
    }

    [Fact]
    public async Task GuardTranslatesProviderExceptionsToOwnFailureWithoutLeakingMessages()
    {
        var provider = new DelegateProvider(_ => throw new AiProviderException(AiProviderFailureKind.RateLimited));

        var result = await AiProviderGuard.GenerateAsync(provider, Request, default);

        Assert.False(result.Succeeded);
        Assert.Equal(AiProviderFailureKind.RateLimited, result.Failure!.Kind);
        Assert.True(result.Failure.IsRetryable);
    }

    [Fact]
    public async Task GuardTranslatesForeignExceptionsToUnavailable()
    {
        var provider = new DelegateProvider(_ => throw new InvalidOperationException("secret-vendor-detail"));

        var result = await AiProviderGuard.GenerateAsync(provider, Request, default);

        Assert.Equal(AiProviderFailureKind.Unavailable, result.Failure!.Kind);
        Assert.DoesNotContain("secret", result.Failure.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GuardDoesNotSwallowCallerCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var provider = new DelegateProvider(_ => throw new OperationCanceledException(cancellation.Token));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => AiProviderGuard.GenerateAsync(provider, Request, cancellation.Token));
    }

    [Fact]
    public async Task GuardTreatsProviderTimeoutCancellationAsTimeoutFailure()
    {
        var provider = new DelegateProvider(_ => throw new OperationCanceledException());

        var result = await AiProviderGuard.GenerateAsync(provider, Request, default);

        Assert.Equal(AiProviderFailureKind.Timeout, result.Failure!.Kind);
    }

    [Fact]
    public void SelectorChoosesFactoryByConfiguredProviderAndNeverFallsBack()
    {
        var selector = new AiProviderSelector(
            [new StubFactory("alpha"), new StubFactory("beta")], []);

        Assert.Equal("beta", Assert.IsType<StubProvider>(
            selector.SelectLanguageModel(Options("beta"))).Id);
        Assert.Null(selector.SelectLanguageModel(Options("gamma")));
        Assert.Null(selector.SelectLanguageModel(Options("")));
    }

    [Fact]
    public void SelectorRejectsIncompleteOrOutOfRangeOptionsAndFailingFactories()
    {
        var selector = new AiProviderSelector([new StubFactory("alpha"), new ThrowingFactory("broken")], []);

        Assert.Null(selector.SelectLanguageModel(Options("alpha") with { Model = " " }));
        Assert.Null(selector.SelectLanguageModel(Options("alpha") with { TimeoutSeconds = 0 }));
        Assert.Null(selector.SelectLanguageModel(Options("alpha") with { TimeoutSeconds = 121 }));
        Assert.Null(selector.SelectLanguageModel(Options("broken")));
    }

    [Fact]
    public void SelectorIgnoresDuplicateFactoryIds()
    {
        var selector = new AiProviderSelector([new StubFactory("alpha"), new StubFactory("ALPHA")], []);

        Assert.Null(selector.SelectLanguageModel(Options("alpha")));
    }

    private static LanguageModelOptions Options(string provider) =>
        new() { Provider = provider, Model = "model-a", TimeoutSeconds = 10 };

    private sealed class DelegateProvider(Func<LanguageModelRequest, LanguageModelResult> generate)
        : ILanguageModelProvider
    {
        public Task<LanguageModelResult> GenerateAsync(LanguageModelRequest request, CancellationToken cancellationToken) =>
            Task.FromResult(generate(request));
    }

    private sealed class StubProvider(string id) : ILanguageModelProvider
    {
        public string Id { get; } = id;

        public Task<LanguageModelResult> GenerateAsync(LanguageModelRequest request, CancellationToken cancellationToken) =>
            Task.FromResult(LanguageModelResult.Failed(AiProviderFailureKind.Unavailable));
    }

    private sealed class StubFactory(string providerId) : ILanguageModelProviderFactory
    {
        public string ProviderId { get; } = providerId;

        public ILanguageModelProvider Create(LanguageModelOptions options) => new StubProvider(ProviderId);
    }

    private sealed class ThrowingFactory(string providerId) : ILanguageModelProviderFactory
    {
        public string ProviderId { get; } = providerId;

        public ILanguageModelProvider Create(LanguageModelOptions options) =>
            throw new InvalidOperationException("vendor SDK failed to initialize");
    }
}
