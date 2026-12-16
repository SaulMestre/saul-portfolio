using Portfolio.Application.Conversations;

namespace Portfolio.Infrastructure.Conversations;

/// <summary>Process-local, bounded session store. Nothing is persisted.</summary>
public sealed class InMemoryConversationSessionStore(
    TimeProvider clock,
    ConversationRuntimeOptions options,
    int capacity = ConversationLimits.MaximumSessions) : IConversationSessionStore
{
    private readonly Lock _lock = new();
    private readonly Dictionary<Guid, ConversationSession> _sessions = [];

    public ConversationSession? Create()
    {
        lock (_lock)
        {
            var now = clock.GetUtcNow();
            RemoveExpired(now);
            if (_sessions.Count >= capacity && !EvictLeastRecentlyUsedIdle())
            {
                return null;
            }

            var session = new ConversationSession(Guid.NewGuid(), now);
            _sessions.Add(session.ConversationId, session);
            return session;
        }
    }

    public ConversationSession? Find(Guid conversationId)
    {
        lock (_lock)
        {
            if (!_sessions.TryGetValue(conversationId, out var session))
            {
                return null;
            }

            if (IsExpired(session, clock.GetUtcNow()))
            {
                _sessions.Remove(conversationId);
                return null;
            }

            return session;
        }
    }

    public void Remove(Guid conversationId)
    {
        lock (_lock)
        {
            _sessions.Remove(conversationId);
        }
    }

    private bool IsExpired(ConversationSession session, DateTimeOffset now) =>
        !session.IsGenerating && now - session.LastActivityAt >= options.SessionIdleTimeout;

    private void RemoveExpired(DateTimeOffset now)
    {
        foreach (var session in _sessions.Values.Where(session => IsExpired(session, now)).ToArray())
        {
            _sessions.Remove(session.ConversationId);
        }
    }

    private bool EvictLeastRecentlyUsedIdle()
    {
        var candidate = _sessions.Values
            .Where(session => !session.IsGenerating)
            .OrderBy(session => session.LastActivityAt)
            .FirstOrDefault();
        return candidate is not null && _sessions.Remove(candidate.ConversationId);
    }
}
