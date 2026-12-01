using Portfolio.Domain.Projects;

namespace Portfolio.Application.Projects;

public sealed class ProjectQueries(IProjectCatalog catalog)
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

    private static void ValidateLocale(string locale)
    {
        if (!ProjectRules.IsValidLocale(locale))
        {
            throw new ArgumentException("Invalid locale.", nameof(locale));
        }
    }

    private static LocalizedProject Localize(ProjectRecord project, string locale) =>
        locale == "es" ? project.Spanish : project.English;
}
