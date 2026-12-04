using Microsoft.EntityFrameworkCore;
using Npgsql;
using Pgvector.EntityFrameworkCore;
using Portfolio.Infrastructure.Knowledge.Persistence;
using Portfolio.Application.Knowledge;
using Portfolio.Domain.Knowledge;

namespace Portfolio.Infrastructure.Knowledge;

public sealed class PostgresKnowledgeDocumentStore(NpgsqlDataSource dataSource) : IKnowledgeDocumentStore
{
    private PortfolioDbContext CreateContext() => new(
        new DbContextOptionsBuilder<PortfolioDbContext>()
            .UseNpgsql(dataSource, options => options.UseVector())
            .Options);

    public async Task<int> AppendDraftAsync(KnowledgeRevision revision, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var create = new NpgsqlCommand("""
            INSERT INTO knowledge.documents (id) VALUES (@document)
            ON CONFLICT (id) DO NOTHING
            """, connection, transaction);
        create.Parameters.AddWithValue("document", revision.DocumentId);
        await create.ExecuteNonQueryAsync(cancellationToken);

        // Serialize revision numbering per document, including concurrent imports.
        await using var acquire = new NpgsqlCommand("""
            SELECT id FROM knowledge.documents WHERE id = @document FOR UPDATE
            """, connection, transaction);
        acquire.Parameters.AddWithValue("document", revision.DocumentId);
        await acquire.ExecuteScalarAsync(cancellationToken);

        await using var insert = new NpgsqlCommand("""
            INSERT INTO knowledge.revisions
                (id, document_id, revision_number, title, locale, source_reference, content, content_hash)
            SELECT @revision, @document, COALESCE(MAX(revision_number), 0) + 1,
                @title, @locale, @source, @content, @hash
            FROM knowledge.revisions WHERE document_id = @document
            RETURNING revision_number
            """, connection, transaction);
        insert.Parameters.AddWithValue("revision", revision.Id);
        insert.Parameters.AddWithValue("document", revision.DocumentId);
        insert.Parameters.AddWithValue("title", revision.Title);
        insert.Parameters.AddWithValue("locale", revision.Locale);
        insert.Parameters.AddWithValue("source", revision.SourceReference);
        insert.Parameters.AddWithValue("content", revision.Content);
        insert.Parameters.AddWithValue("hash", revision.ContentHash);
        var number = (int)(await insert.ExecuteScalarAsync(cancellationToken)
            ?? throw new InvalidOperationException("Revision insert returned no number."));
        await transaction.CommitAsync(cancellationToken);
        return number;
    }

    public Task<bool> ApproveAsync(Guid revisionId, CancellationToken cancellationToken) =>
        ChangeAsync("""
            UPDATE knowledge.revisions SET approved_at = now()
            WHERE id = @id AND approved_at IS NULL AND indexed_at IS NULL
            """, revisionId, cancellationToken);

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
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var select = new NpgsqlCommand("""
            SELECT content FROM knowledge.revisions
            WHERE id = @revision AND approved_at IS NOT NULL AND indexed_at IS NULL
            FOR UPDATE
            """, connection, transaction);
        select.Parameters.AddWithValue("revision", revisionId);
        if (await select.ExecuteScalarAsync(cancellationToken) is not string content)
        {
            return false;
        }

        KnowledgeChunk.ValidateIndex(content, snapshot);
        foreach (var chunk in snapshot)
        {
            await InsertChunkAsync(connection, transaction, revisionId, chunk, cancellationToken);
        }

        await using var complete = new NpgsqlCommand("""
            UPDATE knowledge.revisions SET indexed_at = now() WHERE id = @revision
            """, connection, transaction);
        complete.Parameters.AddWithValue("revision", revisionId);
        await complete.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    private static async Task InsertChunkAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        Guid revisionId, KnowledgeChunk chunk, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand("""
            INSERT INTO knowledge.chunks (id, revision_id, ordinal, start_offset, end_offset, passage)
            VALUES (@id, @revision, @ordinal, @start, @end, @passage)
            """, connection, transaction);
        command.Parameters.AddWithValue("id", chunk.Id);
        command.Parameters.AddWithValue("revision", revisionId);
        command.Parameters.AddWithValue("ordinal", chunk.Ordinal);
        command.Parameters.AddWithValue("start", chunk.StartOffset);
        command.Parameters.AddWithValue("end", chunk.EndOffset);
        command.Parameters.AddWithValue("passage", chunk.Passage);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<bool> PublishAsync(Guid documentId, Guid revisionId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var command = dataSource.CreateCommand("""
            UPDATE knowledge.documents SET published_revision_id = @revision
            WHERE id = @document AND EXISTS (
                SELECT 1 FROM knowledge.revisions r
                WHERE r.id = @revision AND r.document_id = @document AND r.publication_ready
                AND EXISTS (SELECT 1 FROM knowledge.chunks c WHERE c.revision_id = r.id)
            )
            """);
        command.Parameters.AddWithValue("document", documentId);
        command.Parameters.AddWithValue("revision", revisionId);
        return await command.ExecuteNonQueryAsync(cancellationToken) == 1;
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

    private async Task<bool> ChangeAsync(string sql, Guid id, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var command = dataSource.CreateCommand(sql);
        command.Parameters.AddWithValue("id", id);
        return await command.ExecuteNonQueryAsync(cancellationToken) == 1;
    }
}
