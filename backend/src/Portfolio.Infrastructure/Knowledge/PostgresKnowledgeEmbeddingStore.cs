using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Pgvector.EntityFrameworkCore;
using Portfolio.Application.Ai;
using Portfolio.Application.Knowledge;
using Portfolio.Domain.Knowledge;
using Portfolio.Infrastructure.Knowledge.Persistence;

namespace Portfolio.Infrastructure.Knowledge;

public sealed class PostgresKnowledgeEmbeddingStore(NpgsqlDataSource dataSource) : IKnowledgeEmbeddingStore
{
    public async Task<bool> StoreAsync(Guid revisionId, EmbeddingModelDescriptor model,
        IReadOnlyList<KnowledgeChunk> chunks, IReadOnlyList<EmbeddedVector> vectors, CancellationToken cancellationToken)
    {
        if (chunks.Count == 0 || chunks.Count != vectors.Count || vectors.Any(vector =>
            EmbeddingCompatibility.Evaluate(model, vector.Model) != EmbeddingCompatibilityStatus.Compatible ||
            vector.Values.Count != model.Dimensions || vector.Values.Any(value => !float.IsFinite(value))))
        {
            return false;
        }

        await using var context = new PortfolioDbContext(new DbContextOptionsBuilder<PortfolioDbContext>()
            .UseNpgsql(dataSource, options => options.UseVector()).Options);
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var generation = EmbeddingGenerationIdentity.For(model);
        await context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO knowledge.embedding_generations (id, provider, model, model_version, dimensions, created_at)
            VALUES ({generation}, {model.ModelId.Split('/')[0]}, {model.ModelId}, {model.ModelVersion}, {model.Dimensions}, now())
            ON CONFLICT (id) DO NOTHING
            """, cancellationToken);

        for (var index = 0; index < chunks.Count; index++)
        {
            var vectorText = VectorText(vectors[index]);
            var inserted = await context.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO knowledge.embeddings (chunk_id, generation_id, dimensions, embedding)
                SELECT c.id, {generation}, {model.Dimensions}, CAST({vectorText} AS public.vector)
                FROM knowledge.chunks c
                JOIN knowledge.revisions r ON r.id = c.revision_id
                WHERE c.id = {chunks[index].Id} AND r.id = {revisionId} AND r.approved_at IS NOT NULL
                ON CONFLICT (chunk_id, generation_id) DO NOTHING
                """, cancellationToken);
            if (inserted == 0 && !await context.Embeddings.AnyAsync(row =>
                    row.ChunkId == chunks[index].Id && row.GenerationId == generation, cancellationToken))
            {
                return false;
            }
        }

        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    internal static string VectorText(EmbeddedVector vector) =>
        "[" + string.Join(",", vector.Values.Select(value => value.ToString("R", CultureInfo.InvariantCulture))) + "]";
}
