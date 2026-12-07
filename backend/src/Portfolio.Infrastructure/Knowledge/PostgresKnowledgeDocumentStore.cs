using Microsoft.EntityFrameworkCore;
using Npgsql;
using Pgvector.EntityFrameworkCore;
using Portfolio.Application.Knowledge;
using Portfolio.Domain.Knowledge;
using Portfolio.Infrastructure.Knowledge.Persistence;

namespace Portfolio.Infrastructure.Knowledge;

public sealed class PostgresKnowledgeDocumentStore(NpgsqlDataSource dataSource) : IKnowledgeDocumentStore
{
    private PortfolioDbContext CreateContext() => new(
        new DbContextOptionsBuilder<PortfolioDbContext>()
            .UseNpgsql(dataSource, options => options.UseVector())
            .Options);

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
        await context.Database.ExecuteSqlInterpolatedAsync($"""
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
            ContentHash = revision.ContentHash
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
            row.Locale, row.SourceReference, row.Content);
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
        var locked = await context.Database.SqlQuery<string>($"""
            SELECT content AS "Value" FROM knowledge.revisions
            WHERE id = {revisionId} AND approved_at IS NOT NULL AND indexed_at IS NULL
            FOR UPDATE
            """).ToListAsync(cancellationToken);
        var content = locked.SingleOrDefault();
        if (content is null)
        {
            return false;
        }

        KnowledgeChunk.ValidateIndex(content, snapshot);
        context.Chunks.AddRange(snapshot.Select(chunk => new ChunkRow
        {
            Id = chunk.Id,
            RevisionId = revisionId,
            Ordinal = chunk.Ordinal,
            StartOffset = chunk.StartOffset,
            EndOffset = chunk.EndOffset,
            Passage = chunk.Passage
        }));
        await context.SaveChangesAsync(cancellationToken);
        await context.Revisions.Where(r => r.Id == revisionId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(r => r.IndexedAt, r => (DateTime?)DateTime.UtcNow),
                cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<bool> PublishAsync(Guid documentId, Guid revisionId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var context = CreateContext();
        return await context.Documents.Where(d => d.Id == documentId &&
                context.Revisions.Any(r => r.Id == revisionId && r.DocumentId == d.Id &&
                    r.PublicationReady == true && context.Chunks.Any(c => c.RevisionId == r.Id)))
            .ExecuteUpdateAsync(setters => setters.SetProperty(d => d.PublishedRevisionId, (Guid?)revisionId),
                cancellationToken) == 1;
    }

    public async Task<bool> RetractAsync(Guid documentId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var context = CreateContext();
        return await context.Documents
            .Where(d => d.Id == documentId && d.PublishedRevisionId != null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(d => d.PublishedRevisionId, (Guid?)null),
                cancellationToken) == 1;
    }
}
