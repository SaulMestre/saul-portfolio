namespace Portfolio.Application.Projects;

public sealed record PublicProjectSummary(string Id, string Title, string Summary, string? Href);

public sealed record PublicProjectDetail(
    string Id,
    string Title,
    string Summary,
    string? Href,
    string Detail,
    IReadOnlyList<string> Technologies);

public sealed record ProjectListResult(string Locale, IReadOnlyList<PublicProjectSummary> Projects);
