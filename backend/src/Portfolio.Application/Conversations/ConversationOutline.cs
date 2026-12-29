using System.Text.Json;
using Portfolio.Application.Ai;
using Portfolio.Application.Knowledge;

namespace Portfolio.Application.Conversations;

public sealed record OutlineFacet(QuestionFacet Facet, bool Supported);

public sealed record OutlineTopic(KnowledgeSubject Subject, IReadOnlyList<OutlineFacet> Facets);

/// <summary>
/// Immutable index of discussed subjects, most recent first. It holds no visitor or generated text and is
/// never evidence: every fact must be retrieved again.
/// </summary>
public sealed class ConversationOutline
{
    public const int MaximumTopics = 8;
    public const int MaximumFacets = 5;
    public const int MaximumBytes = 2048;

    private ConversationOutline(IReadOnlyList<OutlineTopic> topics)
    {
        Topics = topics;
        SerializedSize = JsonSerializer.SerializeToUtf8Bytes(topics).Length;
    }

    public static ConversationOutline Empty { get; } = new([]);

    public IReadOnlyList<OutlineTopic> Topics { get; }

    public int SerializedSize { get; }

    public ConversationOutline Record(
        IReadOnlyList<KnowledgeSubject> subjects, IReadOnlyList<QuestionFacet> facets, bool supported)
    {
        if (subjects.Count == 0)
        {
            return this;
        }

        var updated = subjects.DistinctBy(subject => subject.DocumentId)
            .Select(subject => new OutlineTopic(subject, Merge(subject.DocumentId, facets, supported)))
            .ToArray();
        var topics = updated.Concat(Topics.Where(topic =>
            updated.All(entry => entry.Subject.DocumentId != topic.Subject.DocumentId)))
            .Take(MaximumTopics).ToList();
        var outline = new ConversationOutline(topics.ToArray());
        while (outline.SerializedSize > MaximumBytes)
        {
            topics.RemoveAt(topics.Count - 1);
            outline = new ConversationOutline(topics.ToArray());
        }

        return outline;
    }

    /// <summary>Discloses only topics that current evidence proves are still published, using their current titles.</summary>
    public IReadOnlyList<LanguageModelTopic> ConfirmedBy(IReadOnlyList<PublishedKnowledgeItem> evidence) =>
        Topics.Select(topic => (topic.Facets, Current: evidence.FirstOrDefault(item => item.DocumentId == topic.Subject.DocumentId)))
            .Where(topic => topic.Current is not null)
            .Select(topic => new LanguageModelTopic(topic.Current!.Title, Names(topic.Facets, supported: true),
                Names(topic.Facets, supported: false)))
            .ToArray();

    private static string[] Names(IReadOnlyList<OutlineFacet> facets, bool supported) =>
        [.. facets.Where(item => item.Supported == supported).Select(item => item.Facet.ToString().ToLowerInvariant())];

    // A facet answered once stays supported; a later unanswered question does not undo that.
    private OutlineFacet[] Merge(Guid documentId, IReadOnlyList<QuestionFacet> facets, bool supported)
    {
        var previous = Topics.FirstOrDefault(topic => topic.Subject.DocumentId == documentId)?.Facets ?? [];
        return [.. facets.Distinct()
            .Select(facet => new OutlineFacet(facet, supported || previous.Any(item => item.Facet == facet && item.Supported)))
            .Concat(previous.Where(item => !facets.Contains(item.Facet)))
            .Take(MaximumFacets)];
    }
}
