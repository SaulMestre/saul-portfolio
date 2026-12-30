using Portfolio.Domain.Knowledge;
using Portfolio.Domain.Projects;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace Portfolio.Application.Knowledge;

public sealed class InvalidProjectMetadataException(string message, Exception? inner = null)
    : ArgumentException(message, inner);

public static class ProjectFrontmatter
{
    private const int MaximumDepth = 8;
    private const int MaximumNodes = 256;
    private const int MaximumScalarLength = 32768;

    public static ProjectFrontmatterResult Parse(string content)
    {
        if (!content.StartsWith("---\n", StringComparison.Ordinal) ||
            !TryFindClosingDelimiter(content, out var yamlEnd, out var bodyStart))
        {
            return ProjectFrontmatterResult.None;
        }

        var yaml = content[4..yamlEnd];
        if (!ContainsTopLevelProject(yaml))
        {
            return ProjectFrontmatterResult.None;
        }

        if (yaml.Length > MaximumScalarLength)
        {
            throw Invalid("Project metadata YAML is too large.");
        }

        YamlStream stream;
        try
        {
            stream = new YamlStream();
            stream.Load(new StringReader(yaml));
        }
        catch (YamlException exception)
        {
            throw new InvalidProjectMetadataException("Invalid project metadata YAML.", exception);
        }

        if (stream.Documents.Count > 1)
        {
            throw Invalid("Project metadata must contain one YAML document.");
        }

        if (stream.Documents.Count == 0 || stream.Documents[0].RootNode is not YamlMappingNode root)
        {
            return ProjectFrontmatterResult.None;
        }

        ValidateBounds(root);
        if (!TryGet(root, "project", out var projectNode))
        {
            return ProjectFrontmatterResult.None;
        }

        if (projectNode is not YamlMappingNode project || !HasOnly(project, [
                "id", "title", "summary", "detail", "technologies", "href"]))
        {
            throw Invalid("Project metadata must be a mapping with supported fields.");
        }

        try
        {
            var title = Localized(project, "title");
            var summary = Localized(project, "summary");
            var detail = Localized(project, "detail");
            var metadata = new ProjectMetadata(
                Scalar(Required(project, "id")),
                new LocalizedProject(title.English, summary.English, detail.English),
                new LocalizedProject(title.Spanish, summary.Spanish, detail.Spanish),
                Technologies(project),
                OptionalScalar(project, "href"));
            if (string.IsNullOrWhiteSpace(content[bodyStart..]))
            {
                throw Invalid("Project metadata requires a knowledge body.");
            }

            return new ProjectFrontmatterResult(metadata, bodyStart);
        }
        catch (ArgumentException exception) when (exception is not InvalidProjectMetadataException)
        {
            throw Invalid("Project metadata values are invalid.", exception);
        }
    }

    private static bool TryFindClosingDelimiter(string content, out int yamlEnd, out int bodyStart)
    {
        var lineStart = 4;
        while (lineStart <= content.Length)
        {
            var lineEnd = content.IndexOf('\n', lineStart);
            if (lineEnd < 0)
            {
                lineEnd = content.Length;
            }

            if (content.AsSpan(lineStart, lineEnd - lineStart).SequenceEqual("---"))
            {
                yamlEnd = lineStart;
                bodyStart = lineEnd < content.Length ? lineEnd + 1 : lineEnd;
                return true;
            }

            if (lineEnd == content.Length)
            {
                break;
            }

            lineStart = lineEnd + 1;
        }

        yamlEnd = bodyStart = 0;
        return false;
    }

    private static void ValidateBounds(YamlNode node, int depth = 0)
    {
        if (depth > MaximumDepth)
        {
            throw Invalid("Project metadata YAML is too deeply nested.");
        }

        var nodes = new HashSet<YamlNode>(ReferenceEqualityComparer.Instance);
        var pending = new Stack<(YamlNode Node, int Depth)>();
        pending.Push((node, depth));
        while (pending.TryPop(out var current))
        {
            if (current.Depth > MaximumDepth || !nodes.Add(current.Node) || nodes.Count > MaximumNodes)
            {
                throw Invalid("Project metadata YAML exceeds its complexity limit.");
            }

            switch (current.Node)
            {
                case YamlScalarNode scalar:
                    if ((scalar.Value?.Length ?? 0) > MaximumScalarLength)
                    {
                        throw Invalid("Project metadata YAML scalar is too large.");
                    }
                    break;
                case YamlSequenceNode sequence:
                    foreach (var item in sequence.Children)
                    {
                        pending.Push((item, current.Depth + 1));
                    }
                    break;
                case YamlMappingNode mapping:
                    foreach (var (key, value) in mapping.Children)
                    {
                        pending.Push((key, current.Depth + 1));
                        pending.Push((value, current.Depth + 1));
                    }
                    break;
                default:
                    throw Invalid("Project metadata YAML aliases are not supported.");
            }
        }
    }

    private static LocalizedValue Localized(YamlMappingNode project, string field)
    {
        if (Required(project, field) is not YamlMappingNode localized ||
            !HasOnly(localized, ["en", "es"]))
        {
            throw Invalid($"Project metadata field '{field}' must contain en and es.");
        }

        return new(
            Scalar(Required(localized, "en")),
            Scalar(Required(localized, "es")));
    }

    private static string[] Technologies(YamlMappingNode project)
    {
        if (Required(project, "technologies") is not YamlSequenceNode sequence)
        {
            throw Invalid("Project metadata technologies must be a list.");
        }

        return sequence.Children.Select(Scalar).ToArray();
    }

    private static bool HasOnly(YamlMappingNode mapping, IReadOnlyList<string> allowed)
    {
        var names = mapping.Children.Select(pair => ScalarKey(pair.Key)).ToArray();
        return names.All(allowed.Contains) &&
            names.Distinct(StringComparer.Ordinal).Count() == names.Length;
    }

    private static YamlNode Required(YamlMappingNode mapping, string name) =>
        TryGet(mapping, name, out var value)
            ? value
            : throw Invalid($"Project metadata field '{name}' is required.");

    private static string? OptionalScalar(YamlMappingNode mapping, string name) =>
        TryGet(mapping, name, out var value) ? Scalar(value) : null;

    private static bool TryGet(YamlMappingNode mapping, string name, out YamlNode value)
    {
        foreach (var (key, item) in mapping.Children)
        {
            if (ScalarKey(key) == name)
            {
                value = item;
                return true;
            }
        }

        value = null!;
        return false;
    }

    private static string ScalarKey(YamlNode node) => node is YamlScalarNode scalar
        ? scalar.Value ?? throw Invalid("Project metadata keys must be scalar.")
        : throw Invalid("Project metadata keys must be scalar.");

    private static string Scalar(YamlNode node) => node is YamlScalarNode scalar &&
        !string.IsNullOrEmpty(scalar.Value)
            ? scalar.Value
            : throw Invalid("Project metadata values must be nonempty scalar strings.");

    private static bool ContainsTopLevelProject(string yaml) =>
        yaml.Split('\n').Any(line => line.StartsWith("project:", StringComparison.Ordinal));

    private static InvalidProjectMetadataException Invalid(string message, Exception? inner = null) =>
        new(message, inner);

    private sealed record LocalizedValue(string English, string Spanish);
}

public sealed record ProjectFrontmatterResult(ProjectMetadata? Project, int ContentStartOffset)
{
    public static readonly ProjectFrontmatterResult None = new(null, 0);
}
