using Portfolio.Application.Ai;
using Portfolio.Application.Conversations;
using Portfolio.Tests.Ai;
using Xunit;

namespace Portfolio.Tests.Conversations;

public sealed class ConversationAdmissionTests
{
    [Fact]
    public void DefaultOptionsAllowFiveConcurrentGenerationsAndTwentyMinutesIdle()
    {
        var options = new ConversationRuntimeOptions();

        Assert.True(options.IsValid);
        Assert.Equal(5, options.MaximumConcurrentConversations);
        Assert.Equal(TimeSpan.FromMinutes(20), options.SessionIdleTimeout);
        Assert.Equal(TimeSpan.FromSeconds(20), options.RequestTimeout);
    }

    [Theory]
    [InlineData(0, 20, 20)]
    [InlineData(21, 20, 20)]
    [InlineData(5, 0, 20)]
    [InlineData(5, 1441, 20)]
    [InlineData(5, 20, 0)]
    [InlineData(5, 20, 61)]
    public void OutOfRangeOptionsAreInvalid(int slots, int idleMinutes, int timeoutSeconds)
    {
        var options = new ConversationRuntimeOptions
        {
            MaximumConcurrentConversations = slots,
            SessionIdleTimeout = TimeSpan.FromMinutes(idleMinutes),
            RequestTimeout = TimeSpan.FromSeconds(timeoutSeconds)
        };

        Assert.False(options.IsValid);
    }

    [Fact]
    public async Task OnlyConfiguredNumberOfGenerationsRunAndExtraRequestsAreBusy()
    {
        var gate = new TaskCompletionSource();
        var provider = BlockingProvider(gate);
        var harness = new ConversationHarness(provider, new ConversationRuntimeOptions { MaximumConcurrentConversations = 2 });
        harness.Retriever.Items.Add(ScriptedEvidenceRetriever.Item());
        var running = new[] { harness.AskAsync(), harness.AskAsync() };
        await ConversationSessionStoreTests.WaitUntilAsync(() => provider.Calls == 2);

        var busy = await harness.AskAsync();

        Assert.Equal(AssistantOutcome.Busy, busy.Outcome);
        Assert.Null(busy.ConversationId);
        Assert.Equal(0, harness.Admission.Available);
        gate.SetResult();
        var completed = await Task.WhenAll(running);
        Assert.All(completed, response => Assert.Equal(AssistantOutcome.Supported, response.Outcome));
        Assert.Equal(2, harness.Admission.Available);
        Assert.Equal(AssistantOutcome.Busy, (await harness.AskAsync()).Outcome);
        await harness.Service.ResetAsync(completed[0].ConversationId!.Value, default);
        Assert.Equal(AssistantOutcome.Supported, (await harness.AskAsync()).Outcome);
    }

    [Fact]
    public async Task OneGenerationPerConversationRejectsConcurrentTurns()
    {
        TaskCompletionSource? gate = null;
        var provider = new DeterministicLanguageModelProvider
        {
            Behavior = async (request, _) =>
            {
                if (gate is not null)
                {
                    await gate.Task;
                }

                return LanguageModelResult.Success(
                    AssistantAnswerKind.Supported, "ok", [request.Evidence[0].Id], AiUsage.None);
            }
        };
        var harness = new ConversationHarness(provider);
        harness.Retriever.Items.Add(ScriptedEvidenceRetriever.Item());
        var id = (await harness.AskAsync()).ConversationId;
        gate = new TaskCompletionSource();
        var running = harness.AskAsync(conversationId: id);
        await ConversationSessionStoreTests.WaitUntilAsync(() => provider.Calls == 2);

        var conflict = await harness.AskAsync(conversationId: id);

        Assert.Equal(AssistantOutcome.RequestInProgress, conflict.Outcome);
        Assert.Equal(id, conflict.ConversationId);
        gate.SetResult();
        Assert.Equal(AssistantOutcome.Supported, (await running).Outcome);
    }
    [Theory]
    [InlineData("success")]
    [InlineData("failure")]
    [InlineData("timeout")]
    [InlineData("cancellation")]
    public async Task SlotsAreReleasedAfterEveryCompletionPath(string path)
    {
        var provider = new DeterministicLanguageModelProvider
        {
            Behavior = path switch
            {
                "failure" => (_, _) => throw new AiProviderException(AiProviderFailureKind.Unavailable),
                "timeout" or "cancellation" => async (_, token) =>
                {
                    await Task.Delay(Timeout.Infinite, token);
                    return LanguageModelResult.Failed(AiProviderFailureKind.Unavailable);
                }
                ,
                _ => null
            }
        };
        var harness = new ConversationHarness(provider, new ConversationRuntimeOptions
        {
            RequestTimeout = TimeSpan.FromMilliseconds(path == "timeout" ? 30 : 5000)
        });
        harness.Retriever.Items.Add(ScriptedEvidenceRetriever.Item());
        using var cancellation = new CancellationTokenSource();
        if (path == "cancellation")
        {
            cancellation.CancelAfter(30);
        }

        if (path == "cancellation")
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => harness.AskAsync(cancellationToken: cancellation.Token));
        }
        else
        {
            var response = await harness.AskAsync();
            Assert.Equal(path switch
            {
                "success" => AssistantOutcome.Supported,
                "timeout" => AssistantOutcome.Timeout,
                _ => AssistantOutcome.Unavailable
            }, response.Outcome);
        }

        Assert.Equal(harness.Options.MaximumConcurrentConversations, harness.Admission.Available);
    }

    [Fact]
    public async Task CancelledGenerationCommitsNoTurnAndReleasesTheConversationGate()
    {
        var provider = new DeterministicLanguageModelProvider();
        var harness = new ConversationHarness(provider);
        harness.Retriever.Items.Add(ScriptedEvidenceRetriever.Item());
        var id = (await harness.AskAsync()).ConversationId;
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => harness.AskAsync(conversationId: id, cancellationToken: cancellation.Token));

        Assert.Equal(AssistantOutcome.Supported, (await harness.AskAsync(conversationId: id)).Outcome);
        Assert.Equal(2, harness.Provider.LastRequest!.Turns.Count);
    }

    private static DeterministicLanguageModelProvider BlockingProvider(TaskCompletionSource gate) =>
        new() { Behavior = BlockOn(gate) };

    private static Func<LanguageModelRequest, CancellationToken, Task<LanguageModelResult>> BlockOn(
        TaskCompletionSource gate) =>
        async (request, _) =>
        {
            await gate.Task;
            return LanguageModelResult.Success(
                AssistantAnswerKind.Supported, "ok", [request.Evidence[0].Id], AiUsage.None);
        };
}
