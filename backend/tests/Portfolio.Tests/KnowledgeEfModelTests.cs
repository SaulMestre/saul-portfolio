using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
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
        Assert.Contains("mfa_challenges_lifetime_check", ddl, StringComparison.Ordinal);
        Assert.Contains("mfa_owner_state_window_check", ddl, StringComparison.Ordinal);
    }

    [Fact]
    public void CommittedMigrationMatchesModelAndPreservesPublicationSecurity()
    {
        using var context = new PortfolioDbContextFactory().CreateDbContext([]);
        var migrations = context.Database.GetMigrations().ToArray();
        Assert.Equal(6, migrations.Length);
        Assert.EndsWith("_InitialKnowledge", migrations[0], StringComparison.Ordinal);
        Assert.EndsWith("_Administration", migrations[1], StringComparison.Ordinal);
        Assert.EndsWith("_PublicationHistory", migrations[2], StringComparison.Ordinal);
        Assert.EndsWith("_AuditRetention", migrations[3], StringComparison.Ordinal);
        Assert.EndsWith("_AdminMfa", migrations[4], StringComparison.Ordinal);
        Assert.EndsWith("_ProjectDocumentMetadata", migrations[5], StringComparison.Ordinal);
        Assert.False(context.Database.HasPendingModelChanges());

        var migrator = context.GetService<IMigrator>();
        var up = migrator.GenerateScript(Migration.InitialDatabase, migrations[^1],
            MigrationsSqlGenerationOptions.Idempotent);
        Assert.Contains("__EFMigrationsHistory", up, StringComparison.Ordinal);
        Assert.Contains("active_revision", up, StringComparison.Ordinal);
        Assert.Contains("FOREIGN KEY", up, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("CREATE VIEW knowledge.published_chunks WITH (security_barrier = true)", up,
            StringComparison.Ordinal);
        Assert.Contains("CREATE VIEW knowledge.published_embeddings WITH (security_barrier = true)", up,
            StringComparison.Ordinal);
        Assert.Contains("REVOKE ALL ON ALL TABLES IN SCHEMA knowledge FROM PUBLIC", up,
            StringComparison.Ordinal);
        Assert.Contains("chunks_lexical_document_idx", up, StringComparison.Ordinal);
        Assert.Contains("vector_dims", up, StringComparison.Ordinal);
        Assert.Contains("CREATE SCHEMA administration", up, StringComparison.Ordinal);
        Assert.Contains("REVOKE ALL ON SCHEMA administration FROM PUBLIC", up, StringComparison.Ordinal);
        Assert.Contains("audit_events_append_only", up, StringComparison.Ordinal);
        Assert.Contains("knowledge.published_projects", up, StringComparison.Ordinal);
        Assert.Contains("documents_active_project_id_key", up, StringComparison.Ordinal);
        Assert.Contains("revisions_project_metadata_offset_check", up, StringComparison.Ordinal);

        Assert.Contains("documents_publication_history_check", up, StringComparison.Ordinal);
        Assert.Contains("prune_audit_events", up, StringComparison.Ordinal);
        Assert.Contains("mfa_challenges", up, StringComparison.Ordinal);
        Assert.Contains("mfa_owner_state", up, StringComparison.Ordinal);
        var adminDown = migrator.GenerateScript(migrations[^1], Migration.InitialDatabase);
        Assert.Contains("DROP TABLE administration.audit_events", adminDown, StringComparison.Ordinal);
        Assert.Contains("DROP SCHEMA administration", adminDown, StringComparison.Ordinal);

        var knowledgeDown = migrator.GenerateScript(migrations[0], Migration.InitialDatabase);
        var dropViews = knowledgeDown.IndexOf("DROP VIEW knowledge.published_embeddings", StringComparison.Ordinal);
        var dropConstraint = knowledgeDown.IndexOf("DROP CONSTRAINT active_revision", StringComparison.Ordinal);
        var dropTables = knowledgeDown.IndexOf("DROP TABLE", StringComparison.OrdinalIgnoreCase);
        Assert.True(dropViews >= 0 && dropConstraint > dropViews && dropTables > dropConstraint,
            "Rollback must remove the dependent views and circular foreign key before dropping tables.");
        Assert.DoesNotContain("DROP EXTENSION", knowledgeDown, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("onceinicial", "portfolio_migrator", "VerifyFull")]
    [InlineData("portfolio", "onceinicial_user", "VerifyFull")]
    [InlineData("portfolio", "portfolio_migrator", "Require")]
    public void HostedMigrationRejectsWrongDatabaseRoleOrTls(string database, string role, string tls)
    {
        var connection = $"Host=example.invalid;Database={database};Username={role};Password=fixture;SSL Mode={tls}";
        Assert.Throws<InvalidOperationException>(() =>
            PortfolioDbContextFactory.ValidateHostedMigrationConnection(connection));
    }

    [Fact]
    public void HostedMigrationUsesExplicitPublicHistorySearchPath()
    {
        var connection = PortfolioDbContextFactory.ValidateHostedMigrationConnection(
            "Host=example.invalid;Database=portfolio;Username=portfolio_migrator;Password=fixture;SSL Mode=VerifyFull;Search Path=other");
        var settings = new NpgsqlConnectionStringBuilder(connection);
        Assert.Equal("public", settings.SearchPath);
        Assert.Equal("portfolio", settings.Database);
        Assert.Throws<InvalidOperationException>(() =>
            PortfolioDbContextFactory.ValidateHostedMigrationConnection("invalid connection string"));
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
