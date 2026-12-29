using Portfolio.Application.Ai;
using Portfolio.Application.Conversations;
using Portfolio.Application.Knowledge;
using Portfolio.Tests.Ai;
using Xunit;

namespace Portfolio.Tests.Conversations;

public sealed class ConversationSessionStoreTests
{
    [Fact]
    public async Task FollowUpReceivesBoundedServerOwnedHistory()
    {
        var harness = new ConversationHarness();
        harness.Retriever.Items.Add(ScriptedEvidenceRetriever.Item());
        var first = await harness.AskAsync("First question");
        var id = first.ConversationId;

        for (var index = 0; index < 5; index++)
        {
            await harness.AskAsync($"Follow-up {index}", id);
        }

        var turns = harness.Provider.LastRequest!.Turns;
        Assert.Equal(ConversationLimits.MaximumPriorTurns, turns.Count);
        Assert.Equal("Follow-up 3", turns[^2].Text);
        Assert.True(turns[^2].IsVisitor);
        Assert.False(turns[^1].IsVisitor);
    }

    [Fact]
    public async Task IdleSessionsExpireAfterConfiguredTimeoutAndReturnExpiredSession()
    {
        var harness = new ConversationHarness(options: new ConversationRuntimeOptions
        {
            SessionIdleTimeout = TimeSpan.FromMinutes(5)
        });
        harness.Retriever.Items.Add(ScriptedEvidenceRetriever.Item());
        var id = (await harness.AskAsync()).ConversationId;

        harness.Clock.Advance(TimeSpan.FromMinutes(4));
        Assert.Equal(AssistantOutcome.Supported, (await harness.AskAsync(conversationId: id)).Outcome);
        harness.Clock.Advance(TimeSpan.FromMinutes(4));
        Assert.Equal(AssistantOutcome.Supported, (await harness.AskAsync(conversationId: id)).Outcome);
        harness.Clock.Advance(TimeSpan.FromMinutes(5));

        var expired = await harness.AskAsync(conversationId: id);

        Assert.Equal(AssistantOutcome.ExpiredSession, expired.Outcome);
        Assert.Null(expired.ConversationId);
    }

    [Fact]
    public async Task UnknownAndResetSessionsAreIndistinguishable()
    {
        var harness = new ConversationHarness();
        harness.Retriever.Items.Add(ScriptedEvidenceRetriever.Item());
        var id = (await harness.AskAsync()).ConversationId!.Value;

        await harness.Service.ResetAsync(id, default);
        await harness.Service.ResetAsync(Guid.NewGuid(), default);

        var reset = await harness.AskAsync(conversationId: id);
        var unknown = await harness.AskAsync(conversationId: Guid.NewGuid());
        Assert.Equal(AssistantOutcome.ExpiredSession, reset.Outcome);
        Assert.Equal(AssistantOutcome.ExpiredSession, unknown.Outcome);
    }

    [Fact]
    public async Task FiveLiveSessionsRejectSixthWithoutEvictionUntilIdleExpiry()
    {
        var harness = new ConversationHarness();
        harness.Retriever.Items.Add(ScriptedEvidenceRetriever.Item());
        var ids = new List<Guid>();
        for (var index = 0; index < 5; index++)
        {
            ids.Add((await harness.AskAsync()).ConversationId!.Value);
        }

        var busy = await harness.AskAsync();
        Assert.Equal(AssistantOutcome.Busy, busy.Outcome);
        Assert.Null(busy.ConversationId);
        Assert.Equal(5, harness.Provider.Calls);

        harness.Clock.Advance(TimeSpan.FromMinutes(19));
        Assert.Equal(AssistantOutcome.Supported, (await harness.AskAsync(conversationId: ids[0])).Outcome);
        harness.Clock.Advance(TimeSpan.FromMinutes(1));

        Assert.Equal(AssistantOutcome.Supported, (await harness.AskAsync()).Outcome);
        Assert.Equal(AssistantOutcome.ExpiredSession, (await harness.AskAsync(conversationId: ids[1])).Outcome);
        Assert.Equal(AssistantOutcome.Supported, (await harness.AskAsync(conversationId: ids[0])).Outcome);
    }

    [Fact]
    public async Task NewSessionsAreRejectedWhenEveryStoredSessionIsGenerating()
    {
        var gate = new TaskCompletionSource();
        var provider = new DeterministicLanguageModelProvider
        {
            Behavior = async (request, _) =>
            {
                await gate.Task;
                return LanguageModelResult.Success(
                    AssistantAnswerKind.Supported, "ok", [request.Evidence[0].Id], AiUsage.None);
            }
        };
        var harness = new ConversationHarness(provider, sessionCapacity: 1);
        harness.Retriever.Items.Add(ScriptedEvidenceRetriever.Item());
        var running = harness.AskAsync();
        await WaitUntilAsync(() => provider.Calls == 1);

        var rejected = await harness.AskAsync();

        Assert.Equal(AssistantOutcome.Busy, rejected.Outcome);
        gate.SetResult();
        Assert.Equal(AssistantOutcome.Supported, (await running).Outcome);
    }

    [Fact]
    public async Task RepeatedRequestIdReturnsTheSameResultWithoutRegenerating()
    {
        var harness = new ConversationHarness();
        harness.Retriever.Items.Add(ScriptedEvidenceRetriever.Item());
        var requestId = Guid.NewGuid();
        var first = await harness.AskAsync(requestId: requestId);

        var repeated = await harness.AskAsync(conversationId: first.ConversationId, requestId: requestId);

        Assert.Same(first, repeated);
        Assert.Equal(1, harness.Provider.Calls);
    }

    [Fact]
    public async Task FailedRequestsDoNotEnterHistoryAndCanBeRetriedWithTheSameId()
    {
        var failing = true;
        var provider = new DeterministicLanguageModelProvider
        {
            Behavior = (request, _) => failing
                ? throw new AiProviderException(AiProviderFailureKind.Unavailable)
                : Task.FromResult(LanguageModelResult.Success(
                    AssistantAnswerKind.Supported, "ok", [request.Evidence[0].Id], AiUsage.None))
        };
        var harness = new ConversationHarness(provider);
        harness.Retriever.Items.Add(ScriptedEvidenceRetriever.Item());
        var seed = await harness.AskAsync();
        Assert.Equal(AssistantOutcome.Unavailable, seed.Outcome);
        failing = false;
        var good = await harness.AskAsync();
        failing = true;
        var requestId = Guid.NewGuid();

        Assert.Equal(AssistantOutcome.Unavailable,
            (await harness.AskAsync(conversationId: good.ConversationId, requestId: requestId)).Outcome);
        failing = false;
        var retry = await harness.AskAsync(conversationId: good.ConversationId, requestId: requestId);

        Assert.Equal(AssistantOutcome.Supported, retry.Outcome);
        Assert.Equal(2, harness.Provider.LastRequest!.Turns.Count);
    }

    [Fact]
    public async Task OlderSubjectBeyondTheTurnWindowResolvesThroughTheOutlineAndIsRetrievedAgain()
    {
        var harness = new ConversationHarness();
        var id = await DiscussAsync(harness, null, "Alpha");
        for (var index = 0; index < 4; index++)
        {
            await DiscussAsync(harness, id, "Beta");
        }

        Assert.DoesNotContain(harness.Provider.LastRequest!.Turns,
            turn => turn.Text.Contains("Alpha", StringComparison.Ordinal));
        Use(harness, "Alpha", "Beta");
        var retrievals = harness.Retriever.Calls;
        var generations = harness.Provider.Calls;

        await harness.AskAsync("What technologies did the earlier project use?", id);

        Assert.Equal("Alpha", Assert.Single(harness.Retriever.LastQuery!.Subjects).Title);
        Assert.Equal(retrievals + 1, harness.Retriever.Calls);
        Assert.Equal(generations + 1, harness.Provider.Calls);
    }

    [Fact]
    public async Task ResetAndExpiryDiscardTheFocusAndOutline()
    {
        var harness = new ConversationHarness();
        var reset = await DiscussAsync(harness, null, "Alpha");
        await harness.Service.ResetAsync(reset!.Value, default);
        Assert.Equal(ConversationClarification.Subject, (await harness.AskAsync("What does it use?")).Clarification);

        var expired = await DiscussAsync(harness, null, "Alpha");
        harness.Clock.Advance(harness.Options.SessionIdleTimeout);
        Assert.Equal(AssistantOutcome.ExpiredSession, (await harness.AskAsync("What does it use?", expired)).Outcome);
        Assert.Equal(ConversationClarification.Subject, (await harness.AskAsync("What does it use?")).Clarification);
    }

    [Fact]
    public async Task CancelledAndFailedRequestsLeaveTheFocusUnchanged()
    {
        Func<LanguageModelRequest, CancellationToken, Task<LanguageModelResult>>? failure = null;
        var harness = new ConversationHarness(new DeterministicLanguageModelProvider
        {
            Behavior = (request, token) => failure?.Invoke(request, token) ?? Task.FromResult(LanguageModelResult.Success(
                AssistantAnswerKind.Supported, "ok", [request.Evidence[0].Id], AiUsage.None))
        });
        var id = await DiscussAsync(harness, null, "Alpha");
        Use(harness, "Beta");
        failure = (_, _) => throw new AiProviderException(AiProviderFailureKind.Unavailable);
        await harness.AskAsync("Tell me about Beta", id);
        failure = (_, _) => throw new OperationCanceledException();
        using var cancellation = new CancellationTokenSource();
        var cancelled = harness.AskAsync("Tell me about Beta", id, cancellationToken: cancellation.Token);
        Assert.False((await cancelled).Outcome.IsAnswerOutcome());
        failure = null;
        Use(harness, "Alpha", "Beta");

        await harness.AskAsync("What does it use?", id);

        Assert.Equal("Alpha", Assert.Single(harness.Retriever.LastQuery!.Subjects).Title);
    }

    [Fact]
    public async Task UnresolvedNewSubjectDoesNotRevertToTheStaleOne()
    {
        var harness = new ConversationHarness();
        var id = await DiscussAsync(harness, null, "Alpha");
        harness.Retriever.Items.Clear();
        await harness.AskAsync("Tell me about Omicron", id);

        var response = await harness.AskAsync("What technologies does it use?", id);

        Assert.Equal(ConversationClarification.Subject, response.Clarification);
    }

    [Fact]
    public async Task ExplorationQuestionReceivesOnlyTopicsConfirmedByCurrentEvidence()
    {
        var harness = new ConversationHarness();
        var id = await DiscussAsync(harness, null, "Alpha");
        await DiscussAsync(harness, id, "Beta");
        Use(harness, "Beta", "Gamma");

        await harness.AskAsync("What haven't we covered yet?", id);

        var discussed = Assert.Single(harness.Provider.LastRequest!.Discussed);
        Assert.Equal("Beta", discussed.Title);
        Assert.Equal(["overview"], discussed.Covered);
    }

    [Fact]
    public void OutlineEvictsLeastRecentTopicsAndStaysWithinItsBounds()
    {
        var subjects = Enumerable.Range(0, 10)
            .Select(index => new KnowledgeSubject(Guid.NewGuid(), $"Topic {index}")).ToArray();
        var outline = subjects.Aggregate(ConversationOutline.Empty,
            (current, subject) => current.Record([subject], [QuestionFacet.Overview], supported: true));
        outline = outline.Record([subjects[2]], Enum.GetValues<QuestionFacet>(), supported: false);

        Assert.Equal(ConversationOutline.MaximumTopics, outline.Topics.Count);
        Assert.Equal(subjects[2], outline.Topics[0].Subject);
        Assert.DoesNotContain(outline.Topics, topic => topic.Subject == subjects[0] || topic.Subject == subjects[1]);
        Assert.Equal(ConversationOutline.MaximumFacets, outline.Topics[0].Facets.Count);

        var oversized = Enumerable.Range(0, 8).Aggregate(ConversationOutline.Empty, (current, index) => current.Record(
            [new KnowledgeSubject(Guid.NewGuid(), new string('ñ', 199) + index)], [QuestionFacet.Overview], supported: true));
        Assert.NotEmpty(oversized.Topics);
        Assert.True(oversized.SerializedSize <= ConversationOutline.MaximumBytes);
        Assert.EndsWith("7", oversized.Topics[0].Subject.Title, StringComparison.Ordinal);
    }

    private static readonly Dictionary<string, PublishedKnowledgeItem> Subjects =
        new[] { "Alpha", "Beta", "Gamma" }.ToDictionary(title => title, title => ScriptedEvidenceRetriever.Item(title));

    private static void Use(ConversationHarness harness, params string[] titles)
    {
        harness.Retriever.Items.Clear();
        harness.Retriever.Items.AddRange(titles.Select(title => Subjects[title]));
    }

    private static async Task<Guid?> DiscussAsync(ConversationHarness harness, Guid? conversation, string title)
    {
        Use(harness, title);
        return (await harness.AskAsync($"Tell me about {title}", conversation)).ConversationId;
    }

    internal static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException("Condition was not reached.");
            }

            await Task.Delay(5);
        }
    }
}
