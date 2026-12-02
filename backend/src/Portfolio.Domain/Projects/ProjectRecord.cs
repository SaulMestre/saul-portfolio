namespace Portfolio.Domain.Projects;

public sealed record LocalizedProject(string Title, string Summary, string Detail);

public sealed record ProjectRecord(
    string Id,
    bool Published,
    LocalizedProject English,
    LocalizedProject Spanish,
    IReadOnlyList<string> Technologies,
    string? Href = null);
