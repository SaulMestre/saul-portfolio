using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Npgsql;
using NpgsqlTypes;
using Pgvector;
using Pgvector.EntityFrameworkCore;
using Portfolio.Infrastructure.Administration.Persistence;

namespace Portfolio.Infrastructure.Knowledge.Persistence;

// Persistence-only types: domain invariants and application contracts remain independent of EF.
public sealed class PortfolioDbContext(DbContextOptions<PortfolioDbContext> options) : DbContext(options)
{
    public DbSet<DocumentRow> Documents => Set<DocumentRow>();
    public DbSet<RevisionRow> Revisions => Set<RevisionRow>();
    public DbSet<ChunkRow> Chunks => Set<ChunkRow>();
    public DbSet<EmbeddingGenerationRow> EmbeddingGenerations => Set<EmbeddingGenerationRow>();
    public DbSet<EmbeddingRow> Embeddings => Set<EmbeddingRow>();
    public DbSet<AdministratorSessionRow> AdministratorSessions => Set<AdministratorSessionRow>();
    public DbSet<MfaChallengeRow> MfaChallenges => Set<MfaChallengeRow>();
    public DbSet<MfaOwnerStateRow> MfaOwnerStates => Set<MfaOwnerStateRow>();
    public DbSet<IdempotencyRecordRow> IdempotencyRecords => Set<IdempotencyRecordRow>();
    public DbSet<AuditEventRow> AuditEvents => Set<AuditEventRow>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.HasDefaultSchema("knowledge");
        model.HasPostgresExtension("public", "vector");

        var documents = model.Entity<DocumentRow>();
        documents.ToTable("documents", t => t.HasCheckConstraint(
            "documents_publication_history_check", "published_revision_id IS NULL OR has_ever_been_published"));
        documents.HasKey(x => x.Id).HasName("documents_pkey");
        documents.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        documents.Property(x => x.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
        documents.Property(x => x.PublishedRevisionId).HasColumnName("published_revision_id");
        documents.Property(x => x.ActiveProjectId).HasColumnName("active_project_id");
        documents.Property(x => x.HasEverBeenPublished).HasColumnName("has_ever_been_published").HasDefaultValue(false);
        documents.Property(x => x.PublicationReady).HasColumnName("publication_ready")
            .HasComputedColumnSql("CASE WHEN published_revision_id IS NOT NULL THEN true ELSE NULL END", stored: true);
        documents.HasIndex(x => x.ActiveProjectId).IsUnique()
            .HasFilter("active_project_id IS NOT NULL")
            .HasDatabaseName("documents_active_project_id_key");

        var revisions = model.Entity<RevisionRow>();
        revisions.ToTable("revisions", t =>
        {
            t.HasCheckConstraint("revisions_revision_number_check", "revision_number > 0");
            t.HasCheckConstraint("revisions_title_check", "char_length(btrim(title)) BETWEEN 1 AND 200");
            t.HasCheckConstraint("revisions_locale_check", "locale IN ('es', 'en')");
            t.HasCheckConstraint("revisions_source_reference_check", "char_length(btrim(source_reference)) BETWEEN 1 AND 2000");
            t.HasCheckConstraint("revisions_content_check", "octet_length(content) BETWEEN 1 AND 262144 AND btrim(content) <> ''");
            t.HasCheckConstraint("revisions_content_hash_check", "content_hash ~ '^[0-9a-f]{64}$'");
            t.HasCheckConstraint(
                "revisions_project_metadata_offset_check",
                "((project_metadata IS NULL AND content_start_offset = 0) OR " +
                "(project_metadata IS NOT NULL AND content_start_offset > 0 AND " +
                "content_start_offset <= octet_length(content)))");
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
        revisions.Property(x => x.ProjectMetadata).HasColumnName("project_metadata").HasColumnType("jsonb");
        revisions.Property(x => x.ContentStartOffset).HasColumnName("content_start_offset")
            .HasDefaultValue(0);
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

        var sessions = model.Entity<AdministratorSessionRow>();
        sessions.ToTable("admin_sessions", "administration", t =>
        {
            t.HasCheckConstraint("admin_sessions_key_hash_check", "session_key_hash ~ '^[0-9a-f]{64}$'");
            t.HasCheckConstraint("admin_sessions_ticket_check", "octet_length(protected_ticket) > 0");
            t.HasCheckConstraint("admin_sessions_activity_check", "last_activity_at >= issued_at");
            t.HasCheckConstraint("admin_sessions_idle_expiry_check",
                "idle_expires_at > last_activity_at AND idle_expires_at <= last_activity_at + interval '30 minutes'");
            t.HasCheckConstraint("admin_sessions_absolute_expiry_check",
                "absolute_expires_at > issued_at AND absolute_expires_at <= issued_at + interval '8 hours'");
            t.HasCheckConstraint("admin_sessions_expiry_order_check", "idle_expires_at <= absolute_expires_at");
        });
        sessions.HasKey(x => x.SessionKeyHash).HasName("admin_sessions_pkey");
        sessions.Property(x => x.SessionKeyHash).HasColumnName("session_key_hash").HasMaxLength(64).IsRequired();
        sessions.Property(x => x.ProtectedTicket).HasColumnName("protected_ticket").IsRequired();
        sessions.Property(x => x.IssuedAt).HasColumnName("issued_at").HasColumnType("timestamp with time zone");
        sessions.Property(x => x.LastActivityAt).HasColumnName("last_activity_at").HasColumnType("timestamp with time zone");
        sessions.Property(x => x.IdleExpiresAt).HasColumnName("idle_expires_at").HasColumnType("timestamp with time zone");
        sessions.Property(x => x.AbsoluteExpiresAt).HasColumnName("absolute_expires_at").HasColumnType("timestamp with time zone");
        sessions.HasIndex(x => x.IdleExpiresAt).HasDatabaseName("admin_sessions_idle_expires_at_idx");
        sessions.HasIndex(x => x.AbsoluteExpiresAt).HasDatabaseName("admin_sessions_absolute_expires_at_idx");

        var mfaOwners = model.Entity<MfaOwnerStateRow>();
        mfaOwners.ToTable("mfa_owner_state", "administration", t =>
        {
            t.HasCheckConstraint("mfa_owner_state_owner_check", "owner_github_id > 0");
            t.HasCheckConstraint("mfa_owner_state_version_check", "credential_version > 0");
            t.HasCheckConstraint("mfa_owner_state_window_check",
                "cardinality(failure_timestamps) BETWEEN 0 AND 5 AND array_position(failure_timestamps, NULL) IS NULL");
        });
        mfaOwners.HasKey(x => x.OwnerGitHubId).HasName("mfa_owner_state_pkey");
        mfaOwners.Property(x => x.OwnerGitHubId).HasColumnName("owner_github_id").ValueGeneratedNever();
        mfaOwners.Property(x => x.CredentialVersion).HasColumnName("credential_version");
        mfaOwners.Property(x => x.LastAcceptedTimeStep).HasColumnName("last_accepted_time_step");
        mfaOwners.Property(x => x.FailureTimestamps).HasColumnName("failure_timestamps")
            .HasColumnType("timestamp with time zone[]").IsRequired();
        mfaOwners.Property(x => x.UpdatedAt).HasColumnName("updated_at")
            .HasColumnType("timestamp with time zone");

        var mfaChallenges = model.Entity<MfaChallengeRow>();
        mfaChallenges.ToTable("mfa_challenges", "administration", t =>
        {
            t.HasCheckConstraint("mfa_challenges_key_hash_check", "challenge_key_hash ~ '^[0-9a-f]{64}$'");
            t.HasCheckConstraint("mfa_challenges_owner_check", "owner_github_id > 0");
            t.HasCheckConstraint("mfa_challenges_version_check", "credential_version > 0");
            t.HasCheckConstraint("mfa_challenges_lifetime_check",
                "expires_at > issued_at AND expires_at <= issued_at + interval '5 minutes'");
            t.HasCheckConstraint("mfa_challenges_consumed_check",
                "consumed_at IS NULL OR consumed_at >= issued_at");
        });
        mfaChallenges.HasKey(x => x.ChallengeKeyHash).HasName("mfa_challenges_pkey");
        mfaChallenges.Property(x => x.ChallengeKeyHash).HasColumnName("challenge_key_hash")
            .HasMaxLength(64).IsRequired();
        mfaChallenges.Property(x => x.OwnerGitHubId).HasColumnName("owner_github_id");
        mfaChallenges.Property(x => x.CredentialVersion).HasColumnName("credential_version");
        mfaChallenges.Property(x => x.IssuedAt).HasColumnName("issued_at")
            .HasColumnType("timestamp with time zone");
        mfaChallenges.Property(x => x.ExpiresAt).HasColumnName("expires_at")
            .HasColumnType("timestamp with time zone");
        mfaChallenges.Property(x => x.ConsumedAt).HasColumnName("consumed_at")
            .HasColumnType("timestamp with time zone");
        mfaChallenges.HasOne<MfaOwnerStateRow>().WithMany().HasForeignKey(x => x.OwnerGitHubId)
            .OnDelete(DeleteBehavior.NoAction).HasConstraintName("mfa_challenges_owner_github_id_fkey");
        mfaChallenges.HasIndex(x => x.ExpiresAt).HasDatabaseName("mfa_challenges_expires_at_idx");

        var idempotency = model.Entity<IdempotencyRecordRow>();
        idempotency.ToTable("idempotency_records", "administration", t =>
        {
            t.HasCheckConstraint("idempotency_owner_check", "owner_github_id > 0");
            t.HasCheckConstraint("idempotency_request_key_check", "request_key <> '00000000-0000-0000-0000-000000000000'");
            t.HasCheckConstraint("idempotency_operation_check", "operation ~ '^[a-z][a-z0-9._-]{0,119}$'");
            t.HasCheckConstraint("idempotency_fingerprint_check", "request_fingerprint ~ '^[0-9a-f]{64}$'");
            t.HasCheckConstraint("idempotency_state_check", "state IN ('in_progress', 'completed', 'failed')");
            t.HasCheckConstraint("idempotency_result_check",
                "(state = 'in_progress' AND result_code IS NULL AND result_document_id IS NULL AND result_revision_id IS NULL) " +
                "OR (state IN ('completed', 'failed') AND result_code IS NOT NULL " +
                "AND result_code ~ '^[a-z][a-z0-9._-]{0,79}$')");
            t.HasCheckConstraint("idempotency_time_order_check",
                "created_at < expires_at AND created_at <= updated_at " +
                "AND expires_at <= created_at + interval '24 hours'");
        });
        idempotency.HasKey(x => x.RecordId).HasName("idempotency_records_pkey");
        idempotency.Property(x => x.RecordId).HasColumnName("record_id").ValueGeneratedNever();
        idempotency.Property(x => x.OwnerGitHubId).HasColumnName("owner_github_id");
        idempotency.Property(x => x.RequestKey).HasColumnName("request_key");
        idempotency.Property(x => x.Operation).HasColumnName("operation").HasMaxLength(120).IsRequired();
        idempotency.Property(x => x.TargetDocumentId).HasColumnName("target_document_id");
        idempotency.Property(x => x.TargetRevisionId).HasColumnName("target_revision_id");
        idempotency.Property(x => x.RequestFingerprint).HasColumnName("request_fingerprint").HasMaxLength(64).IsRequired();
        idempotency.Property(x => x.State).HasColumnName("state").HasMaxLength(20).IsRequired();
        idempotency.Property(x => x.ResultCode).HasColumnName("result_code").HasMaxLength(80);
        idempotency.Property(x => x.ResultDocumentId).HasColumnName("result_document_id");
        idempotency.Property(x => x.ResultRevisionId).HasColumnName("result_revision_id");
        idempotency.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone");
        idempotency.Property(x => x.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamp with time zone");
        idempotency.Property(x => x.ExpiresAt).HasColumnName("expires_at").HasColumnType("timestamp with time zone");
        idempotency.HasIndex(x => new { x.OwnerGitHubId, x.RequestKey }).IsUnique()
            .HasDatabaseName("idempotency_records_owner_github_id_request_key_key");
        idempotency.HasIndex(x => x.ExpiresAt).HasDatabaseName("idempotency_records_expires_at_idx");

        var audit = model.Entity<AuditEventRow>();
        audit.ToTable("audit_events", "administration", t =>
        {
            t.HasCheckConstraint("audit_events_actor_check", "actor_github_id IS NULL OR actor_github_id > 0");
            t.HasCheckConstraint("audit_events_operation_check", "operation ~ '^[a-z][a-z0-9._-]{0,119}$'");
            t.HasCheckConstraint("audit_events_outcome_check", "outcome ~ '^[a-z][a-z0-9._-]{0,79}$'");
        });
        audit.HasKey(x => x.EventId).HasName("audit_events_pkey");
        audit.Property(x => x.EventId).HasColumnName("event_id").ValueGeneratedNever();
        audit.Property(x => x.OccurredAt).HasColumnName("occurred_at").HasColumnType("timestamp with time zone");
        audit.Property(x => x.ActorGitHubId).HasColumnName("actor_github_id");
        audit.Property(x => x.Operation).HasColumnName("operation").HasMaxLength(120).IsRequired();
        audit.Property(x => x.Outcome).HasColumnName("outcome").HasMaxLength(80).IsRequired();
        audit.Property(x => x.RequestId).HasColumnName("request_id");
        audit.Property(x => x.DocumentId).HasColumnName("document_id");
        audit.Property(x => x.RevisionId).HasColumnName("revision_id");
        audit.HasIndex(x => x.OccurredAt).HasDatabaseName("audit_events_occurred_at_idx");
        audit.HasIndex(x => new { x.DocumentId, x.OccurredAt })
            .HasDatabaseName("audit_events_document_id_occurred_at_idx");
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
    public string? ActiveProjectId { get; set; }
    public bool HasEverBeenPublished { get; set; }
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
    public string? ProjectMetadata { get; set; }
    public int ContentStartOffset { get; set; }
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
