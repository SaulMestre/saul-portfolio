using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;
using Pgvector.EntityFrameworkCore;
using Portfolio.Application.Knowledge;
using Portfolio.Domain.Knowledge;
using Portfolio.Infrastructure.Knowledge.Persistence;

namespace Portfolio.Infrastructure.Knowledge;

public sealed class PostgresKnowledgeDocumentStore(NpgsqlDataSource dataSource) : IKnowledgeDocumentStore
{
    private const int MaximumSummaryPageSize = 50;

    private const string SummaryQuery = """
        WITH document_summaries AS (
            SELECT d.id AS document_id, d.created_at, latest.title, latest.locale,
                   active.id AS active_revision_id, active.revision_number AS active_revision_number,
                   latest.id AS latest_revision_id, latest.revision_number AS latest_revision_number,
                   latest.latest_revision_state, latest.approved_at, latest.indexed_at,
                   d.has_ever_been_published
            FROM knowledge.documents d
            JOIN LATERAL (
                SELECT r.id, r.revision_number, r.title, r.locale, r.approved_at, r.indexed_at,
                       CASE
                           WHEN d.published_revision_id = r.id THEN 'Published'
                           WHEN r.indexed_at IS NOT NULL THEN 'Indexed'
                           WHEN r.approved_at IS NOT NULL THEN 'Approved'
                           ELSE 'Draft'
                       END AS latest_revision_state
                FROM knowledge.revisions r
                WHERE r.document_id = d.id
                ORDER BY r.revision_number DESC
                LIMIT 1
            ) latest ON TRUE
            LEFT JOIN knowledge.revisions active
                ON active.id = d.published_revision_id AND active.document_id = d.id
        )
        SELECT document_id AS "DocumentId", title AS "Title", locale AS "Locale",
               active_revision_id AS "ActiveRevisionId",
               active_revision_number AS "ActiveRevisionNumber",
               latest_revision_id AS "LatestRevisionId",
               latest_revision_number AS "LatestRevisionNumber",
               latest_revision_state AS "LatestRevisionState",
               CASE
                   WHEN active_revision_id IS NOT NULL THEN 'Published'
                   WHEN has_ever_been_published THEN 'Retracted'
                   ELSE 'NotPublished'
               END AS "PublicationStatus",
               created_at AS "CreatedAt", approved_at AS "ApprovedAt", indexed_at AS "IndexedAt"
        FROM document_summaries
        """;

    private PortfolioDbContext CreateContext() => new(
        new DbContextOptionsBuilder<PortfolioDbContext>()
            .UseNpgsql(dataSource, options => options.UseVector())
            .Options);

    public async Task<KnowledgeDocumentPage> ListSummariesAsync(
        KnowledgeDocumentCursor? cursor,
        int limit,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (limit is < 1 or > MaximumSummaryPageSize)
        {
            throw new ArgumentOutOfRangeException(nameof(limit));
        }

        var parameters = new List<object>
        {
            new NpgsqlParameter("page_limit", NpgsqlDbType.Integer) { Value = limit + 1 }
        };
        var query = SummaryQuery;
        if (cursor is not null)
        {
            parameters.Add(new NpgsqlParameter("cursor_created_at", NpgsqlDbType.TimestampTz)
            {
                Value = cursor.CreatedAt
            });
            parameters.Add(new NpgsqlParameter("cursor_document_id", NpgsqlDbType.Uuid)
            {
                Value = cursor.DocumentId
            });
            query += "\n";
            query += cursor.Direction == KnowledgeDocumentCursorDirection.Before
                ? """
                  WHERE (created_at, document_id) > (@cursor_created_at, @cursor_document_id)
                  ORDER BY created_at ASC, document_id ASC
                  """
                : """
                  WHERE (created_at, document_id) < (@cursor_created_at, @cursor_document_id)
                  ORDER BY created_at DESC, document_id DESC
                  """;
        }
        else
        {
            query += " ORDER BY created_at DESC, document_id DESC";
        }

        query += " LIMIT @page_limit";
        await using var context = CreateContext();
        var rows = await context.Database
            .SqlQueryRaw<KnowledgeDocumentSummaryRow>(query, parameters.ToArray())
            .ToListAsync(cancellationToken);
        var hasMore = rows.Count > limit;
        rows = rows.Take(limit).ToList();

        if (cursor?.Direction == KnowledgeDocumentCursorDirection.Before)
        {
            rows.Reverse();
            var items = rows.Select(MapSummary).ToArray();
            return new KnowledgeDocumentPage(
                items,
                items.Length == 0 ? null : CreateCursor(items[^1], KnowledgeDocumentCursorDirection.After),
                hasMore && items.Length > 0
                    ? CreateCursor(items[0], KnowledgeDocumentCursorDirection.Before)
                    : null);
        }

        var forwardItems = rows.Select(MapSummary).ToArray();
        return new KnowledgeDocumentPage(
            forwardItems,
            hasMore && forwardItems.Length > 0
                ? CreateCursor(forwardItems[^1], KnowledgeDocumentCursorDirection.After)
                : null,
            cursor is not null && forwardItems.Length > 0
                ? CreateCursor(forwardItems[0], KnowledgeDocumentCursorDirection.Before)
                : null);
    }

    public async Task<KnowledgeRevisionReview?> GetRevisionForReviewAsync(Guid documentId, Guid revisionId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var context = CreateContext();
        var result = await (from revision in context.Revisions.AsNoTracking()
                            join document in context.Documents.AsNoTracking() on revision.DocumentId equals document.Id
                            where revision.DocumentId == documentId && revision.Id == revisionId
                            select new { Row = revision, IsPublished = document.PublishedRevisionId == revision.Id })
            .SingleOrDefaultAsync(cancellationToken);
        return result is null ? null : new KnowledgeRevisionReview(
            ReadVerifiedRevision(result.Row), result.Row.RevisionNumber, result.Row.CreatedAt,
            result.Row.ApprovedAt, result.Row.IndexedAt, result.IsPublished);
    }

    public async Task<int> AppendDraftAsync(KnowledgeRevision revision, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var context = CreateContext();
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        // PostgreSQL-specific upsert and lock serialize numbering even for new documents.
        await context.Database.ExecuteSqlAsync($"""
            INSERT INTO knowledge.documents (id) VALUES ({revision.DocumentId})
            ON CONFLICT (id) DO NOTHING
            """, cancellationToken);
        var locked = await context.Database.SqlQuery<Guid>($"""
            SELECT id AS "Value" FROM knowledge.documents WHERE id = {revision.DocumentId} FOR UPDATE
            """).ToListAsync(cancellationToken);
        if (locked.Count != 1)
        {
            throw new InvalidOperationException("Document lock returned no row.");
        }

        var previous = await context.Revisions
            .Where(r => r.DocumentId == revision.DocumentId)
            .MaxAsync(r => (int?)r.RevisionNumber, cancellationToken);
        var number = checked((previous ?? 0) + 1);
        context.Revisions.Add(new RevisionRow
        {
            Id = revision.Id,
            DocumentId = revision.DocumentId,
            RevisionNumber = number,
            Title = revision.Title,
            Locale = revision.Locale,
            SourceReference = revision.SourceReference,
            Content = revision.Content,
            ContentHash = revision.ContentHash,
            ProjectMetadata = Serialize(revision.Project),
            ContentStartOffset = revision.ContentStartOffset
        });
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return number;
    }

    public async Task<bool> ApproveAsync(Guid revisionId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var context = CreateContext();
        return await context.Revisions
            .Where(r => r.Id == revisionId && r.ApprovedAt == null && r.IndexedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(r => r.ApprovedAt, r => (DateTime?)DateTime.UtcNow),
                cancellationToken) == 1;
    }

    public async Task<KnowledgeRevision?> GetApprovedUnindexedRevisionAsync(Guid revisionId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var context = CreateContext();
        var row = await context.Revisions.AsNoTracking()
            .SingleOrDefaultAsync(r => r.Id == revisionId && r.ApprovedAt != null && r.IndexedAt == null,
                cancellationToken);
        if (row is null)
        {
            return null;
        }

        return ReadVerifiedRevision(row);
    }

    private static KnowledgeRevision ReadVerifiedRevision(RevisionRow row)
    {
        var revision = new KnowledgeRevision(row.DocumentId, row.Id, row.Title,
            row.Locale, row.SourceReference, row.Content, Deserialize(row.ProjectMetadata),
            row.ContentStartOffset);
        if (!string.Equals(revision.ContentHash, row.ContentHash, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Stored knowledge revision hash mismatch.");
        }

        return revision;
    }

    public async Task<bool> StoreIndexAsync(Guid revisionId, IReadOnlyList<KnowledgeChunk> chunks,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (chunks.Count is < 1 or > KnowledgeChunk.MaximumChunks)
        {
            throw new ArgumentException("Invalid knowledge chunk count.", nameof(chunks));
        }

        var snapshot = chunks.ToArray();
        await using var context = CreateContext();
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        // Keep the row lock until the entire index and readiness update commit.
        var locked = await context.Database.SqlQuery<IndexSource>($"""
            SELECT content AS "Content", content_start_offset AS "ContentStartOffset"
            FROM knowledge.revisions
            WHERE id = {revisionId} AND approved_at IS NOT NULL AND indexed_at IS NULL
            FOR UPDATE
            """).ToListAsync(cancellationToken);
        var source = locked.SingleOrDefault();
        if (source is null)
        {
            return false;
        }

        KnowledgeChunk.ValidateIndex(source.Content, snapshot, source.ContentStartOffset);
        context.Chunks.AddRange(snapshot.Select(chunk => new ChunkRow
        {
            Id = chunk.Id,
            RevisionId = revisionId,
            Ordinal = chunk.Ordinal,
            StartOffset = chunk.StartOffset,
            EndOffset = chunk.EndOffset,
            Passage = chunk.Passage
        }));
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            await transaction.RollbackAsync(CancellationToken.None);
            return false;
        }

        await context.Revisions.Where(r => r.Id == revisionId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(r => r.IndexedAt, r => (DateTime?)DateTime.UtcNow),
                cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    private static bool IsUniqueViolation(DbUpdateException exception)
    {
        for (var current = exception.InnerException; current is not null; current = current.InnerException)
        {
            if (current is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                return true;
            }

        }

        return false;
    }

    public async Task<bool> PublishAsync(Guid documentId, Guid revisionId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var context = CreateContext();
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var locked = await context.Database.SqlQuery<Guid>($"""
            SELECT id AS "Value" FROM knowledge.documents WHERE id = {documentId} FOR UPDATE
            """).ToListAsync(cancellationToken);
        if (locked.Count == 0)
        {
            return false;
        }

        var revision = await context.Revisions.AsNoTracking()
            .Where(row => row.Id == revisionId && row.DocumentId == documentId &&
                row.PublicationReady == true && context.Chunks.Any(chunk => chunk.RevisionId == row.Id))
            .Select(row => new { row.ProjectMetadata })
            .SingleOrDefaultAsync(cancellationToken);
        if (revision is null)
        {
            return false;
        }

        var metadata = Deserialize(revision.ProjectMetadata);
        try
        {
            var changed = await context.Documents.Where(document => document.Id == documentId)
                .ExecuteUpdateAsync(setters => setters
                        .SetProperty(document => document.PublishedRevisionId, (Guid?)revisionId)
                        .SetProperty(document => document.ActiveProjectId, metadata?.Id)
                        .SetProperty(document => document.HasEverBeenPublished, true),
                    cancellationToken);
            if (changed != 1)
            {
                return false;
            }

            await transaction.CommitAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw new ProjectIdConflictException(exception);
        }
        catch (PostgresException exception) when (
            exception.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw new ProjectIdConflictException(exception);
        }
    }

    public async Task<KnowledgeRetractionOutcome> RetractAsync(
        Guid documentId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var context = CreateContext();
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var locked = await context.Database.SqlQuery<Guid>($"""
            SELECT id AS "Value" FROM knowledge.documents WHERE id = {documentId} FOR UPDATE
            """).ToListAsync(cancellationToken);
        if (locked.Count == 0)
        {
            return KnowledgeRetractionOutcome.NotFound;
        }

        var document = await context.Documents.SingleAsync(
            row => row.Id == documentId,
            cancellationToken);
        if (document.PublishedRevisionId is null)
        {
            return KnowledgeRetractionOutcome.NotPublished;
        }

        await context.Documents.Where(row => row.Id == documentId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(row => row.PublishedRevisionId, (Guid?)null)
                    .SetProperty(row => row.ActiveProjectId, (string?)null),
                cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return KnowledgeRetractionOutcome.Retracted;
    }

    private static KnowledgeDocumentCursor CreateCursor(
        KnowledgeDocumentSummary summary,
        KnowledgeDocumentCursorDirection direction) =>
        new(summary.CreatedAt, summary.DocumentId, direction);

    private static KnowledgeDocumentSummary MapSummary(KnowledgeDocumentSummaryRow row) =>
        new(
            row.DocumentId,
            row.Title,
            row.Locale,
            row.ActiveRevisionId,
            row.ActiveRevisionNumber,
            row.LatestRevisionId,
            row.LatestRevisionNumber,
            row.LatestRevisionState switch
            {
                "Draft" => KnowledgeLatestRevisionState.Draft,
                "Approved" => KnowledgeLatestRevisionState.Approved,
                "Indexed" => KnowledgeLatestRevisionState.Indexed,
                "Published" => KnowledgeLatestRevisionState.Published,
                _ => throw new InvalidOperationException("Unknown knowledge revision state.")
            },
            row.PublicationStatus switch
            {
                "NotPublished" => KnowledgePublicationStatus.NotPublished,
                "Published" => KnowledgePublicationStatus.Published,
                "Retracted" => KnowledgePublicationStatus.Retracted,
                _ => throw new InvalidOperationException("Unknown knowledge publication status.")
            },
            row.CreatedAt,
            row.ApprovedAt,
            row.IndexedAt);

    private static string? Serialize(ProjectMetadata? metadata) =>
        metadata is null ? null : JsonSerializer.Serialize(metadata, JsonSerializerOptions.Web);

    private static ProjectMetadata? Deserialize(string? json)
    {
        if (json is null)
        {
            return null;
        }

        try
        {
            var metadata = JsonSerializer.Deserialize<ProjectMetadata>(json, JsonSerializerOptions.Web)
                ?? throw new JsonException("Project metadata is null.");
            return new ProjectMetadata(
                metadata.Id,
                metadata.English,
                metadata.Spanish,
                metadata.Technologies,
                metadata.Href);
        }
        catch (Exception exception) when (exception is JsonException or ArgumentException)
        {
            throw new InvalidOperationException("Stored project metadata is invalid.", exception);
        }
    }

    private sealed class KnowledgeDocumentSummaryRow
    {
        public KnowledgeDocumentSummaryRow()
        {
        }

        public Guid DocumentId { get; set; }
        public string Title { get; set; } = "";
        public string Locale { get; set; } = "";
        public Guid? ActiveRevisionId { get; set; }
        public int? ActiveRevisionNumber { get; set; }
        public Guid LatestRevisionId { get; set; }
        public int LatestRevisionNumber { get; set; }
        public string LatestRevisionState { get; set; } = "";
        public string PublicationStatus { get; set; } = "";
        public DateTime CreatedAt { get; set; }
        public DateTime? ApprovedAt { get; set; }
        public DateTime? IndexedAt { get; set; }
    }

    private sealed class IndexSource
    {
        public string Content { get; init; } = "";
        public int ContentStartOffset { get; init; }
    }
}
