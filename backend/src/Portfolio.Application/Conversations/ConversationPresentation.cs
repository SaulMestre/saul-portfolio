using System.Text.Json;
using Portfolio.Application.Ai;
using Portfolio.Application.Knowledge;
using Portfolio.Application.Projects;

namespace Portfolio.Application.Conversations;

public abstract record PresentationView
{
    public const int Version = 1;

    public abstract string Kind { get; }

    public abstract object Payload { get; }
}

public sealed record ProjectListView(ProjectListResult Data) : PresentationView
{
    public const string WireKind = "projectList";

    public override string Kind => WireKind;

    public override object Payload => Data;
}

public sealed record ProjectDetailView(PublicProjectDetail Data) : PresentationView
{
    public const string WireKind = "projectDetail";

    public override string Kind => WireKind;

    public override object Payload => Data;
}

public sealed record TechnologiesView(ProjectTechnologiesResult Data) : PresentationView
{
    public const string WireKind = "technologies";

    public override string Kind => WireKind;

    public override object Payload => Data;
}

public sealed record ProjectTechnologies(string ProjectId, string Title, IReadOnlyList<string> Technologies);

public sealed record ProjectTechnologiesResult(IReadOnlyList<ProjectTechnologies> Projects);

/// <summary>
/// Turns untrusted proposals into views hydrated from the published catalog. An invalid proposal is omitted and
/// never affects the separately validated answer.
/// </summary>
public sealed class ConversationPresentationResolver(ProjectQueries projects)
{
    public const int MaximumViews = 2;
    public const int MaximumProjects = 12;
    public const int MaximumBytes = 32 * 1024;

    /// <summary>Projects that evidence mentions, or the catalog when the visitor explicitly asks for it.</summary>
    public IReadOnlyList<PublicProjectSummary> Eligible(
        ConversationQuestion question, string locale, IReadOnlyList<PublishedKnowledgeItem> evidence)
    {
        var published = projects.List(locale).Projects;
        return question.AsksForCatalog
            ? published
            : published.Where(project => evidence.Any(item => Mentions(item, project.Title))).ToArray();
    }

    public IReadOnlyList<PresentationView> Resolve(
        ConversationQuestion question,
        string locale,
        IReadOnlyList<PublishedKnowledgeItem> cited,
        IReadOnlyList<LanguageModelPresentation> proposals)
    {
        if (proposals.Count == 0)
        {
            return [];
        }

        var eligible = Eligible(question, locale, cited).ToDictionary(project => project.Id, StringComparer.Ordinal);
        var views = new List<PresentationView>(MaximumViews);
        var remainingBytes = MaximumBytes;
        foreach (var proposal in proposals.DistinctBy(item => (item.Kind, string.Join(' ', item.ProjectIds))))
        {
            if (views.Count == MaximumViews || Hydrate(proposal, eligible, locale) is not { } view)
            {
                continue;
            }

            var size = JsonSerializer.SerializeToUtf8Bytes(view.Payload, JsonSerializerOptions.Web).Length;
            if (size <= remainingBytes)
            {
                views.Add(view);
                remainingBytes -= size;
            }
        }

        return views;
    }

    public async Task<IReadOnlyList<PublicProjectSummary>> EligibleAsync(
        ConversationQuestion question,
        string locale,
        IReadOnlyList<PublishedKnowledgeItem> evidence,
        CancellationToken cancellationToken)
    {
        var published = await projects.SnapshotAsync(locale, cancellationToken);
        var eligible = question.AsksForCatalog
            ? published
            : published.Where(project => evidence.Any(item =>
                project.SourceDocumentId == item.DocumentId ||
                Mentions(item, project.Detail.Title))).ToArray();
        return eligible.Select(item => new PublicProjectSummary(
            item.Detail.Id, item.Detail.Title, item.Detail.Summary, item.Detail.Href)).ToArray();
    }

    public async Task<IReadOnlyList<PresentationView>> ResolveAsync(
        ConversationQuestion question,
        string locale,
        IReadOnlyList<PublishedKnowledgeItem> cited,
        IReadOnlyList<LanguageModelPresentation> proposals,
        CancellationToken cancellationToken)
    {
        var snapshot = await projects.SnapshotAsync(locale, cancellationToken);
        var eligibleItems = question.AsksForCatalog
            ? snapshot
            : snapshot.Where(project => cited.Any(item =>
                project.SourceDocumentId == item.DocumentId ||
                Mentions(item, project.Detail.Title))).ToArray();
        var eligible = eligibleItems.ToDictionary(
            item => item.Detail.Id,
            item => new PublicProjectSummary(
                item.Detail.Id,
                item.Detail.Title,
                item.Detail.Summary,
                item.Detail.Href),
            StringComparer.Ordinal);
        var details = eligibleItems.ToDictionary(item => item.Detail.Id, item => item.Detail, StringComparer.Ordinal);
        var views = new List<PresentationView>(MaximumViews);
        var remainingBytes = MaximumBytes;
        foreach (var proposal in proposals.DistinctBy(item => (item.Kind, string.Join(' ', item.ProjectIds))))
        {
            if (views.Count == MaximumViews)
            {
                break;
            }

            var ids = proposal.ProjectIds.Distinct(StringComparer.Ordinal).ToArray();
            if (ids.Length is 0 or > MaximumProjects || !ids.All(eligible.ContainsKey))
            {
                continue;
            }

            PresentationView? view = proposal.Kind switch
            {
                ProjectListView.WireKind => new ProjectListView(new ProjectListResult(
                    locale, ids.Select(id => eligible[id]).ToArray())),
                ProjectDetailView.WireKind when ids.Length == 1 =>
                    new ProjectDetailView(details[ids[0]]),
                TechnologiesView.WireKind => new TechnologiesView(new ProjectTechnologiesResult(
                    ids.Select(id => new ProjectTechnologies(
                        id, details[id].Title, details[id].Technologies)).ToArray())),
                _ => null
            };
            if (view is null)
            {
                continue;
            }

            var size = JsonSerializer.SerializeToUtf8Bytes(
                view.Payload, JsonSerializerOptions.Web).Length;
            if (size <= remainingBytes)
            {
                views.Add(view);
                remainingBytes -= size;
            }
        }

        return views;
    }

    private PresentationView? Hydrate(
        LanguageModelPresentation proposal, Dictionary<string, PublicProjectSummary> eligible, string locale)
    {
        var ids = proposal.ProjectIds.Distinct(StringComparer.Ordinal).ToArray();
        if (ids.Length is 0 or > MaximumProjects || !ids.All(eligible.ContainsKey))
        {
            return null;
        }

        switch (proposal.Kind)
        {
            case ProjectListView.WireKind:
                return new ProjectListView(new ProjectListResult(locale, ids.Select(id => eligible[id]).ToArray()));
            case ProjectDetailView.WireKind when ids.Length == 1:
                return projects.Get(ids[0], locale) is { } detail ? new ProjectDetailView(detail) : null;
            case TechnologiesView.WireKind:
                var details = ids.Select(id => projects.Get(id, locale)).OfType<PublicProjectDetail>().ToArray();
                return details.Length == ids.Length
                    ? new TechnologiesView(new ProjectTechnologiesResult(details.Select(detail =>
                        new ProjectTechnologies(detail.Id, detail.Title, detail.Technologies)).ToArray()))
                    : null;
            default:
                return null;
        }
    }

    private static bool Mentions(PublishedKnowledgeItem item, string projectTitle)
    {
        var title = ConversationPolicy.Fold(projectTitle);
        return ConversationPolicy.Fold(item.Title).Contains(title, StringComparison.Ordinal) ||
            ConversationPolicy.Fold(item.Text).Contains(title, StringComparison.Ordinal);
    }
}
