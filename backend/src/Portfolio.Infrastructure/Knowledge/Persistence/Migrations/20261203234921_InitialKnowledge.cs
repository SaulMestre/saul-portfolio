using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NpgsqlTypes;
using Pgvector;

#nullable disable

namespace Portfolio.Infrastructure.Knowledge.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialKnowledge : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "knowledge");

            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:public.vector", ",,");

            migrationBuilder.CreateTable(
                name: "documents",
                schema: "knowledge",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    published_revision_id = table.Column<Guid>(type: "uuid", nullable: true),
                    publication_ready = table.Column<bool>(type: "boolean", nullable: true, computedColumnSql: "CASE WHEN published_revision_id IS NOT NULL THEN true ELSE NULL END", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("documents_pkey", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "embedding_generations",
                schema: "knowledge",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider = table.Column<string>(type: "text", nullable: false),
                    model = table.Column<string>(type: "text", nullable: false),
                    model_version = table.Column<string>(type: "text", nullable: false),
                    dimensions = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("embedding_generations_pkey", x => x.id);
                    table.UniqueConstraint("embedding_generations_id_dimensions_key", x => new { x.id, x.dimensions });
                    table.CheckConstraint("embedding_generations_dimensions_check", "dimensions BETWEEN 1 AND 16000");
                    table.CheckConstraint("embedding_generations_model_check", "char_length(btrim(model)) BETWEEN 1 AND 200");
                    table.CheckConstraint("embedding_generations_model_version_check", "char_length(btrim(model_version)) BETWEEN 1 AND 120");
                    table.CheckConstraint("embedding_generations_provider_check", "char_length(btrim(provider)) BETWEEN 1 AND 120");
                });

            migrationBuilder.CreateTable(
                name: "revisions",
                schema: "knowledge",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    document_id = table.Column<Guid>(type: "uuid", nullable: false),
                    revision_number = table.Column<int>(type: "integer", nullable: false),
                    title = table.Column<string>(type: "text", nullable: false),
                    locale = table.Column<string>(type: "text", nullable: false),
                    source_reference = table.Column<string>(type: "text", nullable: false),
                    content = table.Column<string>(type: "text", nullable: false),
                    content_hash = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    approved_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    indexed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    publication_ready = table.Column<bool>(type: "boolean", nullable: true, computedColumnSql: "approved_at IS NOT NULL AND indexed_at IS NOT NULL", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("revisions_pkey", x => x.id);
                    table.CheckConstraint("revisions_approved_at_check", "approved_at >= created_at");
                    table.CheckConstraint("revisions_content_check", "octet_length(content) BETWEEN 1 AND 262144 AND btrim(content) <> ''");
                    table.CheckConstraint("revisions_content_hash_check", "content_hash ~ '^[0-9a-f]{64}$'");
                    table.CheckConstraint("revisions_indexed_at_check", "indexed_at IS NULL OR (approved_at IS NOT NULL AND indexed_at >= approved_at)");
                    table.CheckConstraint("revisions_locale_check", "locale IN ('es', 'en')");
                    table.CheckConstraint("revisions_revision_number_check", "revision_number > 0");
                    table.CheckConstraint("revisions_source_reference_check", "char_length(btrim(source_reference)) BETWEEN 1 AND 2000");
                    table.CheckConstraint("revisions_title_check", "char_length(btrim(title)) BETWEEN 1 AND 200");
                    table.ForeignKey(
                        name: "revisions_document_id_fkey",
                        column: x => x.document_id,
                        principalSchema: "knowledge",
                        principalTable: "documents",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "chunks",
                schema: "knowledge",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    revision_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ordinal = table.Column<int>(type: "integer", nullable: false),
                    start_offset = table.Column<int>(type: "integer", nullable: false),
                    end_offset = table.Column<int>(type: "integer", nullable: false),
                    passage = table.Column<string>(type: "text", nullable: false),
                    lexical_document = table.Column<NpgsqlTsVector>(type: "tsvector", nullable: true, computedColumnSql: "to_tsvector('pg_catalog.simple'::regconfig, passage)", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("chunks_pkey", x => x.id);
                    table.CheckConstraint("chunks_end_offset_check", "end_offset > start_offset");
                    table.CheckConstraint("chunks_ordinal_check", "ordinal >= 0");
                    table.CheckConstraint("chunks_passage_check", "char_length(btrim(passage)) BETWEEN 1 AND 8000");
                    table.CheckConstraint("chunks_start_offset_check", "start_offset >= 0");
                    table.ForeignKey(
                        name: "chunks_revision_id_fkey",
                        column: x => x.revision_id,
                        principalSchema: "knowledge",
                        principalTable: "revisions",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "embeddings",
                schema: "knowledge",
                columns: table => new
                {
                    chunk_id = table.Column<Guid>(type: "uuid", nullable: false),
                    generation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    dimensions = table.Column<int>(type: "integer", nullable: false),
                    embedding = table.Column<Vector>(type: "vector", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("embeddings_pkey", x => new { x.chunk_id, x.generation_id });
                    table.CheckConstraint("embeddings_check", "public.vector_dims(embedding) = dimensions");
                    table.ForeignKey(
                        name: "embeddings_chunk_id_fkey",
                        column: x => x.chunk_id,
                        principalSchema: "knowledge",
                        principalTable: "chunks",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "embeddings_generation_id_dimensions_fkey",
                        columns: x => new { x.generation_id, x.dimensions },
                        principalSchema: "knowledge",
                        principalTable: "embedding_generations",
                        principalColumns: new[] { "id", "dimensions" });
                });

            migrationBuilder.CreateIndex(
                name: "chunks_lexical_document_idx",
                schema: "knowledge",
                table: "chunks",
                column: "lexical_document")
                .Annotation("Npgsql:IndexMethod", "gin");

            migrationBuilder.CreateIndex(
                name: "chunks_revision_id_ordinal_key",
                schema: "knowledge",
                table: "chunks",
                columns: new[] { "revision_id", "ordinal" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_embeddings_generation_id_dimensions",
                schema: "knowledge",
                table: "embeddings",
                columns: new[] { "generation_id", "dimensions" });

            migrationBuilder.CreateIndex(
                name: "revisions_document_id_id_publication_ready_key",
                schema: "knowledge",
                table: "revisions",
                columns: new[] { "document_id", "id", "publication_ready" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "revisions_document_id_revision_number_key",
                schema: "knowledge",
                table: "revisions",
                columns: new[] { "document_id", "revision_number" },
                unique: true);

            // Publication must reference an approved, indexed revision of the same document.
            // EF cannot track the mutable generated readiness value as an alternate key.
            migrationBuilder.AddForeignKey(
                name: "active_revision",
                schema: "knowledge",
                table: "documents",
                columns: new[] { "id", "published_revision_id", "publication_ready" },
                principalSchema: "knowledge",
                principalTable: "revisions",
                principalColumns: new[] { "document_id", "id", "publication_ready" });

            migrationBuilder.Sql("""
                REVOKE ALL ON SCHEMA knowledge FROM PUBLIC;
                CREATE VIEW knowledge.published_chunks WITH (security_barrier = true) AS
                SELECT c.id, r.document_id, r.id AS revision_id, r.title, r.locale,
                       c.ordinal, c.passage, r.approved_at, c.lexical_document
                FROM knowledge.documents d
                JOIN knowledge.revisions r ON r.document_id = d.id AND r.id = d.published_revision_id
                JOIN knowledge.chunks c ON c.revision_id = r.id
                WHERE r.publication_ready;
                CREATE VIEW knowledge.published_embeddings WITH (security_barrier = true) AS
                SELECT c.id AS chunk_id, e.generation_id, e.dimensions, e.embedding
                FROM knowledge.published_chunks c
                JOIN knowledge.embeddings e ON e.chunk_id = c.id;
                REVOKE ALL ON ALL TABLES IN SCHEMA knowledge FROM PUBLIC;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP VIEW knowledge.published_embeddings; DROP VIEW knowledge.published_chunks;");
            migrationBuilder.DropForeignKey(name: "active_revision", schema: "knowledge", table: "documents");

            migrationBuilder.DropTable(
                name: "embeddings",
                schema: "knowledge");

            migrationBuilder.DropTable(
                name: "chunks",
                schema: "knowledge");

            migrationBuilder.DropTable(
                name: "embedding_generations",
                schema: "knowledge");

            migrationBuilder.DropTable(
                name: "revisions",
                schema: "knowledge");

            migrationBuilder.DropTable(
                name: "documents",
                schema: "knowledge");
        }
    }
}
