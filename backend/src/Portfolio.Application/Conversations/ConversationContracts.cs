namespace Portfolio.Application.Conversations;

public enum AssistantOutcome
{
    Supported,
    InsufficientKnowledge,
    OutOfScope,
    Restricted,
    Busy,
    RequestInProgress,
    Unavailable,
    ExpiredSession,
    RateLimited,
    InvalidRequest,
    Timeout
}

public static class AssistantOutcomes
{
    public static string ToWireValue(this AssistantOutcome outcome) => outcome switch
    {
        AssistantOutcome.Supported => "supported",
        AssistantOutcome.InsufficientKnowledge => "insufficient_knowledge",
        AssistantOutcome.OutOfScope => "out_of_scope",
        AssistantOutcome.Restricted => "restricted",
        AssistantOutcome.Busy => "busy",
        AssistantOutcome.RequestInProgress => "request_in_progress",
        AssistantOutcome.Unavailable => "unavailable",
        AssistantOutcome.ExpiredSession => "expired_session",
        AssistantOutcome.RateLimited => "rate_limited",
        AssistantOutcome.InvalidRequest => "invalid_request",
        AssistantOutcome.Timeout => "timeout",
        _ => throw new ArgumentOutOfRangeException(nameof(outcome))
    };

    public static bool IsAnswerOutcome(this AssistantOutcome outcome) => outcome is
        AssistantOutcome.Supported or AssistantOutcome.InsufficientKnowledge or
        AssistantOutcome.OutOfScope or AssistantOutcome.Restricted;
}

public static class ConversationLimits
{
    public const int MaximumMessageLength = 1000;
    public const int MaximumAnswerLength = 4000;
    public const int MaximumPriorTurns = 6;
    public const int EvidenceLimit = Knowledge.PublishedKnowledgeLimits.DefaultResultLimit;
}

/// <summary>A canonical published document. It identifies what is being discussed and is never evidence.</summary>
public sealed record KnowledgeSubject(Guid DocumentId, string Title);

/// <summary>Explicit retrieval input for any channel. It carries no session identity, history or generated text.</summary>
public sealed record ContextualQuery
{
    public const int MaximumSubjects = 2;

    public ContextualQuery(string text, string locale, IReadOnlyList<KnowledgeSubject>? subjects = null)
    {
        Text = text;
        Locale = locale;
        Subjects = subjects ?? [];
        if (Subjects.Count > MaximumSubjects)
        {
            throw new ArgumentException("Too many query subjects.", nameof(subjects));
        }
    }

    public string Text { get; }

    public string Locale { get; }

    public IReadOnlyList<KnowledgeSubject> Subjects { get; }

    /// <summary>Optional wait for the embedding before continuing with lexical results only.</summary>
    public TimeSpan? EmbeddingBudget { get; init; }

    /// <summary>The visitor text preceded by the subject titles that fit within the existing query bound.</summary>
    public string SearchText
    {
        get
        {
            var remaining = Knowledge.PublishedKnowledgeLimits.MaximumQueryLength - Text.Length;
            var parts = new List<string>(MaximumSubjects + 1);
            foreach (var title in Subjects.Select(subject => subject.Title).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (title.Length + 1 <= remaining)
                {
                    parts.Add(title);
                    remaining -= title.Length + 1;
                }
            }

            parts.Add(Text);
            return string.Join(' ', parts);
        }
    }
}

public sealed record ConversationRequest(Guid RequestId, Guid? ConversationId, string Locale, string Message);

public sealed record ConversationSource(Guid Id, string Title, string Locale, string? Url);

public sealed record ConversationEvent(string Type, string Status);

public sealed record ConversationResponse(
    Guid? ConversationId,
    Guid RequestId,
    AssistantOutcome Outcome,
    string? Answer,
    IReadOnlyList<ConversationSource> Sources,
    IReadOnlyList<ConversationEvent> Events)
{
    /// <summary>Not part of the version 1 wire contract.</summary>
    public IReadOnlyList<ConversationSourceGroup> SourceGroups { get; init; } = [];

    /// <summary>Not part of the version 1 wire contract.</summary>
    public IReadOnlyList<PresentationView> Presentations { get; init; } = [];

    /// <summary>Not part of the version 1 wire contract, which reports insufficient knowledge instead.</summary>
    public ConversationClarification? Clarification { get; init; }

    /// <summary>Not part of the version 1 wire contract. Set only for failures of this request.</summary>
    public ConversationFailureCategory? FailureCategory { get; init; }

    public int? RetryAfterSeconds { get; init; }
}

public enum ConversationFailureCategory
{
    RateLimited,
    Unavailable,
    Timeout,
    Configuration,
    InvalidRequest
}

public enum ConversationClarification
{
    Subject
}

public sealed record ConversationRuntimeOptions
{
    public const int DefaultMaximumConcurrentConversations = 5;
    public static readonly TimeSpan DefaultSessionIdleTimeout = TimeSpan.FromMinutes(20);
    public static readonly TimeSpan DefaultRequestTimeout = TimeSpan.FromSeconds(20);

    public int MaximumConcurrentConversations { get; init; } = DefaultMaximumConcurrentConversations;

    public TimeSpan SessionIdleTimeout { get; init; } = DefaultSessionIdleTimeout;

    public TimeSpan RequestTimeout { get; init; } = DefaultRequestTimeout;

    public bool IsValid =>
        MaximumConcurrentConversations is >= 1 and <= 20 &&
        SessionIdleTimeout >= TimeSpan.FromMinutes(1) && SessionIdleTimeout <= TimeSpan.FromHours(24) &&
        RequestTimeout >= TimeSpan.FromSeconds(1) && RequestTimeout <= TimeSpan.FromSeconds(60);
}
