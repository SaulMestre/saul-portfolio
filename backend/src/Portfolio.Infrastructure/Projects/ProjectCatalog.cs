using Portfolio.Application.Projects;
using Portfolio.Domain.Projects;

namespace Portfolio.Infrastructure.Projects;

public sealed class ProjectCatalog : IProjectCatalog
{
    public ProjectCatalog(IEnumerable<ProjectRecord> records)
    {
        var snapshot = records.ToArray();
        foreach (var record in snapshot)
        {
            ProjectRules.Validate(record);
        }

        if (snapshot.Select(record => record.Id).Distinct(StringComparer.Ordinal).Count() != snapshot.Length ||
            snapshot.Count(record => record.Published) > ProjectRules.MaximumPublishedProjects)
        {
            throw new ArgumentException("Invalid project catalog.", nameof(records));
        }

        Records = Array.AsReadOnly(snapshot.Select(record => record with
        {
            Technologies = Array.AsReadOnly(record.Technologies.ToArray())
        }).ToArray());
    }

    public IReadOnlyList<ProjectRecord> Records { get; }
}
