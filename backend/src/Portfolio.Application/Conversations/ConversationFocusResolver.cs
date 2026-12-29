using Portfolio.Application.Knowledge;

namespace Portfolio.Application.Conversations;

public enum FocusKind
{
    /// <summary>The question is searched exactly as written.</summary>
    Standalone,
    Focused,
    Clarify,
    Orientation,
    Exploration
}

public sealed record ConversationFocus(FocusKind Kind, IReadOnlyList<KnowledgeSubject> Subjects)
{
    public static ConversationFocus Of(FocusKind kind) => new(kind, []);
}

public sealed record FocusedEvidence(
    IReadOnlyList<PublishedKnowledgeItem> Items,
    IReadOnlyList<KnowledgeSubject> Subjects);

/// <summary>
/// Resolves what a question refers to from validated server state only. Explicit names win over recent focus,
/// recent focus wins over the outline, and anything still ambiguous is clarified instead of guessed.
/// </summary>
public static class ConversationFocusResolver
{
    public static ConversationFocus Resolve(
        ConversationQuestion question, IReadOnlyList<ConversationTurn> turns, ConversationOutline outline)
    {
        if (question.IsGreeting)
        {
            return ConversationFocus.Of(FocusKind.Orientation);
        }

        var known = outline.Topics.Select(topic => topic.Subject).ToArray();
        var named = Group(known.Where(question.Names));
        if (named.Count > 0)
        {
            return named.Count <= ContextualQuery.MaximumSubjects
                ? Focused(named)
                : ConversationFocus.Of(FocusKind.Standalone);
        }

        // Null means no turn in the window established a focus; empty means the last explicit subject was unresolved.
        var recent = turns.Reverse().Select(turn => turn.Subjects).FirstOrDefault(subjects => subjects is not null);
        var candidates = Group(recent ?? known);
        var unclear = question.IsBroad ? FocusKind.Standalone : FocusKind.Clarify;
        switch (question.Reference)
        {
            case SubjectReference.Earlier:
                var older = Group(known.Where(subject =>
                    recent is null || !recent.Any(current => ConversationQuestion.IsSameSubject(current, subject))));
                return Unique(older.Count > 0 ? older : candidates, unclear);
            case SubjectReference.Singular:
                return Unique(candidates, unclear);
            case SubjectReference.Plural:
                return candidates.Count is > 0 and <= ContextualQuery.MaximumSubjects
                    ? Focused(candidates)
                    : ConversationFocus.Of(unclear);
            case SubjectReference.Implied:
                return candidates.Count == 0 && recent is null
                    ? ConversationFocus.Of(FocusKind.Standalone)
                    : Unique(candidates, unclear);
            case SubjectReference.Elliptical when candidates.Count == 1:
                return Focused(candidates);
            default:
                return ConversationFocus.Of(question.IsExploration ? FocusKind.Exploration : FocusKind.Standalone);
        }
    }

    /// <summary>Builds the bounded query for a resolved focus; clarification never reaches retrieval.</summary>
    public static ContextualQuery ToQuery(ConversationFocus focus, string message, string locale) => focus.Kind switch
    {
        FocusKind.Orientation or FocusKind.Exploration => new ContextualQuery(ConversationPolicy.OrientationQuery(locale), locale),
        // One document per distinct subject first, so that two subjects are both represented.
        FocusKind.Focused => new ContextualQuery(message, locale, Group(focus.Subjects).Select(group => group[0])
            .Concat(focus.Subjects).DistinctBy(subject => subject.DocumentId).Take(ContextualQuery.MaximumSubjects).ToArray()),
        _ => new ContextualQuery(message, locale)
    };

    /// <summary>
    /// Places current evidence about the focus first. A newly retrieved subject that the question names replaces an
    /// inferred focus. Without evidence about any resolved subject the result is empty, never another project.
    /// </summary>
    public static FocusedEvidence Select(
        ConversationQuestion question, ConversationFocus focus, IReadOnlyList<PublishedKnowledgeItem> retrieved, int limit)
    {
        if (focus.Kind != FocusKind.Focused)
        {
            return new FocusedEvidence(retrieved.Take(limit).ToArray(), []);
        }

        var newlyNamed = retrieved.Select(SubjectOf)
            .Where(subject => question.Names(subject) && !Includes(focus.Subjects, subject))
            .DistinctBy(subject => subject.DocumentId).ToArray();
        var subjects = newlyNamed.Length == 0
            ? focus.Subjects
            : focus.Subjects.Where(question.Names).Concat(newlyNamed).ToArray();
        var matching = retrieved.Where(item => Includes(subjects, SubjectOf(item))).ToArray();
        return matching.Length == 0
            ? new FocusedEvidence([], focus.Subjects)
            : new FocusedEvidence(matching.Concat(retrieved.Except(matching)).Take(limit).ToArray(), subjects);
    }

    /// <summary>
    /// Subjects a validated answer was about. Every subject the visitor named counts, even when the answer cites only
    /// one of them, so that a later singular reference stays ambiguous.
    /// </summary>
    public static IReadOnlyList<KnowledgeSubject> Answered(
        ConversationQuestion question, FocusedEvidence evidence, IEnumerable<PublishedKnowledgeItem> cited)
    {
        var subjects = cited.Select(SubjectOf).DistinctBy(subject => subject.DocumentId).ToArray();
        if (subjects.Any(question.Names))
        {
            return evidence.Items.Select(SubjectOf).Where(question.Names)
                .DistinctBy(subject => subject.DocumentId).ToArray();
        }

        var expected = subjects.Where(subject => Includes(evidence.Subjects, subject)).ToArray();
        return expected.Length > 0 ? expected : subjects;
    }
    public static bool Includes(IReadOnlyList<KnowledgeSubject> subjects, KnowledgeSubject candidate) =>
        subjects.Any(subject => ConversationQuestion.IsSameSubject(subject, candidate));

    public static KnowledgeSubject SubjectOf(PublishedKnowledgeItem item) => new(item.DocumentId, item.Title);

    private static ConversationFocus Unique(
        IReadOnlyList<IReadOnlyList<KnowledgeSubject>> candidates, FocusKind otherwise) =>
        candidates.Count == 1 ? Focused(candidates) : ConversationFocus.Of(otherwise);

    private static ConversationFocus Focused(IReadOnlyList<IReadOnlyList<KnowledgeSubject>> groups) =>
        new(FocusKind.Focused, groups.SelectMany(group => group).ToArray());

    private static IReadOnlyList<IReadOnlyList<KnowledgeSubject>> Group(IEnumerable<KnowledgeSubject> subjects)
    {
        var groups = new List<List<KnowledgeSubject>>();
        foreach (var subject in subjects)
        {
            if (groups.FirstOrDefault(group => Includes(group, subject)) is { } existing)
            {
                existing.Add(subject);
            }
            else
            {
                groups.Add([subject]);
            }
        }

        return groups;
    }
}
