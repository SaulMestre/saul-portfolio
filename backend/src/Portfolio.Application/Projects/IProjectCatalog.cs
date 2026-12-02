using Portfolio.Domain.Projects;

namespace Portfolio.Application.Projects;

public interface IProjectCatalog
{
    IReadOnlyList<ProjectRecord> Records { get; }
}
