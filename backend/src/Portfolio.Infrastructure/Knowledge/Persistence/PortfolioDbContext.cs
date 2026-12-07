using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Npgsql;
using NpgsqlTypes;
using Pgvector;
using Pgvector.EntityFrameworkCore;

namespace Portfolio.Infrastructure.Knowledge.Persistence;

// Persistence-only types: domain invariants and application contracts remain independent of EF.
public sealed class PortfolioDbContext(DbContextOptions<PortfolioDbContext> options) : DbContext(options)
{
    public DbSet<DocumentRow> Documents => Set<DocumentRow>();
    public DbSet<RevisionRow> Revisions => Set<RevisionRow>();
    public DbSet<ChunkRow> Chunks => Set<ChunkRow>();
    public DbSet<EmbeddingGenerationRow> EmbeddingGenerations => Set<EmbeddingGenerationRow>();
    public DbSet<EmbeddingRow> Embeddings => Set<EmbeddingRow>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.HasDefaultSchema("knowledge");
        model.HasPostgresExtension("public", "vector");

        var documents = model.Entity<DocumentRow>();
        documents.ToTable("documents");
        documents.HasKey(x => x.Id).HasName("documents_pkey");
        documents.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        documents.Property(x => x.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
        documents.Property(x => x.PublishedRevisionId).HasColumnName("published_revision_id");
        documents.Property(x => x.PublicationReady).HasColumnName("publication_ready")
            .HasComputedColumnSql("CASE WHEN published_revision_id IS NOT NULL THEN true ELSE NULL END", stored: true);

        var revisions = model.Entity<RevisionRow>();
        revisions.ToTable("revisions", t =>
        {
            t.HasCheckConstraint("revisions_revision_number_check", "revision_number > 0");
            t.HasCheckConstraint("revisions_title_check", "char_length(btrim(title)) BETWEEN 1 AND 200");
            t.HasCheckConstraint("revisions_locale_check", "locale IN ('es', 'en')");
            t.HasCheckConstraint("revisions_source_reference_check", "char_length(btrim(source_reference)) BETWEEN 1 AND 2000");
            t.HasCheckConstraint("revisions_content_check", "octet_length(content) BETWEEN 1 AND 262144 AND btrim(content) <> ''");
            t.HasCheckConstraint("revisions_content_hash_check", "content_hash ~ '^[0-9a-f]{64}$'");
            t.HasCheckConstraint("revisions_approved_at_check", "approved_at >= created_at");
            t.HasCheckConstraint("revisions_indexed_at_check", "indexed_at IS NULL OR (approved_at IS NOT NULL AND indexed_at >= approved_at)");
        });
        revisions.HasKey(x => x.Id).HasName("revisions_pkey");
        revisions.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        revisions.Property(x => x.DocumentId).HasColumnName("document_id");
        revisions.Property(x => x.RevisionNumber).HasColumnName("revision_number");
        revisions.Property(x => x.Title).HasColumnName("title").IsRequired();
        revisions.Property(x => x.Locale).HasColumnName("locale").IsRequired();
        revisions.Property(x => x.SourceReference).HasColumnName("source_reference").IsRequired();
        revisions.Property(x => x.Content).HasColumnName("content").IsRequired();
        revisions.Property(x => x.ContentHash).HasColumnName("content_hash").IsRequired();
        revisions.Property(x => x.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
        revisions.Property(x => x.ApprovedAt).HasColumnName("approved_at");
        revisions.Property(x => x.IndexedAt).HasColumnName("indexed_at");
        revisions.Property(x => x.PublicationReady).HasColumnName("publication_ready")
            .HasComputedColumnSql("approved_at IS NOT NULL AND indexed_at IS NOT NULL", stored: true);
        revisions.HasOne<DocumentRow>().WithMany().HasForeignKey(x => x.DocumentId)
            .OnDelete(DeleteBehavior.NoAction).HasConstraintName("revisions_document_id_fkey");
        revisions.HasIndex(x => new { x.DocumentId, x.RevisionNumber }).IsUnique()
            .HasDatabaseName("revisions_document_id_revision_number_key");

        // This mutable computed value must not become an EF tracked alternate key.
        // The initial migration must create the active_revision composite FK explicitly.
        revisions.HasIndex(x => new { x.DocumentId, x.Id, x.PublicationReady }).IsUnique()
            .HasDatabaseName("revisions_document_id_id_publication_ready_key");

        var chunks = model.Entity<ChunkRow>();
        chunks.ToTable("chunks", t =>
        {
            t.HasCheckConstraint("chunks_ordinal_check", "ordinal >= 0");
            t.HasCheckConstraint("chunks_start_offset_check", "start_offset >= 0");
            t.HasCheckConstraint("chunks_end_offset_check", "end_offset > start_offset");
            t.HasCheckConstraint("chunks_passage_check", "char_length(btrim(passage)) BETWEEN 1 AND 8000");
        });
        chunks.HasKey(x => x.Id).HasName("chunks_pkey");
        chunks.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        chunks.Property(x => x.RevisionId).HasColumnName("revision_id");
        chunks.Property(x => x.Ordinal).HasColumnName("ordinal");
        chunks.Property(x => x.StartOffset).HasColumnName("start_offset");
        chunks.Property(x => x.EndOffset).HasColumnName("end_offset");
        chunks.Property(x => x.Passage).HasColumnName("passage").IsRequired();
        chunks.Property(x => x.LexicalDocument).HasColumnName("lexical_document").HasColumnType("tsvector")
            .HasComputedColumnSql("to_tsvector('pg_catalog.simple'::regconfig, passage)", stored: true).IsRequired(false);
        chunks.HasOne<RevisionRow>().WithMany().HasForeignKey(x => x.RevisionId)
            .OnDelete(DeleteBehavior.NoAction).HasConstraintName("chunks_revision_id_fkey");
        chunks.HasIndex(x => new { x.RevisionId, x.Ordinal }).IsUnique().HasDatabaseName("chunks_revision_id_ordinal_key");
        chunks.HasIndex(x => x.LexicalDocument).HasMethod("gin").HasDatabaseName("chunks_lexical_document_idx");

        var generations = model.Entity<EmbeddingGenerationRow>();
        generations.ToTable("embedding_generations", t =>
        {
            t.HasCheckConstraint("embedding_generations_provider_check", "char_length(btrim(provider)) BETWEEN 1 AND 120");
            t.HasCheckConstraint("embedding_generations_model_check", "char_length(btrim(model)) BETWEEN 1 AND 200");
            t.HasCheckConstraint("embedding_generations_model_version_check", "char_length(btrim(model_version)) BETWEEN 1 AND 120");
            t.HasCheckConstraint("embedding_generations_dimensions_check", "dimensions BETWEEN 1 AND 16000");
        });
        generations.HasKey(x => x.Id).HasName("embedding_generations_pkey");
        generations.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        generations.Property(x => x.Provider).HasColumnName("provider").IsRequired();
        generations.Property(x => x.Model).HasColumnName("model").IsRequired();
        generations.Property(x => x.ModelVersion).HasColumnName("model_version").IsRequired();
        generations.Property(x => x.Dimensions).HasColumnName("dimensions");
        generations.Property(x => x.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
        generations.HasAlternateKey(x => new { x.Id, x.Dimensions }).HasName("embedding_generations_id_dimensions_key");

        var embeddings = model.Entity<EmbeddingRow>();
        embeddings.ToTable("embeddings", t => t.HasCheckConstraint(
            "embeddings_check", "public.vector_dims(embedding) = dimensions"));
        embeddings.HasKey(x => new { x.ChunkId, x.GenerationId }).HasName("embeddings_pkey");
        embeddings.Property(x => x.ChunkId).HasColumnName("chunk_id");
        embeddings.Property(x => x.GenerationId).HasColumnName("generation_id");
        embeddings.Property(x => x.Dimensions).HasColumnName("dimensions");
        // No fixed dimension: each generation has its own model and dimension.
        embeddings.Property(x => x.Embedding).HasColumnName("embedding").HasColumnType("vector").IsRequired();
        embeddings.HasOne<ChunkRow>().WithMany().HasForeignKey(x => x.ChunkId)
            .OnDelete(DeleteBehavior.NoAction).HasConstraintName("embeddings_chunk_id_fkey");
        embeddings.HasOne<EmbeddingGenerationRow>().WithMany()
            .HasForeignKey(x => new { x.GenerationId, x.Dimensions })
            .HasPrincipalKey(x => new { x.Id, x.Dimensions })
            .OnDelete(DeleteBehavior.NoAction).HasConstraintName("embeddings_generation_id_dimensions_fkey");
    }
}

public sealed class PortfolioDbContextFactory : IDesignTimeDbContextFactory<PortfolioDbContext>
{
    public PortfolioDbContext CreateDbContext(string[] args)
    {
        // Design-time scaffolding remains offline unless the dedicated migration job
        // explicitly supplies its connection. Never use the API's runtime credentials.
        var configured = Environment.GetEnvironmentVariable("PORTFOLIO_MIGRATION_CONNECTION");
        var connection = configured is null
            ? "Host=127.0.0.1;Port=1;Database=portfolio_design_only;Username=design_only;Timeout=1"
            : ValidateHostedMigrationConnection(configured);
        var options = new DbContextOptionsBuilder<PortfolioDbContext>()
            .UseNpgsql(connection, npgsql => npgsql.UseVector())
            .Options;
        return new PortfolioDbContext(options);
    }

    public static string ValidateHostedMigrationConnection(string connection)
    {
        NpgsqlConnectionStringBuilder settings;
        try
        {
            settings = new NpgsqlConnectionStringBuilder(connection);
        }
        catch (ArgumentException)
        {
            // Do not include potentially sensitive connection-string contents.
            throw new InvalidOperationException("Invalid portfolio migration connection configuration.");
        }

        if (settings.Database != "portfolio" || settings.Username != "portfolio_migrator" ||
            string.IsNullOrWhiteSpace(settings.Host) || settings.Host.Contains(',') ||
            string.IsNullOrWhiteSpace(settings.Password) ||
            settings.SslMode != SslMode.VerifyFull)
        {
            throw new InvalidOperationException(
                "Hosted migrations require the portfolio database, dedicated migration role and VerifyFull TLS.");
        }

        // Keep EF history in public regardless of role/database search_path defaults.
        settings.SearchPath = "public";
        return settings.ConnectionString;
    }
}

public sealed class DocumentRow
{
    public Guid Id { get; set; }
    public DateTime CreatedAt { get; set; }
    public Guid? PublishedRevisionId { get; set; }
    public bool? PublicationReady { get; private set; }
}

public sealed class RevisionRow
{
    public Guid Id { get; set; }
    public Guid DocumentId { get; set; }
    public int RevisionNumber { get; set; }
    public string Title { get; set; } = "";
    public string Locale { get; set; } = "";
    public string SourceReference { get; set; } = "";
    public string Content { get; set; } = "";
    public string ContentHash { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public DateTime? IndexedAt { get; set; }
    public bool? PublicationReady { get; private set; }
}

public sealed class ChunkRow
{
    public Guid Id { get; set; }
    public Guid RevisionId { get; set; }
    public int Ordinal { get; set; }
    public int StartOffset { get; set; }
    public int EndOffset { get; set; }
    public string Passage { get; set; } = "";
    public NpgsqlTsVector? LexicalDocument { get; private set; }
}

public sealed class EmbeddingGenerationRow
{
    public Guid Id { get; set; }
    public string Provider { get; set; } = "";
    public string Model { get; set; } = "";
    public string ModelVersion { get; set; } = "";
    public int Dimensions { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class EmbeddingRow
{
    public Guid ChunkId { get; set; }
    public Guid GenerationId { get; set; }
    public int Dimensions { get; set; }
    public Vector Embedding { get; set; } = null!;
}
