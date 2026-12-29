namespace Portfolio.Application.Ai;

public enum AssistantAnswerKind
{
    Supported,
    InsufficientKnowledge,
    OutOfScope
}

public sealed record LanguageModelTurn(bool IsVisitor, string Text);

public sealed record LanguageModelEvidence(Guid Id, string Title, string Text);

/// <summary>A discussed subject confirmed by current evidence. It helps navigation and is never evidence.</summary>
public sealed record LanguageModelTopic(string Title, IReadOnlyList<string> Covered, IReadOnlyList<string> Unresolved);

/// <summary>A published project the model may reference by identifier in a presentation proposal.</summary>
public sealed record LanguageModelProject(string Id, string Title);

/// <summary>Untrusted proposal. It never carries content, markup or links.</summary>
public sealed record LanguageModelPresentation(string Kind, IReadOnlyList<string> ProjectIds);

public sealed record LanguageModelRequest(
    string Instructions,
    string Locale,
    IReadOnlyList<LanguageModelTurn> Turns,
    string Question,
    IReadOnlyList<LanguageModelEvidence> Evidence)
{
    /// <summary>Titles of the subjects the question refers to, taken from the supplied evidence.</summary>
    public IReadOnlyList<string> Focus { get; init; } = [];

    public IReadOnlyList<LanguageModelTopic> Discussed { get; init; } = [];

    public IReadOnlyList<LanguageModelProject> Projects { get; init; } = [];
}

public sealed class LanguageModelResult
{
    private LanguageModelResult()
    {
    }

    public bool Succeeded => Failure is null;

    public AiProviderFailure? Failure { get; private init; }

    public AssistantAnswerKind Kind { get; private init; }

    public string Answer { get; private init; } = string.Empty;

    public IReadOnlyList<Guid> SourceIds { get; private init; } = [];

    public IReadOnlyList<LanguageModelPresentation> Presentations { get; private init; } = [];

    public AiUsage Usage { get; private init; } = AiUsage.None;

    public static LanguageModelResult Success(
        AssistantAnswerKind kind, string answer, IReadOnlyList<Guid> sourceIds, AiUsage usage,
        IReadOnlyList<LanguageModelPresentation>? presentations = null) =>
        new() { Kind = kind, Answer = answer, SourceIds = sourceIds, Usage = usage, Presentations = presentations ?? [] };

    public static LanguageModelResult Failed(AiProviderFailureKind kind) => Failed(new AiProviderFailure(kind));

    public static LanguageModelResult Failed(AiProviderFailure failure) => new() { Failure = failure };
}

public interface ILanguageModelProvider
{
    Task<LanguageModelResult> GenerateAsync(LanguageModelRequest request, CancellationToken cancellationToken);
}

public interface ILanguageModelProviderFactory
{
    string ProviderId { get; }

    ILanguageModelProvider Create(LanguageModelOptions options);
}

public sealed record LanguageModelOptions
{
    public const int MaximumTimeoutSeconds = 120;

    public string Provider { get; init; } = string.Empty;

    public string Model { get; init; } = string.Empty;

    public string? Endpoint { get; init; }

    public int TimeoutSeconds { get; init; } = 20;

    public IReadOnlyDictionary<string, string> Parameters { get; init; } = new Dictionary<string, string>();

    public bool IsComplete => !string.IsNullOrWhiteSpace(Provider) && !string.IsNullOrWhiteSpace(Model) &&
        TimeoutSeconds is >= 1 and <= MaximumTimeoutSeconds;
}
