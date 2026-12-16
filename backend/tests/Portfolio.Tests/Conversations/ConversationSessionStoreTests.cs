using Portfolio.Application.Ai;
using Portfolio.Application.Conversations;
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
