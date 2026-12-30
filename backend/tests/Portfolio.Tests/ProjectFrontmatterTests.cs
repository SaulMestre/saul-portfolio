using System.Text;
using Portfolio.Application.Knowledge;
using Portfolio.Domain.Knowledge;
using Xunit;

namespace Portfolio.Tests;

public sealed class ProjectFrontmatterTests
{
    private const string ValidMetadata = """
        ---
        project:
          id: sample-project
          title:
            en: Sample Project
            es: Proyecto de ejemplo
          summary:
            en: Public summary
            es: Resumen público
          detail:
            en: Public detail
            es: Detalle público
          technologies:
            - TypeScript
            - PostgreSQL
          href: https://example.com/sample-project
        ---

        # Approved body
        """;

    [Fact]
    public async Task ImportsBilingualMetadataAndPreservesOriginalBodyOffset()
    {
        var request = new KnowledgeImportRequest(
            Guid.NewGuid(), Guid.NewGuid(), "Synthetic", "en", "synthetic", "sample.md");
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(ValidMetadata));

        var revision = await KnowledgeDocumentImport.ReadAsync(request, input, CancellationToken.None);

        var project = Assert.IsType<ProjectMetadata>(revision.Project);
        Assert.Equal("sample-project", project.Id);
        Assert.Equal("Proyecto de ejemplo", project.Spanish.Title);
        Assert.Equal(["TypeScript", "PostgreSQL"], project.Technologies);
        Assert.Equal(
            ValidMetadata.IndexOf("# Approved body", StringComparison.Ordinal) - 1,
            revision.ContentStartOffset);
        Assert.DoesNotContain("project:", revision.IndexableContent);
    }

    [Theory]
    [InlineData("project:\n  id: sample", "project metadata")]
    [InlineData("project:\n  id: UPPER", "project metadata")]
    [InlineData("project:\n  id: sample\n  id: duplicate", "project metadata")]
    [InlineData("project:\n  id: sample\n  unknown: value", "project metadata")]
    [InlineData("project:\n  id: sample\n  title: wrong", "project metadata")]
    public async Task RejectsInvalidPresentProjectMetadata(string frontmatter, string expected)
    {
        var request = new KnowledgeImportRequest(
            Guid.NewGuid(), Guid.NewGuid(), "Synthetic", "en", "synthetic", "sample.md");
        using var input = new MemoryStream(Encoding.UTF8.GetBytes($"---\n{frontmatter}\n---\n# Body"));

        var error = await Assert.ThrowsAsync<InvalidProjectMetadataException>(() =>
            KnowledgeDocumentImport.ReadAsync(request, input, CancellationToken.None));

        Assert.Contains(expected, error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("# Ordinary Markdown")]
    [InlineData("---\nname: ordinary\n---\n# Body")]
    [InlineData("---\nproject-without-colon\n---\n# Body")]
    [InlineData("---\nproject:\n")]
    public async Task KeepsDocumentsWithoutAClosedProjectBlockAsOrdinaryKnowledge(string content)
    {
        var request = new KnowledgeImportRequest(
            Guid.NewGuid(), Guid.NewGuid(), "Synthetic", "en", "synthetic", "sample.md");
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(content));

        var revision = await KnowledgeDocumentImport.ReadAsync(request, input, CancellationToken.None);

        Assert.Null(revision.Project);
        Assert.Equal(0, revision.ContentStartOffset);
        Assert.Equal(content, revision.IndexableContent);
    }

    [Fact]
    public async Task DoesNotReadProjectMetadataFromPlainText()
    {
        var request = new KnowledgeImportRequest(
            Guid.NewGuid(), Guid.NewGuid(), "Synthetic", "en", "synthetic", "sample.txt");
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(ValidMetadata));

        var revision = await KnowledgeDocumentImport.ReadAsync(request, input, CancellationToken.None);

        Assert.Null(revision.Project);
        Assert.Equal(0, revision.ContentStartOffset);
    }

    [Fact]
    public async Task RejectsProjectMetadataWithoutAKnowledgeBody()
    {
        var request = new KnowledgeImportRequest(
            Guid.NewGuid(), Guid.NewGuid(), "Synthetic", "en", "synthetic", "sample.md");
        var content = ValidMetadata[..ValidMetadata.IndexOf("# Approved body", StringComparison.Ordinal)];
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(content));

        await Assert.ThrowsAsync<InvalidProjectMetadataException>(() =>
            KnowledgeDocumentImport.ReadAsync(request, input, CancellationToken.None));
    }

    [Fact]
    public async Task RejectsBoundedFrontmatterComplexity()
    {
        var deep = "project:\n  id: sample\n  deep:\n" + string.Concat(
            Enumerable.Range(0, 20).Select(depth =>
                $"{new string(' ', (depth + 2) * 2)}child{depth}:\n")) +
            $"{new string(' ', 44)}value";
        var request = new KnowledgeImportRequest(
            Guid.NewGuid(), Guid.NewGuid(), "Synthetic", "en", "synthetic", "sample.md");
        using var input = new MemoryStream(Encoding.UTF8.GetBytes($"---\n{deep}\n---\n# Body"));

        await Assert.ThrowsAsync<InvalidProjectMetadataException>(() =>
            KnowledgeDocumentImport.ReadAsync(request, input, CancellationToken.None));
    }
}
