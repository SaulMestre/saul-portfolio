using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Npgsql;
using Portfolio.Application.Administration;
using Portfolio.Application.Knowledge;

namespace Portfolio.Api.Administration;

public static class AdminKnowledgeLifecycleEndpoints
{
    private const string PublishOperation = "knowledge.publish";
    private const string ReindexOperation = "knowledge.reindex";
    private const string RetractOperation = "knowledge.retract";

    public static void MapAdminKnowledgeLifecycleEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/admin/knowledge")
            .RequireAuthorization(AdminAuthentication.OwnerPolicy)
            .RequireRateLimiting(AdminRequestSecurity.OwnerOperationRateLimitPolicy);

        group.MapPost(
            "/documents/{documentId:guid}/revisions/{revisionId:guid}/publish",
            PublishAsync);
        group.MapPost(
            "/documents/{documentId:guid}/revisions/{revisionId:guid}/reindex",
            ReindexAsync);
        group.MapPost("/documents/{documentId:guid}/retract", RetractAsync);
    }

    private static Task<IResult> PublishAsync(
        Guid documentId,
        Guid revisionId,
        HttpContext context,
        [FromServices] KnowledgeDocumentWorkflow workflow,
        [FromServices] AdminCommandCoordinator coordinator,
        [FromServices] IAdminAuditStore auditStore,
        [FromServices] ILogger<Program> logger) =>
        ExecuteCommandAsync(
            context,
            coordinator,
            auditStore,
            logger,
            PublishOperation,
            documentId,
            revisionId,
            async (ownerId, requestKey, cancellationToken) =>
            {
                var result = await workflow.PublishReviewedAsync(documentId, revisionId, cancellationToken);

                var code = result switch
                {
                    KnowledgePublicationOutcome.NotFound => "revision_not_found",
                    KnowledgePublicationOutcome.ApprovalRejected => "approval_rejected",
                    KnowledgePublicationOutcome.IndexingRejected => "indexing_rejected",
                    KnowledgePublicationOutcome.PublicationRejected => "publication_rejected",
                    KnowledgePublicationOutcome.ProjectIdConflict => "project_id_conflict",
                    KnowledgePublicationOutcome.Published => "published",
                    _ => throw new ArgumentOutOfRangeException(nameof(result))
                };
                var outcome = new AdminCommandOutcome(
                    code,
                    documentId,
                    revisionId,
                    IsFailure: result != KnowledgePublicationOutcome.Published);
                await AppendAuditAsync(
                    auditStore, ownerId, requestKey, PublishOperation, outcome, cancellationToken);
                return outcome;
            },
            async (ownerId, requestKey, cancellationToken) =>
            {
                var audited = await FindAuditedOutcomeAsync(
                    auditStore, ownerId, requestKey, PublishOperation, cancellationToken);
                if (audited is not null)
                {
                    return audited;
                }

                var review = await workflow.ReviewAsync(documentId, revisionId, cancellationToken);
                var outcome = review is null
                    ? Failure("revision_not_found", documentId, revisionId)
                    : review.IsPublished
                        ? new AdminCommandOutcome("published", documentId, revisionId)
                        : Failure("operation_conflict", documentId, revisionId);
                await AppendAuditAsync(
                    auditStore, ownerId, requestKey, PublishOperation, outcome, cancellationToken);
                return outcome;
            });

    private static Task<IResult> ReindexAsync(
        Guid documentId,
        Guid revisionId,
        HttpContext context,
        [FromServices] KnowledgeDocumentWorkflow workflow,
        [FromServices] AdminCommandCoordinator coordinator,
        [FromServices] IAdminAuditStore auditStore,
        [FromServices] ILogger<Program> logger) =>
        ExecuteCommandAsync(
            context,
            coordinator,
            auditStore,
            logger,
            ReindexOperation,
            documentId,
            revisionId,
            async (ownerId, requestKey, cancellationToken) =>
            {
                var source = await workflow.ReviewAsync(documentId, revisionId, cancellationToken);
                AdminCommandOutcome outcome;
                if (source is null)
                {
                    outcome = Failure("revision_not_found", documentId, revisionId);
                }
                else if (source.ApprovedAt is null)
                {
                    outcome = Failure("revision_not_approved", documentId, revisionId);
                }
                else
                {
                    var replacementId = CreateRequestId(requestKey, "reindex-revision");
                    var number = await workflow.StageReindexAsync(
                        documentId, revisionId, replacementId, cancellationToken);
                    outcome = number is null
                        ? Failure("operation_conflict", documentId, revisionId)
                        : new AdminCommandOutcome("reindex_staged", documentId, replacementId);
                }

                await AppendAuditAsync(
                    auditStore, ownerId, requestKey, ReindexOperation, outcome, cancellationToken);
                return outcome;
            },
            async (ownerId, requestKey, cancellationToken) =>
            {
                var audited = await FindAuditedOutcomeAsync(
                    auditStore, ownerId, requestKey, ReindexOperation, cancellationToken);
                if (audited is not null)
                {
                    return audited;
                }

                var source = await workflow.ReviewAsync(documentId, revisionId, cancellationToken);
                if (source is null)
                {
                    return Failure("revision_not_found", documentId, revisionId);
                }

                var replacementId = CreateRequestId(requestKey, "reindex-revision");
                var replacement = await workflow.ReviewAsync(
                    documentId, replacementId, cancellationToken);
                var outcome = replacement is not null &&
                    replacement.Revision.ContentHash == source.Revision.ContentHash
                    ? new AdminCommandOutcome("reindex_staged", documentId, replacementId)
                    : Failure("operation_conflict", documentId, revisionId);
                await AppendAuditAsync(
                    auditStore, ownerId, requestKey, ReindexOperation, outcome, cancellationToken);
                return outcome;
            });

    private static Task<IResult> RetractAsync(
        Guid documentId,
        HttpContext context,
        [FromServices] KnowledgeDocumentWorkflow workflow,
        [FromServices] AdminCommandCoordinator coordinator,
        [FromServices] IAdminAuditStore auditStore,
        [FromServices] ILogger<Program> logger) =>
        ExecuteCommandAsync(
            context,
            coordinator,
            auditStore,
            logger,
            RetractOperation,
            documentId,
            null,
            async (ownerId, requestKey, cancellationToken) =>
            {
                var result = await workflow.RetractAsync(documentId, cancellationToken);
                var code = result switch
                {
                    KnowledgeRetractionOutcome.NotFound => "document_not_found",
                    KnowledgeRetractionOutcome.NotPublished => "operation_conflict",
                    KnowledgeRetractionOutcome.Retracted => "retracted",
                    _ => throw new ArgumentOutOfRangeException(nameof(result))
                };
                var outcome = new AdminCommandOutcome(
                    code,
                    documentId,
                    IsFailure: result != KnowledgeRetractionOutcome.Retracted);
                await AppendAuditAsync(
                    auditStore, ownerId, requestKey, RetractOperation, outcome, cancellationToken);
                return outcome;
            },
            (ownerId, requestKey, cancellationToken) =>
                FindAuditedOutcomeAsync(
                    auditStore, ownerId, requestKey, RetractOperation, cancellationToken));

    private static async Task<IResult> ExecuteCommandAsync(
        HttpContext context,
        AdminCommandCoordinator coordinator,
        IAdminAuditStore auditStore,
        ILogger<Program> logger,
        string operation,
        Guid documentId,
        Guid? revisionId,
        Func<long, Guid, CancellationToken, Task<AdminCommandOutcome>> execute,
        Func<long, Guid, CancellationToken, Task<AdminCommandOutcome?>> reconcile)
    {
        if (!Guid.TryParseExact(
                context.Request.Headers["Idempotency-Key"].ToString(),
                "D",
                out var requestKey) ||
            requestKey == Guid.Empty)
        {
            return Problem(StatusCodes.Status400BadRequest, "invalid_request");
        }

        if (!long.TryParse(
                context.User.FindFirstValue(ClaimTypes.NameIdentifier),
                CultureInfo.InvariantCulture,
                out var ownerId) ||
            ownerId <= 0)
        {
            return Problem(StatusCodes.Status401Unauthorized, "authentication_required");
        }

        AdminCommandResult result;
        try
        {
            result = await coordinator.ExecuteAsync(
                new AdminCommandRequest(
                    ownerId,
                    requestKey,
                    operation,
                    CreateFingerprint(operation, documentId, revisionId),
                    documentId,
                    revisionId),
                token => execute(ownerId, requestKey, token),
                token => reconcile(ownerId, requestKey, token),
                context.RequestAborted);
        }
        catch (NpgsqlException)
        {
            logger.LogWarning("A knowledge lifecycle operation could not reach its persistence store.");
            return Problem(StatusCodes.Status503ServiceUnavailable, "admin_unavailable");
        }
        catch (Exception exception) when (exception.GetBaseException() is NpgsqlException)
        {
            logger.LogWarning("A knowledge lifecycle operation could not update its persistence store.");
            return Problem(StatusCodes.Status503ServiceUnavailable, "admin_unavailable");
        }
        catch (TimeoutException)
        {
            logger.LogWarning("A knowledge lifecycle operation timed out while accessing persistence.");
            return Problem(StatusCodes.Status503ServiceUnavailable, "admin_unavailable");
        }

        var outcome = result.Outcome
            ?? throw new InvalidOperationException("The lifecycle command returned no outcome.");
        if (result.Disposition == AdminCommandDisposition.Conflict ||
            outcome.Code is "idempotency_conflict" or "operation_in_progress")
        {
            return Problem(StatusCodes.Status409Conflict, outcome.Code);
        }

        if (outcome.IsFailure)
        {
            var statusCode = outcome.Code switch
            {
                "document_not_found" or "revision_not_found" => StatusCodes.Status404NotFound,
                "admin_unavailable" => StatusCodes.Status503ServiceUnavailable,
                _ => StatusCodes.Status409Conflict
            };
            return Problem(statusCode, outcome.Code);
        }

        var response = new AdminLifecycleResponse(
            outcome.DocumentId ?? documentId,
            outcome.RevisionId,
            outcome.Code);
        if (operation == ReindexOperation && result.Disposition == AdminCommandDisposition.Executed)
        {
            return Results.Created(
                $"/api/admin/knowledge/documents/{response.DocumentId}/revisions/{response.RevisionId}",
                response);
        }

        return Results.Ok(response);
    }

    private static async Task<AdminCommandOutcome?> FindAuditedOutcomeAsync(
        IAdminAuditStore auditStore,
        long ownerId,
        Guid requestKey,
        string operation,
        CancellationToken cancellationToken)
    {
        var audit = await auditStore.FindByRequestAsync(ownerId, requestKey, cancellationToken);
        if (audit is null || audit.Operation != operation)
        {
            return null;
        }

        var succeeded = audit.Outcome is "published" or "reindex_staged" or "retracted";
        return new AdminCommandOutcome(
            audit.Outcome,
            audit.DocumentId,
            audit.RevisionId,
            IsFailure: !succeeded);
    }

    private static Task AppendAuditAsync(
        IAdminAuditStore auditStore,
        long ownerId,
        Guid requestKey,
        string operation,
        AdminCommandOutcome outcome,
        CancellationToken cancellationToken) =>
        auditStore.AppendAsync(
            new AdminAuditEvent(
                Guid.NewGuid(),
                DateTimeOffset.UtcNow,
                ownerId,
                operation,
                outcome.Code,
                requestKey,
                outcome.DocumentId,
                outcome.RevisionId),
            cancellationToken);

    private static string CreateFingerprint(string operation, Guid documentId, Guid? revisionId)
    {
        var canonical = Encoding.UTF8.GetBytes(
            $"{operation}:{documentId:N}:{revisionId?.ToString("N", CultureInfo.InvariantCulture) ?? "-"}");
        return Convert.ToHexStringLower(SHA256.HashData(canonical));
    }

    private static Guid CreateRequestId(Guid requestKey, string purpose)
    {
        var seed = Encoding.UTF8.GetBytes($"portfolio-admin:{purpose}:{requestKey:N}");
        return new Guid(SHA256.HashData(seed).AsSpan(0, 16));
    }

    private static AdminCommandOutcome Failure(string code, Guid documentId, Guid? revisionId) =>
        new(code, documentId, revisionId, IsFailure: true);

    private static IResult Problem(int statusCode, string code) =>
        Results.Problem(
            statusCode: statusCode,
            title: code,
            extensions: new Dictionary<string, object?> { ["code"] = code });

    private sealed record AdminLifecycleResponse(
        Guid DocumentId,
        Guid? RevisionId,
        string Code);
}
