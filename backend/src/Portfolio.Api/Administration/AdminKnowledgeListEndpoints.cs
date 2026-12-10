using System.Globalization;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Npgsql;
using Portfolio.Application.Knowledge;

namespace Portfolio.Api.Administration;

public static class AdminKnowledgeListEndpoints
{
    private const int DefaultPageSize = 20;
    private const int MaximumPageSize = 50;
    private const int MaximumCursorLength = 128;

    public static void MapAdminKnowledgeListEndpoints(this WebApplication app)
    {
        app.MapGroup("/api/admin/knowledge")
            .RequireAuthorization(AdminAuthentication.OwnerPolicy)
            .RequireRateLimiting(AdminRequestSecurity.OwnerOperationRateLimitPolicy)
            .MapGet("/documents", ListAsync);
    }

    private static async Task<IResult> ListAsync(
        HttpContext context,
        [FromServices] KnowledgeDocumentWorkflow workflow,
        [FromServices] ILogger<Program> logger)
    {
        var query = context.Request.Query;
        if (!TryReadPageSize(query, out var limit) ||
            !TryReadCursor(query, out var cursor))
        {
            return Problem(StatusCodes.Status400BadRequest, "invalid_request");
        }

        try
        {
            var page = await workflow.ListSummariesAsync(cursor, limit, context.RequestAborted);
            return Results.Ok(new AdminKnowledgeListResponse(
                page.Items.Select(ToResponse).ToArray(),
                page.NextCursor is null ? null : EncodeCursor(page.NextCursor),
                page.PreviousCursor is null ? null : EncodeCursor(page.PreviousCursor)));
        }
        catch (NpgsqlException)
        {
            logger.LogWarning("The administrator document list could not reach its persistence store.");
            return Problem(StatusCodes.Status503ServiceUnavailable, "admin_unavailable");
        }
        catch (Exception exception) when (exception.GetBaseException() is NpgsqlException)
        {
            logger.LogWarning("The administrator document list could not read its persistence store.");
            return Problem(StatusCodes.Status503ServiceUnavailable, "admin_unavailable");
        }
        catch (TimeoutException)
        {
            logger.LogWarning("The administrator document list timed out while accessing persistence.");
            return Problem(StatusCodes.Status503ServiceUnavailable, "admin_unavailable");
        }
    }

    private static bool TryReadPageSize(IQueryCollection query, out int limit)
    {
        limit = DefaultPageSize;
        if (!query.TryGetValue("limit", out var values))
        {
            return true;
        }

        return values.Count == 1 &&
            int.TryParse(values[0], NumberStyles.None, CultureInfo.InvariantCulture, out limit) &&
            limit is >= 1 and <= MaximumPageSize;
    }

    private static bool TryReadCursor(IQueryCollection query, out KnowledgeDocumentCursor? cursor)
    {
        cursor = null;
        if (!query.TryGetValue("cursor", out var values))
        {
            return true;
        }

        return values.Count == 1 && values[0] is { Length: > 0 } value &&
            TryDecodeCursor(value, out cursor);
    }

    private static bool TryDecodeCursor(string value, out KnowledgeDocumentCursor? cursor)
    {
        cursor = null;
        if (value.Length > MaximumCursorLength ||
            value.Any(character => !IsBase64UrlCharacter(character)) ||
            value.Length % 4 == 1)
        {
            return false;
        }

        try
        {
            var base64 = value.Replace('-', '+').Replace('_', '/');
            base64 += new string('=', (4 - base64.Length % 4) % 4);
            var payload = Encoding.UTF8.GetString(Convert.FromBase64String(base64));
            var fields = payload.Split(':');
            if (fields.Length != 3 ||
                !long.TryParse(fields[0], NumberStyles.None, CultureInfo.InvariantCulture, out var ticks) ||
                ticks < DateTime.MinValue.Ticks ||
                ticks > DateTime.MaxValue.Ticks ||
                !Guid.TryParseExact(fields[1], "N", out var documentId))
            {
                return false;
            }

            var direction = fields[2] switch
            {
                "a" => KnowledgeDocumentCursorDirection.After,
                "b" => KnowledgeDocumentCursorDirection.Before,
                _ => (KnowledgeDocumentCursorDirection?)null
            };
            if (direction is null)
            {
                return false;
            }

            cursor = new KnowledgeDocumentCursor(
                new DateTime(ticks, DateTimeKind.Utc),
                documentId,
                direction.Value);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static string EncodeCursor(KnowledgeDocumentCursor cursor)
    {
        var direction = cursor.Direction == KnowledgeDocumentCursorDirection.Before ? "b" : "a";
        var payload = $"{cursor.CreatedAt.Ticks}:{cursor.DocumentId:N}:{direction}";
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(payload))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    private static bool IsBase64UrlCharacter(char character) =>
        character is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9' or '-' or '_';

    private static AdminKnowledgeDocumentSummaryResponse ToResponse(KnowledgeDocumentSummary summary) =>
        new(
            summary.DocumentId,
            summary.Title,
            summary.Locale,
            summary.ActiveRevisionId,
            summary.ActiveRevisionNumber,
            summary.LatestRevisionId,
            summary.LatestRevisionNumber,
            summary.LatestRevisionState.ToString().ToLowerInvariant(),
            summary.PublicationStatus switch
            {
                KnowledgePublicationStatus.NotPublished => "not_published",
                KnowledgePublicationStatus.Published => "published",
                KnowledgePublicationStatus.Retracted => "retracted",
                _ => throw new ArgumentOutOfRangeException(nameof(summary))
            },
            summary.CreatedAt,
            summary.ApprovedAt,
            summary.IndexedAt);

    private static IResult Problem(int statusCode, string code) =>
        Results.Problem(
            statusCode: statusCode,
            title: code,
            extensions: new Dictionary<string, object?> { ["code"] = code });

    private sealed record AdminKnowledgeListResponse(
        IReadOnlyList<AdminKnowledgeDocumentSummaryResponse> Items,
        string? NextCursor,
        string? PreviousCursor);

    private sealed record AdminKnowledgeDocumentSummaryResponse(
        Guid DocumentId,
        string Title,
        string Locale,
        Guid? ActiveRevisionId,
        int? ActiveRevisionNumber,
        Guid LatestRevisionId,
        int LatestRevisionNumber,
        string LatestRevisionState,
        string PublicationStatus,
        DateTime CreatedAt,
        DateTime? ApprovedAt,
        DateTime? IndexedAt);
}
