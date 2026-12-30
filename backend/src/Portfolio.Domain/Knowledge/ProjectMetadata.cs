using Portfolio.Domain.Projects;

namespace Portfolio.Domain.Knowledge;

public sealed record ProjectMetadata
{
    public ProjectMetadata(
        string id,
        LocalizedProject english,
        LocalizedProject spanish,
        IReadOnlyList<string> technologies,
        string? href = null)
    {
        if (english is null || spanish is null || technologies is null)
        {
            throw new ArgumentException("Project metadata is incomplete.");
        }

        var record = new ProjectRecord(
            id,
            true,
            english,
            spanish,
            technologies,
            href);
        ProjectRules.Validate(record);
        Id = id;
        English = english;
        Spanish = spanish;
        Technologies = Array.AsReadOnly(technologies.ToArray());
        Href = href;
    }

    public string Id { get; }
    public LocalizedProject English { get; }
    public LocalizedProject Spanish { get; }
    public IReadOnlyList<string> Technologies { get; }
    public string? Href { get; }

    public ProjectRecord ToPublishedRecord() => new(
        Id,
        true,
        English,
        Spanish,
        Technologies,
        Href);
}
