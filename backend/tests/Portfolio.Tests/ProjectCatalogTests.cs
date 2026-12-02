using Portfolio.Application.Projects;
using Portfolio.Domain.Projects;
using Portfolio.Infrastructure.Projects;
using Xunit;

namespace Portfolio.Tests;

public sealed class ProjectCatalogTests
{
    private static ProjectRecord Sample(string id = "sample", bool published = true) =>
        new(id, published, new("English title", "English summary", "English detail"),
            new("Spanish title", "Spanish summary", "Spanish detail"), ["React"], "https://example.com/");

    [Fact]
    public void QueriesReturnPublishedLocalizedRecordsInStableOrder()
    {
        var queries = new ProjectQueries(new ProjectCatalog([Sample("z-last"), Sample("draft", false), Sample("a-first")]));
        var list = queries.List("es");
        Assert.Equal("es", list.Locale);
        Assert.Equal(new[] { "a-first", "z-last" }, list.Projects.Select(project => project.Id));
        Assert.All(list.Projects, project => Assert.Equal("Spanish title", project.Title));
        Assert.Equal("English summary", queries.List("en").Projects[0].Summary);
        var detail = Assert.IsType<PublicProjectDetail>(queries.Get("a-first", "es"));
        Assert.Equal("Spanish detail", detail.Detail);
        Assert.Equal("React", Assert.Single(detail.Technologies));
        Assert.Equal("https://example.com/", detail.Href);
        Assert.Null(queries.Get("draft", "en"));
        Assert.Null(queries.Get("missing", "en"));
        Assert.Empty(new ProjectQueries(new ProjectCatalog([])).List("en").Projects);
    }

    [Fact]
    public void RejectsInvalidQueries()
    {
        var queries = new ProjectQueries(new ProjectCatalog([Sample()]));
        Assert.Throws<ArgumentException>(() => queries.List("fr"));
        Assert.Throws<ArgumentException>(() => queries.Get("sample", "fr"));
        Assert.Throws<ArgumentException>(() => queries.Get("invalid id", "en"));
    }

    [Fact]
    public void CatalogRejectsInvalidRecordsAndDuplicates()
    {
        var sample = Sample();
        ProjectRecord[] invalid =
        [
            sample with { Id = "" },
            sample with { Id = "UPPER" },
            sample with { Id = new string('a', 65) },
            sample with { Id = "-invalid" },
            sample with { Id = "invalid-" },
            sample with { Id = "invalid--slug" },
            sample with { English = new("", "Summary", "Detail") },
            sample with { Spanish = new("Title", new string('a', 401), "Detail") },
            sample with { English = new("Title", "Summary", new string('a', 4001)) },
            sample with { Technologies = [] },
            sample with { Technologies = Enumerable.Repeat("React", 13).ToArray() },
            sample with { Technologies = [""] },
            sample with { Href = "http://example.com" },
            sample with { Href = "not-a-url" }
        ];
        foreach (var record in invalid)
        {
            Assert.Throws<ArgumentException>(() => new ProjectCatalog([record]));
        }

        Assert.Throws<ArgumentException>(() => new ProjectCatalog([sample, sample]));
        Assert.Throws<ArgumentException>(() => new ProjectCatalog(
            Enumerable.Range(0, 51).Select(index => Sample($"sample-{index}"))));
    }

    [Fact]
    public void CatalogCopiesMutableInputsAndContainsOnlyApprovedSeed()
    {
        string[] technologies = ["React"];
        var records = new List<ProjectRecord> { Sample() with { Technologies = technologies } };
        var queries = new ProjectQueries(new ProjectCatalog(records));
        records.Clear();
        technologies[0] = "Changed";
        Assert.Equal("React", Assert.Single(queries.Get("sample", "en")!.Technologies));

        var approved = new ProjectQueries(ApprovedProjectCatalog.Create());
        var project = Assert.Single(approved.List("en").Projects);
        Assert.Equal("professional-portfolio", project.Id);
        Assert.Equal("Professional portfolio", project.Title);
        Assert.Null(project.Href);
        Assert.Equal("Portfolio profesional", Assert.Single(approved.List("es").Projects).Title);
    }
}
