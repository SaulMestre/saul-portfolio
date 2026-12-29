using Portfolio.Application.Conversations;
using Portfolio.Application.Knowledge;

namespace Portfolio.Tests.Conversations;

public sealed class ManualTimeProvider(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan duration) => _now += duration;
}

public sealed class ScriptedEvidenceRetriever : IEvidenceRetriever
{
    private int _calls;

    public int Calls => Volatile.Read(ref _calls);

    public List<PublishedKnowledgeItem> Items { get; } = [];

    public Exception? Failure { get; set; }

    public ContextualQuery? LastQuery { get; private set; }

    public static PublishedKnowledgeItem Item(string title = "Synthetic project overview", string locale = "en") =>
        new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), title, locale, "Synthetic published passage about the portfolio.");

    public Task<IReadOnlyList<PublishedKnowledgeItem>> RetrieveAsync(
        ContextualQuery query, int limit, CancellationToken cancellationToken)
    {
        LastQuery = query;
        Interlocked.Increment(ref _calls);
        cancellationToken.ThrowIfCancellationRequested();
        return Failure is null
            ? Task.FromResult<IReadOnlyList<PublishedKnowledgeItem>>(Items.Take(limit).ToArray())
            : Task.FromException<IReadOnlyList<PublishedKnowledgeItem>>(Failure);
    }
}
