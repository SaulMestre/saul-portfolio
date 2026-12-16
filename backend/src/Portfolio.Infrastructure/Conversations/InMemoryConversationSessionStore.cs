using Portfolio.Application.Conversations;

namespace Portfolio.Infrastructure.Conversations;

/// <summary>Process-local session admission. Live sessions are never evicted to admit visitors.</summary>
public sealed class InMemoryConversationSessionStore(
    TimeProvider clock,
    ConversationRuntimeOptions options,
    int? capacity = null) : IConversationSessionStore
{
    private readonly Lock _lock = new();
    private readonly Dictionary<Guid, ConversationSession> _sessions = [];
    private readonly HashSet<Guid> _resetPending = [];

    public (ConversationSession? Session, AssistantOutcome? Failure) Begin(Guid? conversationId)
    {
        lock (_lock)
        {
            var now = clock.GetUtcNow();
            RemoveExpired(now);

            ConversationSession session;
            if (conversationId is { } id)
            {
                if (_resetPending.Contains(id) || !_sessions.TryGetValue(id, out var existing))
                {
                    return (null, AssistantOutcome.ExpiredSession);
                }

                session = existing;
            }
            else
            {
                if (_sessions.Count >= (capacity ?? options.MaximumConcurrentConversations))
                {
                    return (null, AssistantOutcome.Busy);
                }

                session = new ConversationSession(Guid.NewGuid(), now);
                _sessions.Add(session.ConversationId, session);
            }

            if (!session.TryEnterGeneration())
            {
                return (null, AssistantOutcome.RequestInProgress);
            }

            session.Touch(now);
            return (session, null);
        }
    }

    public void Finish(ConversationSession session, bool discard)
    {
        lock (_lock)
        {
            session.Touch(clock.GetUtcNow());
            session.ExitGeneration();
            if (_resetPending.Remove(session.ConversationId) || discard)
            {
                _sessions.Remove(session.ConversationId);
            }
        }
    }

    public void Remove(Guid conversationId)
    {
        lock (_lock)
        {
            if (_sessions.TryGetValue(conversationId, out var session) && session.IsGenerating)
            {
                // Invalidate immediately but retain the slot until the outstanding request exits.
                _resetPending.Add(conversationId);
                return;
            }

            _sessions.Remove(conversationId);
        }
    }

    private void RemoveExpired(DateTimeOffset now)
    {
        foreach (var session in _sessions.Values.Where(session =>
            !session.IsGenerating && now - session.LastActivityAt >= options.SessionIdleTimeout).ToArray())
        {
            _sessions.Remove(session.ConversationId);
        }
    }
}
