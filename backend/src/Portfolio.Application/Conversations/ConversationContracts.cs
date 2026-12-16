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
    public const int MaximumSessions = 1000;
    public const int EvidenceLimit = Knowledge.PublishedKnowledgeLimits.DefaultResultLimit;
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
    IReadOnlyList<ConversationEvent> Events);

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
