namespace Portfolio.Application.Conversations;

public enum ConversationRole
{
    Visitor,
    Assistant
}

public sealed record ConversationTurn(
    int TurnNumber,
    ConversationRole Role,
    string Text,
    AssistantOutcome? Outcome,
    IReadOnlyList<Guid> SourceIds);

/// <summary>Ephemeral server-owned conversation state. All members are thread-safe.</summary>
public sealed class ConversationSession(Guid conversationId, DateTimeOffset createdAt)
{
    private readonly Lock _lock = new();
    private readonly List<ConversationTurn> _turns = [];
    private bool _generating;
    private int _nextTurnNumber = 1;
    private Guid? _lastRequestId;
    private ConversationResponse? _lastResponse;

    public Guid ConversationId { get; } = conversationId;

    public DateTimeOffset CreatedAt { get; } = createdAt;

    public DateTimeOffset LastActivityAt { get; private set; } = createdAt;

    public bool IsGenerating
    {
        get
        {
            lock (_lock)
            {
                return _generating;
            }
        }
    }

    public Guid? LastRequestId
    {
        get
        {
            lock (_lock)
            {
                return _lastRequestId;
            }
        }
    }

    public IReadOnlyList<ConversationTurn> Turns
    {
        get
        {
            lock (_lock)
            {
                return _turns.ToArray();
            }
        }
    }

    public void Touch(DateTimeOffset now)
    {
        lock (_lock)
        {
            if (now > LastActivityAt)
            {
                LastActivityAt = now;
            }
        }
    }

    public bool TryEnterGeneration()
    {
        lock (_lock)
        {
            if (_generating)
            {
                return false;
            }

            _generating = true;
            return true;
        }
    }

    public void ExitGeneration()
    {
        lock (_lock)
        {
            _generating = false;
        }
    }

    public ConversationResponse? FindCompleted(Guid requestId)
    {
        lock (_lock)
        {
            return _lastRequestId == requestId ? _lastResponse : null;
        }
    }

    public void Complete(
        ConversationResponse response,
        string visitorText,
        string? assistantText,
        bool recordTurns)
    {
        lock (_lock)
        {
            if (recordTurns)
            {
                _turns.Add(new ConversationTurn(_nextTurnNumber++, ConversationRole.Visitor, visitorText, null, []));
                _turns.Add(new ConversationTurn(
                    _nextTurnNumber++, ConversationRole.Assistant, assistantText ?? string.Empty,
                    response.Outcome, response.Sources.Select(source => source.Id).ToArray()));
                while (_turns.Count > ConversationLimits.MaximumPriorTurns)
                {
                    _turns.RemoveAt(0);
                }
            }

            _lastRequestId = response.RequestId;
            _lastResponse = response;
        }
    }
}

public interface IConversationSessionStore
{
    /// <summary>Atomically reserves an existing or new live session for a request.</summary>
    (ConversationSession? Session, AssistantOutcome? Failure) Begin(Guid? conversationId);

    /// <summary>Releases the reservation and discards failed initial or reset sessions.</summary>
    void Finish(ConversationSession session, bool discard);

    void Remove(Guid conversationId);
}

/// <summary>Global generation slots. A lease must be disposed to release its slot.</summary>
public sealed class ConversationAdmission(int maximumConcurrentConversations)
{
    private readonly SemaphoreSlim _slots = new(maximumConcurrentConversations, maximumConcurrentConversations);

    public int Available => _slots.CurrentCount;

    public IDisposable? TryAcquire() => _slots.Wait(0) ? new Lease(_slots) : null;

    private sealed class Lease(SemaphoreSlim slots) : IDisposable
    {
        private int _released;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _released, 1) == 0)
            {
                slots.Release();
            }
        }
    }
}
