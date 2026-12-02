using System.Text.RegularExpressions;

namespace Portfolio.Domain.Projects;

public static partial class ProjectRules
{
    public const int MaximumPublishedProjects = 50;

    public static bool IsValidId(string? id) =>
        id is { Length: > 0 and <= 64 } && SlugPattern().IsMatch(id);

    public static bool IsValidLocale(string? locale) => locale is "en" or "es";

    public static void Validate(ProjectRecord project)
    {
        if (!IsValidId(project.Id) ||
            !IsValidContent(project.English) ||
            !IsValidContent(project.Spanish) ||
            project.Technologies.Count is < 1 or > 12 ||
            project.Technologies.Any(technology => !IsValidText(technology, 64)) ||
            !IsValidDestination(project.Href))
        {
            throw new ArgumentException("Invalid project catalog record.", nameof(project));
        }
    }

    private static bool IsValidContent(LocalizedProject content) =>
        IsValidText(content.Title, 120) &&
        IsValidText(content.Summary, 400) &&
        IsValidText(content.Detail, 4000);

    private static bool IsValidText(string text, int maximumLength) =>
        !string.IsNullOrWhiteSpace(text) && text.Length <= maximumLength;

    private static bool IsValidDestination(string? href) =>
        href is null ||
        (Uri.TryCreate(href, UriKind.Absolute, out var uri) &&
            uri.Scheme == Uri.UriSchemeHttps && uri.UserInfo.Length == 0 &&
            uri.Host.Length > 0);

    [GeneratedRegex(@"\A[a-z0-9]+(?:-[a-z0-9]+)*\z", RegexOptions.CultureInvariant)]
    private static partial Regex SlugPattern();
}
