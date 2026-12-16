using Portfolio.Application.Ai;
using Portfolio.Application.Knowledge;

namespace Portfolio.Application.Conversations;

public sealed class ConversationService(
    ILanguageModelProvider languageModel,
    IEvidenceRetriever retriever,
    IConversationSessionStore sessions,
    ConversationAdmission admission,
    ConversationRuntimeOptions options,
    TimeProvider clock)
{
    public async Task<ConversationResponse> SendAsync(ConversationRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var message = NormalizeMessage(request);
        if (message is null || request.RequestId == Guid.Empty)
        {
            return Failure(request, request.ConversationId, AssistantOutcome.InvalidRequest);
        }

        var created = false;
        ConversationSession? session;
        if (request.ConversationId is { } existingId)
        {
            session = sessions.Find(existingId);
            if (session is null)
            {
                return Failure(request, null, AssistantOutcome.ExpiredSession);
            }
        }
        else
        {
            session = sessions.Create();
            if (session is null)
            {
                return Failure(request, null, AssistantOutcome.Busy);
            }

            created = true;
        }

        if (session.FindCompleted(request.RequestId) is { } completed)
        {
            return completed;
        }

        if (!session.TryEnterGeneration())
        {
            return Failure(request, session.ConversationId, AssistantOutcome.RequestInProgress);
        }

        ConversationResponse response;
        try
        {
            response = await RunAsync(request, session, message, cancellationToken);
        }
        finally
        {
            session.ExitGeneration();
        }

        if (created && !response.Outcome.IsAnswerOutcome())
        {
            sessions.Remove(session.ConversationId);
            return response with { ConversationId = null };
        }

        return response;
    }

    private async Task<ConversationResponse> RunAsync(
        ConversationRequest request, ConversationSession session, string message, CancellationToken cancellationToken)
    {
        using var lease = admission.TryAcquire();
        if (lease is null)
        {
            return Failure(request, session.ConversationId, AssistantOutcome.Busy);
        }

        session.Touch(clock.GetUtcNow());
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(options.RequestTimeout);
        try
        {
            var response = await GenerateAsync(request, session, message, timeout.Token);
            session.Touch(clock.GetUtcNow());
            return response;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Failure(request, session.ConversationId, AssistantOutcome.Timeout);
        }
    }
    public Task ResetAsync(Guid conversationId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        sessions.Remove(conversationId);
        return Task.CompletedTask;
    }

    private async Task<ConversationResponse> GenerateAsync(
        ConversationRequest request, ConversationSession session, string message, CancellationToken cancellationToken)
    {
        if (ConversationPolicy.Evaluate(message) == PolicyDecision.Restricted)
        {
            return Complete(request, session, message, AssistantOutcome.Restricted, null, [],
                [new("scope", "restricted"), new("response", "completed")], recordTurns: false);
        }

        IReadOnlyList<PublishedKnowledgeItem> evidence;
        try
        {
            evidence = await retriever.RetrieveAsync(message, request.Locale, ConversationLimits.EvidenceLimit, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return Failure(request, session.ConversationId, AssistantOutcome.Unavailable,
                new ConversationEvent("knowledge", "unavailable"));
        }

        if (evidence.Count == 0)
        {
            return Complete(request, session, message, AssistantOutcome.InsufficientKnowledge, null, [],
                [new("scope", "in_scope"), new("knowledge", "insufficient"), new("response", "completed")],
                recordTurns: true);
        }

        var turns = session.Turns
            .Select(turn => new LanguageModelTurn(turn.Role == ConversationRole.Visitor, turn.Text))
            .ToArray();
        var providerRequest = new LanguageModelRequest(
            ConversationPolicy.Instructions(request.Locale), request.Locale, turns, message,
            evidence.Select(item => new LanguageModelEvidence(item.Id, item.Title, item.Text)).ToArray());
        var result = await AiProviderGuard.GenerateAsync(languageModel, providerRequest, cancellationToken);
        return result.Succeeded
            ? Interpret(request, session, message, evidence, result)
            : Failure(request, session.ConversationId, MapFailure(result.Failure!.Kind),
                new ConversationEvent("response", "unavailable"));
    }

    private ConversationResponse Interpret(
        ConversationRequest request,
        ConversationSession session,
        string message,
        IReadOnlyList<PublishedKnowledgeItem> evidence,
        LanguageModelResult result)
    {
        switch (result.Kind)
        {
            case AssistantAnswerKind.OutOfScope:
                return Complete(request, session, message, AssistantOutcome.OutOfScope, null, [],
                    [new("scope", "out_of_scope"), new("response", "completed")], recordTurns: true);
            case AssistantAnswerKind.InsufficientKnowledge:
                return Complete(request, session, message, AssistantOutcome.InsufficientKnowledge, null, [],
                    [new("scope", "in_scope"), new("knowledge", "insufficient"), new("response", "completed")],
                    recordTurns: true);
            case AssistantAnswerKind.Supported:
                break;
            default:
                return Failure(request, session.ConversationId, AssistantOutcome.Unavailable);
        }

        var answer = result.Answer.Trim();
        if (answer.Length == 0 || answer.Length > ConversationLimits.MaximumAnswerLength)
        {
            return Failure(request, session.ConversationId, AssistantOutcome.Unavailable,
                new ConversationEvent("response", "unavailable"));
        }

        var byId = evidence.ToDictionary(item => item.Id);
        var sourceIds = result.SourceIds.Distinct().ToArray();
        if (sourceIds.Length == 0 || sourceIds.Any(id => !byId.ContainsKey(id)))
        {
            return Complete(request, session, message, AssistantOutcome.InsufficientKnowledge, null, [],
                [new("scope", "in_scope"), new("knowledge", "insufficient"), new("response", "completed")],
                recordTurns: true);
        }

        var sources = sourceIds
            .Select(id => new ConversationSource(id, byId[id].Title, byId[id].Locale, null))
            .ToArray();
        return Complete(request, session, message, AssistantOutcome.Supported, answer, sources,
            [new("scope", "in_scope"), new("knowledge", "supported"), new("response", "completed")],
            recordTurns: true);
    }

    private static ConversationResponse Complete(
        ConversationRequest request,
        ConversationSession session,
        string message,
        AssistantOutcome outcome,
        string? answer,
        IReadOnlyList<ConversationSource> sources,
        IReadOnlyList<ConversationEvent> events,
        bool recordTurns)
    {
        var response = new ConversationResponse(session.ConversationId, request.RequestId, outcome, answer, sources, events);
        session.Complete(response, message, answer, recordTurns);
        return response;
    }

    private static ConversationResponse Failure(
        ConversationRequest request,
        Guid? conversationId,
        AssistantOutcome outcome,
        params ConversationEvent[] events) =>
        new(conversationId, request.RequestId, outcome, null, [], events);

    private static AssistantOutcome MapFailure(AiProviderFailureKind kind) => kind switch
    {
        AiProviderFailureKind.Timeout => AssistantOutcome.Timeout,
        AiProviderFailureKind.RateLimited => AssistantOutcome.Busy,
        _ => AssistantOutcome.Unavailable
    };

    private static string? NormalizeMessage(ConversationRequest request)
    {
        if (request.Locale is not ("es" or "en") || string.IsNullOrWhiteSpace(request.Message))
        {
            return null;
        }

        var trimmed = request.Message.Trim();
        return trimmed.Length > ConversationLimits.MaximumMessageLength ? null : trimmed;
    }
}
