using Microsoft.EntityFrameworkCore;
using Pgvector;
using Pgvector.EntityFrameworkCore;
using Portfolio.Infrastructure.Knowledge.Persistence;
using Xunit;

namespace Portfolio.Tests;

public sealed class KnowledgeEfModelTests
{
    [Fact]
    public void ModelUsesNativePostgresTypesAndPreservesCoreConstraints()
    {
        using var context = new PortfolioDbContextFactory().CreateDbContext([]);
        var ddl = context.Database.GenerateCreateScript();
        Assert.Contains("CREATE SCHEMA", ddl, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("vector", ddl, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("tsvector", ddl, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("chunks_lexical_document_idx", ddl, StringComparison.Ordinal);
        Assert.Contains("USING gin", ddl, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("revisions_content_hash_check", ddl, StringComparison.Ordinal);
        Assert.Contains("embeddings_generation_id_dimensions_fkey", ddl, StringComparison.Ordinal);
        Assert.Contains("GENERATED ALWAYS AS", ddl, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void VectorDistanceAndGenerationFilterTranslateWithoutConnecting()
    {
        using var context = new PortfolioDbContextFactory().CreateDbContext([]);
        var generation = Guid.NewGuid();
        var queryVector = new Vector(new float[] { 1, 0, 0 });
        var sql = context.Embeddings.Where(e => e.GenerationId == generation)
            .OrderBy(e => e.Embedding.CosineDistance(queryVector))
            .Take(10).ToQueryString();
        Assert.Contains("generation_id", sql, StringComparison.Ordinal);
        Assert.Contains("<=>", sql, StringComparison.Ordinal);
    }
}
