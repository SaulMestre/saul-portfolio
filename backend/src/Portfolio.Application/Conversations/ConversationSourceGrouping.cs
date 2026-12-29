using Portfolio.Application.Knowledge;

namespace Portfolio.Application.Conversations;

/// <summary>One cited published revision with every passage that supported the answer.</summary>
public sealed record ConversationSourceGroup(
    Guid DocumentId,
    Guid RevisionId,
    string Title,
    string Locale,
    string? Url,
    IReadOnlyList<Guid> PassageIds);

public static class ConversationSourceGrouping
{
    /// <summary>Groups by canonical identity, never by title: unrelated documents may share one.</summary>
    public static IReadOnlyList<ConversationSourceGroup> Group(IEnumerable<PublishedKnowledgeItem> cited) =>
        cited.GroupBy(item => (item.DocumentId, item.RevisionId, item.Locale))
            .Select(group => new ConversationSourceGroup(group.Key.DocumentId, group.Key.RevisionId,
                group.First().Title, group.Key.Locale, null, group.Select(item => item.Id).Distinct().ToArray()))
            .ToArray();
}
