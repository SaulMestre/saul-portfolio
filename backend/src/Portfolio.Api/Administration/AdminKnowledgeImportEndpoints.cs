using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Npgsql;
using Portfolio.Application.Administration;
using Portfolio.Application.Knowledge;
using Portfolio.Domain.Knowledge;

namespace Portfolio.Api.Administration;

public static class AdminKnowledgeImportEndpoints
{
    private const string OwnerUploadSourceReference = "owner-upload";
    private const string ImportOperation = "knowledge.import";

    public static void MapAdminKnowledgeImportEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/admin/knowledge")
            .RequireAuthorization(AdminAuthentication.OwnerPolicy)
            .RequireRateLimiting(AdminRequestSecurity.OwnerOperationRateLimitPolicy);

        group.MapPost("/documents", ImportAsync);
        group.MapGet(
            "/documents/{documentId:guid}/revisions/{revisionId:guid}",
            ReviewAsync);
    }

    private static async Task<IResult> ImportAsync(
        HttpContext context,
        [FromServices] KnowledgeIngestion ingestion,
        [FromServices] KnowledgeDocumentWorkflow workflow,
        [FromServices] AdminCommandCoordinator coordinator,
        [FromServices] IAdminAuditStore auditStore,
        [FromServices] ILogger<Program> logger)
    {
        IFormCollection form;
        try
        {
            form = await context.Request.ReadFormAsync(context.RequestAborted);
        }
        catch (InvalidDataException)
        {
            return Problem(StatusCodes.Status400BadRequest, "invalid_request");
        }

        if (!TrySingleValue(form, "title", out var title) ||
            !TrySingleValue(form, "locale", out var locale) ||
            !TrySingleValue(form, "sourceReference", out var sourceReference) ||
            !TrySingleValue(form, "documentId", out var requestedDocumentIdText) ||
            form.Files.Count != 1 ||
            !string.Equals(form.Files[0].Name, "file", StringComparison.Ordinal))
        {
            return Problem(StatusCodes.Status400BadRequest, "invalid_document");
        }

        var requestKeyText = context.Request.Headers["Idempotency-Key"].ToString();
        if (!Guid.TryParseExact(requestKeyText, "D", out var requestKey) || requestKey == Guid.Empty)
        {
            return Problem(StatusCodes.Status400BadRequest, "invalid_request");
        }

        if (string.IsNullOrWhiteSpace(title) || title.Length > 200 ||
            locale is not ("es" or "en") ||
            sourceReference is { Length: > 2000 })
        {
            return Problem(StatusCodes.Status400BadRequest, "invalid_document");
        }

        Guid? requestedDocumentId = null;
        if (requestedDocumentIdText is not null)
        {
            if (!Guid.TryParse(requestedDocumentIdText, out var parsedDocumentId) ||
                parsedDocumentId == Guid.Empty)
            {
                return Problem(StatusCodes.Status400BadRequest, "invalid_document");
            }

            requestedDocumentId = parsedDocumentId;
        }

        var file = form.Files[0];
        var extension = Path.GetExtension(file.FileName);
        if (!string.Equals(extension, ".md", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(extension, ".txt", StringComparison.OrdinalIgnoreCase))
        {
            return Problem(StatusCodes.Status400BadRequest, "invalid_document");
        }

        if (file.Length > KnowledgeRevision.MaximumContentBytes)
        {
            return Problem(StatusCodes.Status413PayloadTooLarge, "request_too_large");
        }

        var content = await ReadFileAsync(file, context.RequestAborted);
        var normalizedSource = string.IsNullOrWhiteSpace(sourceReference)
            ? OwnerUploadSourceReference
            : sourceReference;
        var documentId = requestedDocumentId ?? CreateRequestId(requestKey, "document");
        var revisionId = CreateRequestId(requestKey, "revision");
        var importRequest = new KnowledgeImportRequest(
            documentId,
            revisionId,
            title,
            locale!,
            normalizedSource,
            file.FileName);

        KnowledgeRevision validatedRevision;
        try
        {
            await using var validationStream = new MemoryStream(content, writable: false);
            validatedRevision = await KnowledgeDocumentImport.ReadAsync(
                importRequest,
                validationStream,
                context.RequestAborted);
        }
        catch (DecoderFallbackException)
        {
            return Problem(StatusCodes.Status400BadRequest, "invalid_encoding");
        }
        catch (InvalidProjectMetadataException)
        {
            return Problem(StatusCodes.Status400BadRequest, "invalid_project_metadata");
        }
        catch (ArgumentException)
        {
            return Problem(StatusCodes.Status400BadRequest, "invalid_document");
        }

        var fingerprint = CreateFingerprint(importRequest, extension, content);
        var ownerId = long.Parse(
            context.User.FindFirstValue(ClaimTypes.NameIdentifier)!,
            CultureInfo.InvariantCulture);
        AdminCommandResult command;
        try
        {
            command = await coordinator.ExecuteAsync(
                new AdminCommandRequest(
                    ownerId,
                    requestKey,
                    ImportOperation,
                    fingerprint,
                    documentId,
                    revisionId),
                async cancellationToken =>
                {
                    await using var input = new MemoryStream(content, writable: false);
                    await ingestion.ImportAsync(importRequest, input, cancellationToken);
                    await AppendAuditAsync(
                        auditStore,
                        ownerId,
                        requestKey,
                        documentId,
                        revisionId,
                        cancellationToken);
                    return new AdminCommandOutcome("imported", documentId, revisionId);
                },
                async cancellationToken =>
                {
                    var existing = await workflow.ReviewAsync(documentId, revisionId, cancellationToken);
                    if (existing is null)
                    {
                        return null;
                    }

                    if (!string.Equals(
                        existing.Revision.ContentHash,
                        validatedRevision.ContentHash,
                        StringComparison.Ordinal))
                    {
                        return new AdminCommandOutcome(
                            "operation_conflict",
                            documentId,
                            revisionId,
                            IsFailure: true);
                    }

                    await AppendAuditAsync(
                        auditStore,
                        ownerId,
                        requestKey,
                        documentId,
                        revisionId,
                        cancellationToken);
                    return new AdminCommandOutcome("imported", documentId, revisionId);
                },
                context.RequestAborted);
        }
        catch (NpgsqlException)
        {
            logger.LogWarning("A knowledge import operation could not reach its persistence store.");
            return Problem(StatusCodes.Status503ServiceUnavailable, "admin_unavailable");
        }
        catch (TimeoutException)
        {
            logger.LogWarning("A knowledge import operation timed out while accessing persistence.");
            return Problem(StatusCodes.Status503ServiceUnavailable, "admin_unavailable");
        }

        var outcome = command.Outcome
            ?? throw new InvalidOperationException("The import command returned no outcome.");
        if (command.Disposition == AdminCommandDisposition.Conflict ||
            outcome.Code is "operation_conflict" or "idempotency_conflict" or "operation_in_progress")
        {
            return Problem(StatusCodes.Status409Conflict, outcome.Code);
        }

        if (outcome.IsFailure)
        {
            return Problem(StatusCodes.Status409Conflict, outcome.Code);
        }

        var response = new AdminKnowledgeImportResponse(
            outcome.DocumentId ?? documentId,
            outcome.RevisionId ?? revisionId,
            outcome.Code);
        return command.Disposition == AdminCommandDisposition.Executed
            ? Results.Created(
                $"/api/admin/knowledge/documents/{response.DocumentId}/revisions/{response.RevisionId}",
                response)
            : Results.Ok(response);
    }

    private static async Task<IResult> ReviewAsync(
        Guid documentId,
        Guid revisionId,
        HttpContext context,
        [FromServices] KnowledgeDocumentWorkflow workflow,
        [FromServices] ILogger<Program> logger)
    {
        KnowledgeRevisionReview? review;
        try
        {
            review = await workflow.ReviewAsync(documentId, revisionId, context.RequestAborted);
        }
        catch (NpgsqlException)
        {
            logger.LogWarning("A knowledge revision could not be loaded from its persistence store.");
            return Problem(StatusCodes.Status503ServiceUnavailable, "admin_unavailable");
        }
        catch (TimeoutException)
        {
            logger.LogWarning("A knowledge revision request timed out while accessing persistence.");
            return Problem(StatusCodes.Status503ServiceUnavailable, "admin_unavailable");
        }

        if (review is null)
        {
            return Problem(StatusCodes.Status404NotFound, "revision_not_found");
        }

        var revision = review.Revision;
        return Results.Ok(new AdminKnowledgeRevisionResponse(
            revision.DocumentId,
            revision.Id,
            review.RevisionNumber,
            revision.Title,
            revision.Locale,
            revision.SourceReference,
            revision.ContentHash,
            review.CreatedAt,
            review.ApprovedAt,
            review.IndexedAt,
            review.IsPublished,
            revision.Content));
    }

    private static bool TrySingleValue(
        IFormCollection form,
        string key,
        out string? value)
    {
        var values = form[key];
        value = values.Count == 1 ? values[0] : null;
        return values.Count <= 1;
    }

    private static async Task<byte[]> ReadFileAsync(IFormFile file, CancellationToken cancellationToken)
    {
        await using var input = file.OpenReadStream();
        using var buffer = new MemoryStream((int)file.Length);
        await input.CopyToAsync(buffer, cancellationToken);
        return buffer.ToArray();
    }

    private static string CreateFingerprint(
        KnowledgeImportRequest request,
        string extension,
        byte[] content)
    {
        var contentHash = Convert.ToHexStringLower(SHA256.HashData(content));
        var canonicalRequest = JsonSerializer.SerializeToUtf8Bytes(new
        {
            request.Title,
            request.Locale,
            request.SourceReference,
            Extension = extension.ToLowerInvariant(),
            request.DocumentId,
            ContentHash = contentHash
        });
        return Convert.ToHexStringLower(SHA256.HashData(canonicalRequest));
    }

    private static Guid CreateRequestId(Guid requestKey, string purpose)
    {
        var seed = Encoding.UTF8.GetBytes($"portfolio-admin:{purpose}:{requestKey:N}");
        return new Guid(SHA256.HashData(seed).AsSpan(0, 16));
    }

    private static Task AppendAuditAsync(
        IAdminAuditStore auditStore,
        long ownerId,
        Guid requestKey,
        Guid documentId,
        Guid revisionId,
        CancellationToken cancellationToken) =>
        auditStore.AppendAsync(new AdminAuditEvent(
            Guid.NewGuid(),
            DateTimeOffset.UtcNow,
            ownerId,
            "document.import",
            "succeeded",
            requestKey,
            documentId,
            revisionId), cancellationToken);

    private static IResult Problem(int statusCode, string code) =>
        Results.Problem(
            statusCode: statusCode,
            title: code,
            extensions: new Dictionary<string, object?> { ["code"] = code });

    private sealed record AdminKnowledgeImportResponse(
        Guid DocumentId,
        Guid RevisionId,
        string Code);

    private sealed record AdminKnowledgeRevisionResponse(
        Guid DocumentId,
        Guid RevisionId,
        int RevisionNumber,
        string Title,
        string Locale,
        string SourceReference,
        string ContentHash,
        DateTime CreatedAt,
        DateTime? ApprovedAt,
        DateTime? IndexedAt,
        bool IsPublished,
        string Content);
}
