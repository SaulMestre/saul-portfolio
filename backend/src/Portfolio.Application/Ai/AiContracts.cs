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

public sealed record AiProviderFailure(AiProviderFailureKind Kind)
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
public sealed class AiProviderException(AiProviderFailureKind kind) : Exception($"AI provider failure: {kind}.")
{
    public AiProviderFailureKind Kind { get; } = kind;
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
    private static AiProviderFailureKind Translate(Exception exception, CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && cancellationToken.IsCancellationRequested)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(exception).Throw();
        }

        return exception switch
        {
            AiProviderException provider => provider.Kind,
            OperationCanceledException => AiProviderFailureKind.Timeout,
            _ => AiProviderFailureKind.Unavailable
        };
    }
}
