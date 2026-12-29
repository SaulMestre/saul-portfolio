using Microsoft.Extensions.Logging;
using Npgsql;
using Portfolio.Api.Conversations;
using Portfolio.Application.Ai;
using Portfolio.Application.Conversations;
using Portfolio.Application.Knowledge;
using Portfolio.Tests.Ai;
using Xunit;

namespace Portfolio.Tests.Conversations;

public sealed class ConversationFailureDiagnosticsTests
{
    [Theory]
    [InlineData("42501", "database_permission_denied")]
    [InlineData("28P01", "database_authentication_failed")]
    [InlineData("42P01", "database_schema_incompatible")]
    [InlineData("42883", "database_schema_incompatible")]
    [InlineData("22000", "database_data_invalid")]
    [InlineData("XX000", "database_query_failed")]
    public void DatabaseErrorsUseOnlyAllowlistedReasonCodes(string sqlState, string expected)
    {
        var logger = new RecordingLogger();
        var diagnostics = new ConversationFailureLogger(logger);

        diagnostics.RetrievalFailed(ConversationFailureStage.SemanticSearch,
            new PostgresException("synthetic-secret", "ERROR", "ERROR", sqlState));

        Assert.Contains("SemanticSearch", Assert.Single(logger.Messages), StringComparison.Ordinal);
        Assert.Contains(expected, logger.Messages[0], StringComparison.Ordinal);
        Assert.DoesNotContain("synthetic-secret", logger.Messages[0], StringComparison.Ordinal);
        Assert.Null(Assert.Single(logger.Exceptions));
    }

    [Fact]
    public void UnknownExceptionsAndProviderFailuresNeverLogRawDetails()
    {
        var logger = new RecordingLogger();
        var diagnostics = new ConversationFailureLogger(logger);

        diagnostics.RetrievalFailed(ConversationFailureStage.LexicalSearch,
            new InvalidOperationException("synthetic-connection-string"));
        diagnostics.Failure(ConversationFailureStage.LanguageModel,
            new AiProviderFailure(AiProviderFailureKind.InvalidResponse, UpstreamStatus: 503));

        Assert.Contains("retrieval_failed", logger.Messages[0], StringComparison.Ordinal);
        Assert.Contains("InvalidResponse", logger.Messages[1], StringComparison.Ordinal);
        Assert.Contains("503", logger.Messages[1], StringComparison.Ordinal);
        Assert.All(logger.Messages, message =>
            Assert.DoesNotContain("synthetic", message, StringComparison.Ordinal));
        Assert.All(logger.Exceptions, exception => Assert.Null(exception));
    }

    [Fact]
    public void TransportAndTimeoutFailuresHaveDistinctSafeReasons()
    {
        var logger = new RecordingLogger();
        var diagnostics = new ConversationFailureLogger(logger);

        diagnostics.RetrievalFailed(ConversationFailureStage.LexicalSearch, new NpgsqlException("synthetic-secret"));
        diagnostics.RetrievalFailed(ConversationFailureStage.LexicalSearch, new TimeoutException("synthetic-secret"));

        Assert.Contains("database_connection_or_transport_failed", logger.Messages[0], StringComparison.Ordinal);
        Assert.Contains("retrieval_timeout", logger.Messages[1], StringComparison.Ordinal);
        Assert.All(logger.Exceptions, exception => Assert.Null(exception));
        Assert.All(logger.Messages, message =>
            Assert.DoesNotContain("synthetic-secret", message, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(false, ConversationFailureStage.LexicalSearch)]
    [InlineData(true, ConversationFailureStage.SemanticSearch)]
    public async Task HybridRetrievalReportsTheFailingStageWithoutChangingThePublicOutcome(
        bool semanticFailure, ConversationFailureStage expectedStage)
    {
        var diagnostics = new RecordingDiagnostics();
        var lexical = new PublishedKnowledgeQueries(new LexicalReader(semanticFailure));
        var semantic = new SemanticReader();
        var embedding = new DeterministicEmbeddingProvider(new EmbeddingModelDescriptor("synthetic", "v1", 3));
        var retriever = new HybridEvidenceRetriever(lexical, semantic, new EmbeddingGenerator(embedding), diagnostics);
        var harness = new ConversationHarness(retriever: retriever, diagnostics: diagnostics);

        var response = await harness.AskAsync();

        Assert.Equal(AssistantOutcome.Unavailable, response.Outcome);
        Assert.Equal(expectedStage, Assert.Single(diagnostics.RetrievalStages));
        Assert.Equal(0, harness.Provider.Calls);
        Assert.DoesNotContain("synthetic-secret", System.Text.Json.JsonSerializer.Serialize(response),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task EmbeddingFailureIsLoggedButPreservesLexicalFallback()
    {
        var diagnostics = new RecordingDiagnostics();
        var retriever = new HybridEvidenceRetriever(new PublishedKnowledgeQueries(new LexicalReader(true)),
            new SemanticReader(), new EmbeddingGenerator(new FailedEmbeddingProvider()), diagnostics);

        var result = await retriever.RetrieveAsync(new ContextualQuery("question", "en"), 5, default);

        Assert.Single(result);
        Assert.Equal((ConversationFailureStage.Embedding, AiProviderFailureKind.Misconfigured),
            Assert.Single(diagnostics.Failures));
        Assert.Empty(diagnostics.RetrievalStages);
    }

    [Theory]
    [InlineData(AiProviderFailureKind.Misconfigured, AssistantOutcome.Unavailable)]
    [InlineData(AiProviderFailureKind.InvalidRequest, AssistantOutcome.Unavailable)]
    [InlineData(AiProviderFailureKind.InvalidResponse, AssistantOutcome.Unavailable)]
    [InlineData(AiProviderFailureKind.RateLimited, AssistantOutcome.Busy)]
    [InlineData(AiProviderFailureKind.Timeout, AssistantOutcome.Timeout)]
    public async Task ProviderFailureKindIsPreservedOnlyInDiagnostics(
        AiProviderFailureKind kind, AssistantOutcome outcome)
    {
        var diagnostics = new RecordingDiagnostics();
        var harness = new ConversationHarness(new DeterministicLanguageModelProvider
        {
            Behavior = (_, _) => Task.FromResult(LanguageModelResult.Failed(kind))
        }, diagnostics: diagnostics);
        harness.Retriever.Items.Add(ScriptedEvidenceRetriever.Item());

        var response = await harness.AskAsync();

        Assert.Equal(outcome, response.Outcome);
        Assert.Equal((ConversationFailureStage.LanguageModel, kind), Assert.Single(diagnostics.Failures));
        Assert.DoesNotContain(kind.ToString(), System.Text.Json.JsonSerializer.Serialize(response),
            StringComparison.Ordinal);
    }

    private sealed class RecordingDiagnostics : IConversationFailureDiagnostics
    {
        public List<ConversationFailureStage> RetrievalStages { get; } = [];
        public List<(ConversationFailureStage, AiProviderFailureKind)> Failures { get; } = [];

        public void RetrievalFailed(ConversationFailureStage stage, Exception exception) => RetrievalStages.Add(stage);

        public void Failure(ConversationFailureStage stage, AiProviderFailure failure) => Failures.Add((stage, failure.Kind));
    }

    private sealed class LexicalReader(bool succeeds) : IPublishedKnowledgeReader
    {
        public Task<IReadOnlyList<PublishedPassage>> SearchAsync(
            string normalizedQuery, string locale, int limit, CancellationToken cancellationToken) =>
            succeeds
                ? Task.FromResult<IReadOnlyList<PublishedPassage>>(
                    [new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Synthetic", locale, 0,
                        "Synthetic published text", DateTime.UnixEpoch)])
                : Task.FromException<IReadOnlyList<PublishedPassage>>(new InvalidOperationException("synthetic-secret"));

        public Task<PublishedPassage?> FetchAsync(Guid chunkId, CancellationToken cancellationToken) =>
            Task.FromResult<PublishedPassage?>(null);
    }

    private sealed class SemanticReader : ISemanticPublishedKnowledgeReader
    {
        public Task<IReadOnlyList<PublishedKnowledgeItem>> SearchAsync(
            EmbeddedVector query, string locale, int limit, CancellationToken cancellationToken) =>
            Task.FromException<IReadOnlyList<PublishedKnowledgeItem>>(new InvalidOperationException("synthetic-secret"));
    }

    private sealed class FailedEmbeddingProvider : IEmbeddingProvider
    {
        public EmbeddingModelDescriptor Model { get; } = new("synthetic", "v1", 3);
        public int MaximumBatchSize => 1;

        public Task<EmbeddingResult> EmbedAsync(EmbeddingRequest request, CancellationToken cancellationToken) =>
            Task.FromResult(EmbeddingResult.Failed(AiProviderFailureKind.Misconfigured));
    }

    private sealed class RecordingLogger : ILogger<ConversationFailureLogger>
    {
        public List<string> Messages { get; } = [];
        public List<Exception?> Exceptions { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state,
            Exception? exception, Func<TState, Exception?, string> formatter)
        {
            Messages.Add(formatter(state, exception));
            Exceptions.Add(exception);
        }
    }
}
