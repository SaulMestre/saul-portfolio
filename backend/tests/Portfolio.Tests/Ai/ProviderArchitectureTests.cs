using System.Reflection;
using System.Xml.Linq;
using Portfolio.Application.Ai;
using Portfolio.Application.Conversations;
using Portfolio.Tests.Conversations;
using Xunit;

namespace Portfolio.Tests.Ai;

public sealed class ProviderArchitectureTests
{
    private static readonly string[] ForbiddenNamespaces =
    [
        "OpenAI", "Azure", "Anthropic", "Google", "Mistral", "Cohere", "Microsoft.Extensions.AI",
        "Microsoft.SemanticKernel", "LangChain", "System.Net.Http"
    ];

    [Theory]
    [InlineData("Domain")]
    [InlineData("Application")]
    public void PackageReferencesRespectTheProviderBoundary(string project)
    {
        var path = Path.Combine(BackendDirectory(), "src", $"Portfolio.{project}", $"Portfolio.{project}.csproj");
        var packages = XDocument.Load(path).Descendants("PackageReference").ToArray();

        if (project == "Domain")
        {
            Assert.Empty(packages);
            return;
        }

        var package = Assert.Single(packages);
        Assert.Equal("YamlDotNet", package.Attribute("Include")?.Value);
        Assert.Equal("18.1.2", package.Attribute("Version")?.Value);
    }

    [Theory]
    [InlineData(typeof(ILanguageModelProvider))]
    [InlineData(typeof(Portfolio.Domain.Projects.ProjectRules))]
    public void DomainAndApplicationAssembliesDoNotReferenceProviderSdksOrHttp(Type marker)
    {
        var references = marker.Assembly.GetReferencedAssemblies().Select(name => name.Name!).ToArray();

        Assert.DoesNotContain(references, name => ForbiddenNamespaces.Any(
            forbidden => name.StartsWith(forbidden, StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void ApplicationSourcesDoNotMentionConcreteProviders()
    {
        var directory = Path.Combine(BackendDirectory(), "src", "Portfolio.Application");
        var offenders = Directory.EnumerateFiles(directory, "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .Where(file => new[] { "openai", "gemini", "anthropic", "azure", "bedrock" }
                .Any(name => File.ReadAllText(file).Contains(name, StringComparison.OrdinalIgnoreCase)))
            .ToArray();

        Assert.Empty(offenders);
    }

    [Fact]
    public void ProductionAssembliesContainNoTestProviders()
    {
        var production = new[]
        {
            typeof(ILanguageModelProvider).Assembly,
            typeof(Portfolio.Infrastructure.Conversations.InMemoryConversationSessionStore).Assembly,
            typeof(Program).Assembly
        };

        var offenders = production.SelectMany(assembly => assembly.GetTypes())
            .Where(type => type.Name.StartsWith("Deterministic", StringComparison.Ordinal) ||
                type.Namespace?.StartsWith("Portfolio.Tests", StringComparison.Ordinal) == true)
            .ToArray();

        Assert.Empty(offenders);
    }

    [Fact]
    public async Task ServiceWorksAgainstOwnInterfacesAndAProviderCanBeSwappedWithoutChangingIt()
    {
        var first = new ConversationHarness();
        first.Retriever.Items.Add(ScriptedEvidenceRetriever.Item());
        var replacement = new DeterministicLanguageModelProvider
        {
            Behavior = (request, _) => Task.FromResult(LanguageModelResult.Success(
                AssistantAnswerKind.Supported, "Answer from another adapter.", [request.Evidence[0].Id], AiUsage.None))
        };
        var second = new ConversationHarness(replacement);
        second.Retriever.Items.Add(ScriptedEvidenceRetriever.Item());

        var a = await first.AskAsync();
        var b = await second.AskAsync();

        Assert.Equal(typeof(ConversationService), first.Service.GetType());
        Assert.Equal(typeof(ConversationService), second.Service.GetType());
        Assert.Equal(AssistantOutcome.Supported, a.Outcome);
        Assert.Equal("Answer from another adapter.", b.Answer);
        Assert.All(typeof(ConversationService).GetConstructors().Single().GetParameters(),
            parameter => Assert.True(
                parameter.ParameterType.IsInterface || parameter.ParameterType.Namespace!.StartsWith(
                    "Portfolio.Application", StringComparison.Ordinal) || parameter.ParameterType == typeof(TimeProvider),
                parameter.ParameterType.FullName));
    }

    [Fact]
    public void GenerationAndEmbeddingProvidersAreIndependentAbstractions()
    {
        var generation = typeof(ILanguageModelProvider).GetMethods().SelectMany(Types).ToArray();
        var embedding = typeof(IEmbeddingProvider).GetMethods().SelectMany(Types).ToArray();

        Assert.DoesNotContain(typeof(EmbeddingRequest), generation);
        Assert.DoesNotContain(typeof(LanguageModelRequest), embedding);
        Assert.False(typeof(ILanguageModelProvider).IsAssignableFrom(typeof(IEmbeddingProvider)));
        Assert.False(typeof(IEmbeddingProvider).IsAssignableFrom(typeof(ILanguageModelProvider)));
        var parameters = typeof(ConversationService).GetConstructors().Single().GetParameters();
        Assert.DoesNotContain(parameters, parameter => parameter.ParameterType == typeof(IEmbeddingProvider));
    }

    [Fact]
    public async Task ForeignProviderExceptionsAreTranslatedToOwnContractsWithoutLeakingMessages()
    {
        var provider = new DeterministicLanguageModelProvider
        {
            Behavior = (_, _) => throw new InvalidOperationException("vendor-specific secret detail")
        };
        var harness = new ConversationHarness(provider);
        harness.Retriever.Items.Add(ScriptedEvidenceRetriever.Item());

        var response = await harness.AskAsync();

        Assert.Equal(AssistantOutcome.Unavailable, response.Outcome);
        Assert.DoesNotContain("vendor", response.Answer ?? string.Empty, StringComparison.Ordinal);
    }

    private static IEnumerable<Type> Types(MethodInfo method) =>
        method.GetParameters().Select(parameter => parameter.ParameterType).Append(method.ReturnType)
            .SelectMany(type => type.IsGenericType ? type.GetGenericArguments().Append(type) : [type]);

    private static string BackendDirectory()
    {
        for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Portfolio.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException("Backend solution directory was not found.");
    }
}
