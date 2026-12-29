using Microsoft.EntityFrameworkCore;
using Npgsql;
using Pgvector.EntityFrameworkCore;
using Portfolio.Application.Ai;
using Portfolio.Application.Knowledge;
using Portfolio.Infrastructure.Knowledge.Persistence;

namespace Portfolio.Infrastructure.Knowledge;

public sealed class PostgresSemanticKnowledgeReader(NpgsqlDataSource dataSource) : ISemanticPublishedKnowledgeReader
{
    public async Task<IReadOnlyList<PublishedKnowledgeItem>> SearchAsync(EmbeddedVector query, string locale, int limit,
        CancellationToken cancellationToken)
    {
        if (locale is not ("es" or "en") || limit is < 1 or > PublishedKnowledgeLimits.MaximumResultLimit ||
            query.Values.Count != query.Model.Dimensions || query.Values.Any(value => !float.IsFinite(value)))
        {
            throw new ArgumentException("Invalid semantic search.");
        }

        var generation = EmbeddingGenerationIdentity.For(query.Model);
        var vector = PostgresKnowledgeEmbeddingStore.VectorText(query);
        await using var context = new PortfolioDbContext(new DbContextOptionsBuilder<PortfolioDbContext>()
            .UseNpgsql(dataSource, options => options.UseVector()).Options);
        return await context.Database.SqlQuery<PublishedKnowledgeItem>($"""
            WITH compatible AS MATERIALIZED (
                SELECT chunk_id, embedding FROM knowledge.published_embeddings
                WHERE generation_id = {generation} AND dimensions = {query.Model.Dimensions}
            )
            SELECT p.id AS "Id", p.document_id AS "DocumentId", p.revision_id AS "RevisionId",
                   p.title AS "Title", p.locale AS "Locale", p.passage AS "Text"
            FROM compatible e JOIN knowledge.published_chunks p ON p.id = e.chunk_id
            WHERE p.locale = {locale}
            ORDER BY e.embedding OPERATOR(public.<=>) CAST({vector} AS public.vector), p.id
            LIMIT {limit}
            """).ToListAsync(cancellationToken);
    }
}
