namespace Portfolio.Application.Ai;

public enum AiProviderFailureKind
{
    Unavailable,
    Timeout,
    RateLimited,
    InvalidRequest,
    InvalidResponse,
    Misconfigured
}

/// <param name="UpstreamStatus">Numeric upstream status for diagnostics only; never a provider message.</param>
/// <param name="RetryAfterSeconds">Validated wait suggested by the provider, when it supplied one.</param>
public sealed record AiProviderFailure(
    AiProviderFailureKind Kind, int? UpstreamStatus = null, int? RetryAfterSeconds = null)
{
    public bool IsRetryable => Kind is AiProviderFailureKind.Unavailable or
        AiProviderFailureKind.Timeout or AiProviderFailureKind.RateLimited;
}

public sealed record AiUsage
{
    public AiUsage(int inputTokens, int outputTokens)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(inputTokens);
        ArgumentOutOfRangeException.ThrowIfNegative(outputTokens);
        InputTokens = inputTokens;
        OutputTokens = outputTokens;
    }

    public static AiUsage None { get; } = new(0, 0);

    public int InputTokens { get; }

    public int OutputTokens { get; }
}

/// <summary>Raised by provider adapters to report a failure using only project-owned vocabulary.</summary>
public sealed class AiProviderException(AiProviderFailure failure) : Exception($"AI provider failure: {failure.Kind}.")
{
    public AiProviderException(AiProviderFailureKind kind)
        : this(new AiProviderFailure(kind))
    {
    }

    public AiProviderFailure Failure { get; } = failure;

    public AiProviderFailureKind Kind => Failure.Kind;
}

public static class AiProviderGuard
{
    public static async Task<LanguageModelResult> GenerateAsync(
        ILanguageModelProvider provider,
        LanguageModelRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            return await provider.GenerateAsync(request, cancellationToken);
        }
        catch (Exception exception)
        {
            return LanguageModelResult.Failed(Translate(exception, cancellationToken));
        }
    }

    public static async Task<EmbeddingResult> EmbedAsync(
        IEmbeddingProvider provider,
        EmbeddingRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            return await provider.EmbedAsync(request, cancellationToken);
        }
        catch (Exception exception)
        {
            return EmbeddingResult.Failed(Translate(exception, cancellationToken));
        }
    }

    // Caller cancellation propagates; any other failure becomes a project-owned kind without provider details.
    private static AiProviderFailure Translate(Exception exception, CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && cancellationToken.IsCancellationRequested)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(exception).Throw();
        }

        return exception switch
        {
            AiProviderException provider => provider.Failure,
            OperationCanceledException => new AiProviderFailure(AiProviderFailureKind.Timeout),
            _ => new AiProviderFailure(AiProviderFailureKind.Unavailable)
        };
    }
}
