using Portfolio.Application.Ai;
using Portfolio.Application.Knowledge;

namespace Portfolio.Application.Conversations;

public sealed class ConversationService(
    ILanguageModelProvider languageModel,
    IEvidenceRetriever retriever,
    IConversationSessionStore sessions,
    ConversationAdmission admission,
    ConversationRuntimeOptions options,
    TimeProvider clock,
    IConversationFailureDiagnostics? diagnostics = null,
    ConversationPresentationResolver? presentations = null,
    IConversationMetrics? metrics = null)
{
    /// <param name="onStage">Called synchronously when a stage starts. It must not block or throw.</param>
    public async Task<ConversationResponse> SendAsync(
        ConversationRequest request, CancellationToken cancellationToken, Action<ConversationStage>? onStage = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var message = NormalizeMessage(request);
        if (message is null || request.RequestId == Guid.Empty)
        {
            return Failure(request, request.ConversationId, AssistantOutcome.InvalidRequest);
        }

        var created = request.ConversationId is null;
        var (session, failure) = sessions.Begin(request.ConversationId);
        if (session is null)
        {
            return Failure(request, failure == AssistantOutcome.RequestInProgress ? request.ConversationId : null,
                failure ?? AssistantOutcome.Unavailable);
        }

        // A cancelled or failed initial request must not leave an unreachable live session.
        var discard = created;
        try
        {
            if (session.FindCompleted(request.RequestId) is { } completed)
            {
                return completed;
            }

            var response = await RunAsync(request, session, message, onStage, cancellationToken);
            discard = created && !response.Outcome.IsAnswerOutcome();
            return discard ? response with { ConversationId = null } : response;
        }
        finally
        {
            sessions.Finish(session, discard);
        }
    }

    private async Task<ConversationResponse> RunAsync(
        ConversationRequest request, ConversationSession session, string message, Action<ConversationStage>? onStage,
        CancellationToken cancellationToken)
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
            var response = await GenerateAsync(new PendingTurn(request, session, message, onStage), timeout.Token);
            session.Touch(clock.GetUtcNow());
            return response;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            diagnostics?.Failure(ConversationFailureStage.Request, new AiProviderFailure(AiProviderFailureKind.Timeout));
            return Failure(request, session.ConversationId, AssistantOutcome.Timeout) with
            {
                FailureCategory = ConversationFailureCategory.Timeout
            };
        }
    }

    public Task ResetAsync(Guid conversationId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        sessions.Remove(conversationId);
        return Task.CompletedTask;
    }

    private async Task<ConversationResponse> GenerateAsync(PendingTurn turn, CancellationToken cancellationToken)
    {
        var (request, session, message, _) = turn;
        if (ConversationPolicy.Evaluate(message) == PolicyDecision.Restricted)
        {
            return Complete(turn, AssistantOutcome.Restricted,
                [new("scope", "restricted"), new("response", "completed")], topics: null);
        }

        var question = ConversationQuestion.Read(message);
        var focus = ConversationFocusResolver.Resolve(question, session.Turns, session.Outline);
        if (focus.Kind == FocusKind.Clarify)
        {
            return Insufficient(turn, new TurnTopics(null, question.Facets), ConversationClarification.Subject);
        }

        FocusedEvidence evidence;
        var started = Start(turn, ConversationStage.Retrieving);
        try
        {
            // A focused search looks deeper so that the subject's passages can be placed first.
            var limit = focus.Kind == FocusKind.Focused
                ? PublishedKnowledgeLimits.MaximumResultLimit
                : ConversationLimits.EvidenceLimit;
            var retrieved = await retriever.RetrieveAsync(
                ConversationFocusResolver.ToQuery(focus, message, request.Locale), limit, cancellationToken);
            evidence = ConversationFocusResolver.Select(question, focus, retrieved, ConversationLimits.EvidenceLimit);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            var stage = exception is EvidenceRetrievalException retrieval
                ? retrieval.Stage : ConversationFailureStage.Retrieval;
            var cause = exception is EvidenceRetrievalException ? exception.InnerException! : exception;
            diagnostics?.RetrievalFailed(stage, cause);
            return Failure(request, session.ConversationId, AssistantOutcome.Unavailable,
                new ConversationEvent("knowledge", "unavailable"));
        }

        metrics?.StageCompleted(ConversationStage.Retrieving, clock.GetElapsedTime(started));
        if (evidence.Items.Count == 0)
        {
            return Insufficient(turn, Unanswered(question, evidence.Subjects));
        }

        started = Start(turn, ConversationStage.Generating);
        LanguageModelRequest providerRequest;
        try
        {
            providerRequest = await CreateProviderRequestAsync(
                turn, question, focus, evidence, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            diagnostics?.RetrievalFailed(ConversationFailureStage.Retrieval, exception);
            return Failure(request, session.ConversationId, AssistantOutcome.Unavailable,
                new ConversationEvent("knowledge", "unavailable"));
        }

        var result = await AiProviderGuard.GenerateAsync(languageModel, providerRequest, cancellationToken);
        metrics?.StageCompleted(ConversationStage.Generating, clock.GetElapsedTime(started));
        if (result.Succeeded)
        {
            metrics?.TokensUsed(result.Usage);
            Start(turn, ConversationStage.Validating);
            try
            {
                return await InterpretAsync(turn, question, evidence, result, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                diagnostics?.RetrievalFailed(ConversationFailureStage.Retrieval, exception);
                return Failure(request, session.ConversationId, AssistantOutcome.Unavailable,
                    new ConversationEvent("knowledge", "unavailable"));
            }
        }

        var failure = result.Failure!;
        diagnostics?.Failure(ConversationFailureStage.LanguageModel, failure);
        return Failure(request, session.ConversationId, MapFailure(failure),
            new ConversationEvent("response", "unavailable")) with
        {
            FailureCategory = Categorize(failure.Kind),
            RetryAfterSeconds = failure.RetryAfterSeconds
        };
    }

    private long Start(PendingTurn turn, ConversationStage stage)
    {
        turn.OnStage?.Invoke(stage);
        return clock.GetTimestamp();
    }

    private async Task<LanguageModelRequest> CreateProviderRequestAsync(
        PendingTurn turn,
        ConversationQuestion question,
        ConversationFocus focus,
        FocusedEvidence evidence,
        CancellationToken cancellationToken)
    {
        var projects = presentations is null
            ? []
            : (await presentations.EligibleAsync(
                question, turn.Request.Locale, evidence.Items, cancellationToken))
                .Select(project => new LanguageModelProject(project.Id, project.Title)).ToArray();
        var history = turn.Session.Turns
            .Select(item => new LanguageModelTurn(item.Role == ConversationRole.Visitor, item.Text))
            .ToArray();
        return new LanguageModelRequest(
            ConversationPolicy.Instructions(turn.Request.Locale, projects.Length > 0), turn.Request.Locale, history, turn.Message,
            evidence.Items.Select(item => new LanguageModelEvidence(item.Id, item.Title, item.Text)).ToArray())
        {
            Focus = evidence.Items.Select(ConversationFocusResolver.SubjectOf)
                .Where(subject => ConversationFocusResolver.Includes(evidence.Subjects, subject))
                .Select(subject => subject.Title).Distinct(StringComparer.Ordinal).ToArray(),
            Projects = projects,
            Discussed = focus.Kind == FocusKind.Exploration ? turn.Session.Outline.ConfirmedBy(evidence.Items) : []
        };
    }

    private async Task<ConversationResponse> InterpretAsync(
        PendingTurn turn,
        ConversationQuestion question,
        FocusedEvidence evidence,
        LanguageModelResult result,
        CancellationToken cancellationToken)
    {
        switch (result.Kind)
        {
            case AssistantAnswerKind.OutOfScope:
                return Complete(turn, AssistantOutcome.OutOfScope,
                    [new("scope", "out_of_scope"), new("response", "completed")], new TurnTopics(null, question.Facets));
            case AssistantAnswerKind.InsufficientKnowledge:
                return Insufficient(turn, Unanswered(question, evidence.Subjects));
            case AssistantAnswerKind.Supported:
                break;
            default:
                ReportInvalidAnswer();
                return Failure(turn.Request, turn.Session.ConversationId, AssistantOutcome.Unavailable);
        }

        var answer = result.Answer.Trim();
        if (answer.Length == 0 || answer.Length > ConversationLimits.MaximumAnswerLength)
        {
            ReportInvalidAnswer();
            return Failure(turn.Request, turn.Session.ConversationId, AssistantOutcome.Unavailable,
                new ConversationEvent("response", "unavailable"));
        }

        var byId = evidence.Items.ToDictionary(item => item.Id);
        var sourceIds = result.SourceIds.Distinct().ToArray();
        if (sourceIds.Length == 0 || sourceIds.Any(id => !byId.ContainsKey(id)))
        {
            return Insufficient(turn, Unanswered(question, evidence.Subjects));
        }

        var cited = sourceIds.Select(id => byId[id]).ToArray();
        var subjects = ConversationFocusResolver.Answered(question, evidence, cited);
        var views = presentations is null
            ? []
            : await presentations.ResolveAsync(
                question, turn.Request.Locale, cited, result.Presentations, cancellationToken);
        return Complete(turn, AssistantOutcome.Supported,
            [new("scope", "in_scope"), new("knowledge", "supported"), new("response", "completed")],
            new TurnTopics(subjects, question.FacetsAbout(subjects)), answer, cited,
            views: views);
    }

    private void ReportInvalidAnswer() => diagnostics?.Failure(
        ConversationFailureStage.ResponseValidation, new AiProviderFailure(AiProviderFailureKind.InvalidResponse));

    // An unanswered question about a new subject clears the focus so that a later "it" cannot revert to a stale one.
    private static TurnTopics Unanswered(ConversationQuestion question, IReadOnlyList<KnowledgeSubject> focus) =>
        new(focus.Count > 0 ? focus : question.HasUnrecognizedTopic ? [] : null, question.FacetsAbout(focus));

    private static ConversationResponse Insufficient(
        PendingTurn turn, TurnTopics topics, ConversationClarification? clarification = null) =>
        Complete(turn, AssistantOutcome.InsufficientKnowledge,
            [new("scope", "in_scope"), new("knowledge", "insufficient"), new("response", "completed")], topics,
            clarification: clarification);

    private static ConversationResponse Complete(
        PendingTurn turn,
        AssistantOutcome outcome,
        IReadOnlyList<ConversationEvent> events,
        TurnTopics? topics,
        string? answer = null,
        IReadOnlyList<PublishedKnowledgeItem>? cited = null,
        ConversationClarification? clarification = null,
        IReadOnlyList<PresentationView>? views = null)
    {
        var sources = (cited ?? []).Select(item => new ConversationSource(item.Id, item.Title, item.Locale, null)).ToArray();
        var response = new ConversationResponse(
            turn.Session.ConversationId, turn.Request.RequestId, outcome, answer, sources, events)
        {
            SourceGroups = ConversationSourceGrouping.Group(cited ?? []),
            Clarification = clarification,
            Presentations = views ?? []
        };
        turn.Session.Complete(response, turn.Message, answer, topics);
        return response;
    }
    private static ConversationResponse Failure(
        ConversationRequest request,
        Guid? conversationId,
        AssistantOutcome outcome,
        params ConversationEvent[] events) =>
        new(conversationId, request.RequestId, outcome, null, [], events)
        {
            FailureCategory = outcome == AssistantOutcome.Unavailable ? ConversationFailureCategory.Unavailable : null
        };

    // A timeout reported by the provider keeps its original public outcome; only a local deadline is a timeout.
    private static AssistantOutcome MapFailure(AiProviderFailure failure) => failure.Kind switch
    {
        AiProviderFailureKind.Timeout when failure.UpstreamStatus is null => AssistantOutcome.Timeout,
        AiProviderFailureKind.RateLimited => AssistantOutcome.Busy,
        _ => AssistantOutcome.Unavailable
    };

    private static ConversationFailureCategory Categorize(AiProviderFailureKind kind) => kind switch
    {
        AiProviderFailureKind.RateLimited => ConversationFailureCategory.RateLimited,
        AiProviderFailureKind.Timeout => ConversationFailureCategory.Timeout,
        AiProviderFailureKind.Misconfigured => ConversationFailureCategory.Configuration,
        AiProviderFailureKind.InvalidRequest => ConversationFailureCategory.InvalidRequest,
        _ => ConversationFailureCategory.Unavailable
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

    private sealed record PendingTurn(
        ConversationRequest Request, ConversationSession Session, string Message, Action<ConversationStage>? OnStage);
}
