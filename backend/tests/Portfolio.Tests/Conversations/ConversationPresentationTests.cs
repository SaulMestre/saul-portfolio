using Portfolio.Application.Ai;
using Portfolio.Application.Conversations;
using Portfolio.Application.Knowledge;
using Portfolio.Application.Projects;
using Portfolio.Domain.Projects;
using Portfolio.Infrastructure.Projects;
using Portfolio.Tests.Ai;
using Xunit;

namespace Portfolio.Tests.Conversations;

public sealed class ConversationPresentationTests
{
    [Theory]
    [InlineData("en", "Alpha summary")]
    [InlineData("es", "Resumen de Alpha")]
    public async Task ProposedDetailIsHydratedOnlyFromThePublishedCatalog(string locale, string summary)
    {
        var harness = Harness(new LanguageModelPresentation("projectDetail", ["alpha"]), "Alpha");

        var response = await harness.AskAsync("Tell me about Alpha", locale: locale);

        var view = Assert.IsType<ProjectDetailView>(Assert.Single(response.Presentations));
        Assert.Equal(summary, view.Data.Summary);
        Assert.Equal(["React"], view.Data.Technologies);
        Assert.Equal(["alpha"], harness.Provider.LastRequest!.Projects.Select(project => project.Id));
    }

    [Fact]
    public async Task ListAndTechnologiesUseCanonicalDataForAnExplicitCatalogQuestion()
    {
        var harness = Harness(
            [new("projectList", ["beta", "alpha"]), new("technologies", ["alpha", "beta"])], "Alpha");

        var response = await harness.AskAsync("Which projects have you built?");

        var list = Assert.IsType<ProjectListView>(response.Presentations[0]);
        Assert.Equal(["beta", "alpha"], list.Data.Projects.Select(project => project.Id));
        var technologies = Assert.IsType<TechnologiesView>(response.Presentations[1]);
        Assert.Equal(["Alpha", "Beta"], technologies.Data.Projects.Select(project => project.Title));
    }

    [Theory]
    [InlineData("timeline", "alpha")]
    [InlineData("ProjectDetail", "alpha")]
    [InlineData("projectDetail", "beta")]
    [InlineData("projectDetail", "draft")]
    [InlineData("projectDetail", "missing")]
    [InlineData("projectDetail", "https://evil.test")]
    [InlineData("projectList", "alpha,draft")]
    [InlineData("projectList", "")]
    [InlineData("projectDetail", "alpha,beta")]
    public async Task UnknownForgedOrUnrelatedProposalsAreDroppedWithoutLosingTheAnswer(string kind, string ids)
    {
        var harness = Harness(new LanguageModelPresentation(kind, ids.Split(',', StringSplitOptions.RemoveEmptyEntries)), "Alpha");

        var response = await harness.AskAsync("Tell me about Alpha");

        Assert.Equal(AssistantOutcome.Supported, response.Outcome);
        Assert.NotNull(response.Answer);
        Assert.Single(response.Sources);
        Assert.Empty(response.Presentations);
    }

    [Fact]
    public async Task ProposalsAreIgnoredWhenTheAnswerIsNotGrounded()
    {
        var harness = Harness([new("projectDetail", ["alpha"])], "Alpha", AssistantAnswerKind.InsufficientKnowledge);

        Assert.Empty((await harness.AskAsync("Tell me about Alpha")).Presentations);
    }

    [Fact]
    public async Task AssociationRequiresCitedEvidenceRatherThanAnyRetrievedPassage()
    {
        var harness = Harness(new LanguageModelPresentation("projectDetail", ["beta"]), "Alpha", "Beta");

        var response = await harness.AskAsync("Tell me about Alpha");

        Assert.Equal(["alpha", "beta"], harness.Provider.LastRequest!.Projects.Select(project => project.Id));
        Assert.Empty(response.Presentations);
    }

    [Fact]
    public async Task CountAndSerializedSizeAreBounded()
    {
        var detail = new string('\u00f1', 4000);
        var catalog = new ProjectCatalog(
            Enumerable.Range(0, 13).Select(index =>
                Record($"alpha-{index}", $"Alpha {index}", detail)));
        var resolver = new ConversationPresentationResolver(new ProjectQueries(catalog));
        var question = ConversationQuestion.Read("Which projects are there?");
        var ids = Enumerable.Range(0, 13).Select(index => $"alpha-{index}").ToArray();

        var accepted = resolver.Resolve(question, "en", [],
            [new("projectList", ids[..12]), new("technologies", ids[..12])]);
        Assert.Equal(2, accepted.Count);
        Assert.Empty(resolver.Resolve(question, "en", [],
            [new("projectList", ids)]));
    }

    [Fact]
    public async Task PublishedProjectIsEligibleFromItsCitedSourceDocument()
    {
        var sourceDocumentId = Guid.NewGuid();
        var reader = new PublishedProjectReader(new(sourceDocumentId));
        var resolver = new ConversationPresentationResolver(
            new ProjectQueries(new ProjectCatalog([]), reader));
        var evidence = new PublishedKnowledgeItem(
            Guid.NewGuid(),
            sourceDocumentId,
            Guid.NewGuid(),
            "Generic project document",
            "en",
            "Approved body without the project title.");
        var question = ConversationQuestion.Read("Tell me about the document");

        var eligible = await resolver.EligibleAsync(
            question, "en", [evidence], CancellationToken.None);

        Assert.Equal("imported-project", Assert.Single(eligible).Id);
        reader.Projects = [];
        Assert.Empty(await resolver.EligibleAsync(
            question, "en", [evidence], CancellationToken.None));
    }

    private static ConversationHarness Harness(LanguageModelPresentation proposal, params string[] evidence) =>
        Harness([proposal], evidence);

    private static ConversationHarness Harness(IReadOnlyList<LanguageModelPresentation> proposals, string evidence,
        AssistantAnswerKind kind = AssistantAnswerKind.Supported) => Harness(proposals, [evidence], kind);

    private static ConversationHarness Harness(IReadOnlyList<LanguageModelPresentation> proposals, string[] evidence,
        AssistantAnswerKind kind = AssistantAnswerKind.Supported)
    {
        var catalog = new ProjectCatalog(
            [Record("alpha", "Alpha"), Record("beta", "Beta"), Record("draft", "Draft") with { Published = false }]);
        var harness = new ConversationHarness(
            new DeterministicLanguageModelProvider
            {
                Behavior = (request, _) => Task.FromResult(LanguageModelResult.Success(
                    kind, "Grounded", [request.Evidence[0].Id], AiUsage.None, proposals))
            },
            presentations: new ConversationPresentationResolver(new ProjectQueries(catalog)));
        harness.Retriever.Items.AddRange(evidence.Select(title => ScriptedEvidenceRetriever.Item(title)));
        return harness;
    }

    private static ProjectRecord Record(string id, string title, string detail = "Detail") => new(id, true,
        new LocalizedProject(title, $"{title} summary", detail),
        new LocalizedProject(title, $"Resumen de {title}", detail), ["React"]);

    private sealed class PublishedProjectReader : IPublishedProjectReader
    {
        public PublishedProjectReader(SourceProject project)
        {
            Projects =
            [
                new PublishedProject(
                    new(
                        "imported-project",
                        new("Imported Project", "Summary", "Detail"),
                        new("Proyecto importado", "Resumen", "Detalle"),
                        [".NET"]),
                    project.DocumentId)
            ];
        }

        public IReadOnlyList<PublishedProject> Projects { get; set; }

        public Task<IReadOnlyList<PublishedProject>> ListAsync(CancellationToken cancellationToken) =>
            Task.FromResult(Projects);
    }

    private sealed record SourceProject(Guid DocumentId);
}
