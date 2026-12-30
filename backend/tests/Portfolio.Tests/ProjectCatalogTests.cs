using Portfolio.Application.Projects;
using Portfolio.Domain.Knowledge;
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

    [Fact]
    public async Task PublishedProjectsMergeOverrideAndOrderWithoutPerProjectCodeChanges()
    {
        var reader = new FakePublishedProjectReader(
            new PublishedProject(Metadata("sample", "Published title"), Guid.NewGuid()),
            new PublishedProject(Metadata("new-project", "Imported title"), Guid.NewGuid()));
        var queries = new ProjectQueries(
            new ProjectCatalog([Sample("sample"), Sample("legacy")]),
            reader);

        var list = await queries.ListAsync("en", CancellationToken.None);

        Assert.Equal(["legacy", "new-project", "sample"], list.Projects.Select(project => project.Id));
        Assert.Equal("Imported title", list.Projects[1].Title);
        Assert.Equal("Published title", list.Projects[2].Title);
    }

    [Fact]
    public async Task UnconfiguredAndFailingPublishedReadersBehaveExplicitly()
    {
        var fallback = new ProjectQueries(new ProjectCatalog([Sample()]));
        Assert.Equal("sample", Assert.Single((await fallback.ListAsync("en", CancellationToken.None)).Projects).Id);

        var failing = new ProjectQueries(
            new ProjectCatalog([Sample()]),
            new FakePublishedProjectReader(new InvalidOperationException("synthetic read failure")));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => failing.ListAsync("en", CancellationToken.None));
    }

    [Fact]
    public async Task PublishedProjectsAreBoundedToFifty()
    {
        var projects = Enumerable.Range(0, 51)
            .Select(index => new PublishedProject(
                Metadata($"published-{index}", $"Project {index}"),
                Guid.NewGuid()))
            .ToArray();
        var queries = new ProjectQueries(new ProjectCatalog([]), new FakePublishedProjectReader(projects));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => queries.ListAsync("en", CancellationToken.None));
    }

    private static ProjectMetadata Metadata(string id, string title) => new(
        id,
        new(title, "Summary", "Detail"),
        new(title, "Resumen", "Detalle"),
        ["React"]);

    private sealed class FakePublishedProjectReader : IPublishedProjectReader
    {
        private readonly IReadOnlyList<PublishedProject> projects = [];
        private readonly Exception? failure;

        public FakePublishedProjectReader(params PublishedProject[] projects) => this.projects = projects;

        public FakePublishedProjectReader(Exception failure) =>
            this.failure = failure;

        public Task<IReadOnlyList<PublishedProject>> ListAsync(CancellationToken cancellationToken) =>
            failure is null
                ? Task.FromResult(projects)
                : Task.FromException<IReadOnlyList<PublishedProject>>(failure);
    }
}
