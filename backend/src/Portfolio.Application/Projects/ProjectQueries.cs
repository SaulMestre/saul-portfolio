using Portfolio.Domain.Projects;

namespace Portfolio.Application.Projects;

public sealed record ProjectAssociation(string Id, string Title, Guid? SourceDocumentId);
public sealed record ProjectQueryItem(PublicProjectDetail Detail, Guid? SourceDocumentId);

public sealed class ProjectQueries(IProjectCatalog catalog, IPublishedProjectReader? published = null)
{
    public ProjectListResult List(string locale)
    {
        ValidateLocale(locale);
        var projects = catalog.Records
            .Where(project => project.Published)
            .OrderBy(project => project.Id, StringComparer.Ordinal)
            .Select(project =>
            {
                var content = Localize(project, locale);
                return new PublicProjectSummary(project.Id, content.Title, content.Summary, project.Href);
            })
            .ToArray();

        return new ProjectListResult(locale, projects);
    }

    public PublicProjectDetail? Get(string id, string locale)
    {
        ValidateLocale(locale);
        if (!ProjectRules.IsValidId(id))
        {
            throw new ArgumentException("Invalid project identifier.", nameof(id));
        }

        var project = catalog.Records.FirstOrDefault(record => record.Published && record.Id == id);
        if (project is null)
        {
            return null;
        }

        var content = Localize(project, locale);
        return new PublicProjectDetail(project.Id, content.Title, content.Summary, project.Href,
            content.Detail, project.Technologies);
    }

    public async Task<ProjectListResult> ListAsync(string locale, CancellationToken cancellationToken)
    {
        ValidateLocale(locale);
        var items = await SnapshotAsync(locale, cancellationToken);
        return new ProjectListResult(locale, items
            .Select(item => new PublicProjectSummary(
                item.Detail.Id,
                item.Detail.Title,
                item.Detail.Summary,
                item.Detail.Href))
            .ToArray());
    }

    public async Task<PublicProjectDetail?> GetAsync(
        string id,
        string locale,
        CancellationToken cancellationToken)
    {
        ValidateLocale(locale);
        if (!ProjectRules.IsValidId(id))
        {
            throw new ArgumentException("Invalid project identifier.", nameof(id));
        }

        return (await SnapshotAsync(locale, cancellationToken))
            .FirstOrDefault(item => item.Detail.Id == id)?.Detail;
    }

    public async Task<IReadOnlyList<ProjectAssociation>> AssociationsAsync(
        string locale,
        CancellationToken cancellationToken)
    {
        ValidateLocale(locale);
        return (await SnapshotAsync(locale, cancellationToken))
            .Select(item => new ProjectAssociation(
                item.Detail.Id,
                item.Detail.Title,
                item.SourceDocumentId))
            .ToArray();
    }

    public async Task<IReadOnlyList<ProjectQueryItem>> SnapshotAsync(
        string locale,
        CancellationToken cancellationToken)
    {
        ValidateLocale(locale);
        return (await ResolveAsync(cancellationToken))
            .OrderBy(item => item.Record.Id, StringComparer.Ordinal)
            .Select(item =>
            {
                var record = item.Record;
                var content = Localize(record, locale);
                return new ProjectQueryItem(
                    new PublicProjectDetail(
                        record.Id,
                        content.Title,
                        content.Summary,
                        record.Href,
                        content.Detail,
                        record.Technologies),
                    item.SourceDocumentId);
            })
            .ToArray();
    }

    private static void ValidateLocale(string locale)
    {
        if (!ProjectRules.IsValidLocale(locale))
        {
            throw new ArgumentException("Invalid locale.", nameof(locale));
        }
    }

    private static LocalizedProject Localize(ProjectRecord project, string locale) =>
        locale == "es" ? project.Spanish : project.English;

    private async Task<IReadOnlyList<ResolvedProject>> ResolveAsync(CancellationToken cancellationToken)
    {
        var resolved = catalog.Records
            .Where(project => project.Published)
            .Select(project => new ResolvedProject(project, null))
            .ToDictionary(project => project.Record.Id, StringComparer.Ordinal);
        if (published is null)
        {
            return resolved.Values.ToArray();
        }

        var dynamic = await published.ListAsync(cancellationToken);
        if (dynamic.Count > ProjectRules.MaximumPublishedProjects ||
            dynamic.Any(item => item.SourceDocumentId == Guid.Empty) ||
            dynamic.Select(item => item.Metadata.Id).Distinct(StringComparer.Ordinal).Count() != dynamic.Count)
        {
            throw new InvalidOperationException("Invalid published project catalog.");
        }

        foreach (var project in dynamic)
        {
            resolved[project.Metadata.Id] = new ResolvedProject(
                project.Metadata.ToPublishedRecord(),
                project.SourceDocumentId);
        }

        if (resolved.Count(project => project.Value.Record.Published) > ProjectRules.MaximumPublishedProjects)
        {
            throw new InvalidOperationException("Published project catalog exceeds its limit.");
        }

        return resolved.Values.ToArray();
    }

    private sealed record ResolvedProject(ProjectRecord Record, Guid? SourceDocumentId);
}
