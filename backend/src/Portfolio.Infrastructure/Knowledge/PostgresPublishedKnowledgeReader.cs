using Microsoft.EntityFrameworkCore;
using Npgsql;
using Pgvector.EntityFrameworkCore;
using Portfolio.Application.Knowledge;
using Portfolio.Infrastructure.Knowledge.Persistence;

namespace Portfolio.Infrastructure.Knowledge;

// Supply a dedicated read-only data source with access to the published view.
public sealed class PostgresPublishedKnowledgeReader(NpgsqlDataSource dataSource) : IPublishedKnowledgeReader
{
    public async Task<IReadOnlyList<PublishedPassage>> SearchAsync(
        string normalizedQuery,
        string locale,
        int limit,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(normalizedQuery) ||
            normalizedQuery.Length > PublishedKnowledgeLimits.MaximumQueryLength ||
            locale is not ("es" or "en") ||
            limit is < 1 or > PublishedKnowledgeLimits.MaximumResultLimit)
        {
            throw new ArgumentException("Invalid published knowledge search request.");
        }

        await using var context = CreateContext();
        return await context.Database.SqlQuery<PublishedPassage>($"""
            WITH search_query AS (
                SELECT plainto_tsquery('pg_catalog.simple'::regconfig, {normalizedQuery}) AS terms
            )
            SELECT passage.id AS "Id", passage.document_id AS "DocumentId",
                   passage.revision_id AS "RevisionId", passage.title AS "Title",
                   passage.locale AS "Locale", passage.ordinal AS "Ordinal",
                   passage.passage AS "Text", passage.approved_at AS "ApprovedAt"
            FROM knowledge.published_chunks AS passage
            CROSS JOIN search_query
            WHERE passage.locale = {locale}
              AND passage.lexical_document @@ search_query.terms
            ORDER BY ts_rank_cd(passage.lexical_document, search_query.terms) DESC,
                     passage.approved_at DESC, passage.id
            LIMIT {limit}
            """).ToListAsync(cancellationToken);
    }

    public async Task<PublishedPassage?> FetchAsync(Guid chunkId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var context = CreateContext();
        // Keep this projection bound to the restricted database view, never base tables.
        return await context.Database.SqlQuery<PublishedPassage>($"""
            SELECT id AS "Id", document_id AS "DocumentId", revision_id AS "RevisionId",
                   title AS "Title", locale AS "Locale", ordinal AS "Ordinal",
                   passage AS "Text", approved_at AS "ApprovedAt"
            FROM knowledge.published_chunks WHERE id = {chunkId}
            """).SingleOrDefaultAsync(cancellationToken);
    }

    private PortfolioDbContext CreateContext() => new(
        new DbContextOptionsBuilder<PortfolioDbContext>()
            .UseNpgsql(dataSource, options => options.UseVector())
            .Options);
}
