using Microsoft.EntityFrameworkCore;
using Npgsql;
using Pgvector.EntityFrameworkCore;
using Portfolio.Application.Knowledge;
using Portfolio.Infrastructure.Knowledge.Persistence;

namespace Portfolio.Infrastructure.Knowledge;

// Supply a dedicated read-only data source with access to the published view.
public sealed class PostgresPublishedKnowledgeReader(NpgsqlDataSource dataSource) : IPublishedKnowledgeReader
{
    public async Task<PublishedPassage?> FetchAsync(Guid chunkId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var context = new PortfolioDbContext(new DbContextOptionsBuilder<PortfolioDbContext>()
            .UseNpgsql(dataSource, options => options.UseVector()).Options);
        // Keep this projection bound to the restricted database view, never base tables.
        return await context.Database.SqlQuery<PublishedPassage>($"""
            SELECT id AS "Id", document_id AS "DocumentId", revision_id AS "RevisionId",
                   title AS "Title", locale AS "Locale", ordinal AS "Ordinal",
                   passage AS "Text", approved_at AS "ApprovedAt"
            FROM knowledge.published_chunks WHERE id = {chunkId}
            """).SingleOrDefaultAsync(cancellationToken);
    }
}
