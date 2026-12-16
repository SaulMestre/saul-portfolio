namespace Portfolio.Api.Conversations;

/// <summary>Process-local fixed-window limiter. Keys are never logged or persisted.</summary>
public sealed class ConversationRateLimiter(TimeProvider clock)
{
    public const int PeerRequestsPerMinute = 10;
    public const int GlobalRequestsPerMinute = 60;
    public const int ConversationMessagesPerMinute = 5;
    private const int MaximumKeys = 10_000;
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    private readonly Lock _lock = new();
    private readonly Dictionary<string, (DateTimeOffset Start, int Count)> _windows = [];

    public bool TryAcquire(string key, int limit)
    {
        var now = clock.GetUtcNow();
        lock (_lock)
        {
            if (_windows.Count >= MaximumKeys)
            {
                var expired = _windows.Where(pair => now - pair.Value.Start >= Window).Select(pair => pair.Key).ToArray();
                foreach (var stale in expired)
                {
                    _windows.Remove(stale);
                }

                if (_windows.Count >= MaximumKeys && !_windows.ContainsKey(key))
                {
                    return false;
                }
            }

            if (!_windows.TryGetValue(key, out var window) || now - window.Start >= Window)
            {
                window = (now, 0);
            }

            if (window.Count >= limit)
            {
                _windows[key] = window;
                return false;
            }

            _windows[key] = (window.Start, window.Count + 1);
            return true;
        }
    }
}
