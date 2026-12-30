using Portfolio.Domain.Knowledge;

namespace Portfolio.Application.Projects;

public sealed record PublishedProject(ProjectMetadata Metadata, Guid SourceDocumentId);

public interface IPublishedProjectReader
{
    Task<IReadOnlyList<PublishedProject>> ListAsync(CancellationToken cancellationToken);
}
