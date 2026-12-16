using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Portfolio.Api.Conversations;
using Portfolio.Application.Conversations;
using Portfolio.Application.Knowledge;
using Portfolio.Infrastructure.Knowledge;
using Xunit;

namespace Portfolio.Tests.Conversations;

public sealed class ConversationRegistrationTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("invalid")]
    public void MissingOrInvalidReadConnectionDoesNotRegisterPublicReader(string? connection)
    {
        var services = new ServiceCollection();
        services.AddConversation(Configuration(connection));
        using var provider = services.BuildServiceProvider();

        Assert.Null(provider.GetService<IPublishedKnowledgeReader>());
        Assert.Null(provider.GetService<IEvidenceRetriever>());
        Assert.False(provider.GetRequiredService<ConversationAvailability>().IsAvailable);
    }

    [Fact]
    public void PublishedReaderHasSeparateDataSourceFromAdministration()
    {
        var services = new ServiceCollection();
        services.AddSingleton(_ => NpgsqlDataSource.Create(
            "Host=localhost;Database=synthetic;Username=synthetic_operator"));
        services.AddConversation(Configuration("Host=localhost;Database=synthetic;Username=synthetic_reader"));
        using var provider = services.BuildServiceProvider();

        Assert.IsType<PostgresPublishedKnowledgeReader>(provider.GetRequiredService<IPublishedKnowledgeReader>());
        Assert.IsType<LexicalEvidenceRetriever>(provider.GetRequiredService<IEvidenceRetriever>());
        Assert.Contains("synthetic_operator", provider.GetRequiredService<NpgsqlDataSource>().ConnectionString,
            StringComparison.Ordinal);
        Assert.False(provider.GetRequiredService<ConversationAvailability>().IsAvailable);
    }

    private static IConfiguration Configuration(string? connection) =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Knowledge:PublishedReadConnection"] = connection
        }).Build();
}
