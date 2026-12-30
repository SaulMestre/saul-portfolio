using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Portfolio.Infrastructure.Knowledge.Persistence.Migrations;

public partial class _20261230090000_ProjectDocumentMetadata : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "active_project_id",
            schema: "knowledge",
            table: "documents",
            type: "text",
            nullable: true);
        migrationBuilder.AddColumn<int>(
            name: "content_start_offset",
            schema: "knowledge",
            table: "revisions",
            type: "integer",
            nullable: false,
            defaultValue: 0);
        migrationBuilder.AddColumn<string>(
            name: "project_metadata",
            schema: "knowledge",
            table: "revisions",
            type: "jsonb",
            nullable: true);
        migrationBuilder.AddCheckConstraint(
            name: "revisions_project_metadata_offset_check",
            schema: "knowledge",
            table: "revisions",
            sql: "((project_metadata IS NULL AND content_start_offset = 0) OR " +
                "(project_metadata IS NOT NULL AND content_start_offset > 0 AND " +
            "content_start_offset <= octet_length(content)))");
        migrationBuilder.CreateIndex(
            name: "documents_active_project_id_key",
            schema: "knowledge",
            table: "documents",
            column: "active_project_id",
            unique: true,
            filter: "active_project_id IS NOT NULL");
        migrationBuilder.Sql("""
            CREATE VIEW knowledge.published_projects
            WITH (security_barrier = true) AS
            SELECT document.id AS source_document_id,
                   document.active_project_id AS project_id,
                   revision.project_metadata AS metadata
            FROM knowledge.documents AS document
            JOIN knowledge.revisions AS revision
              ON revision.id = document.published_revision_id
             AND revision.document_id = document.id
            WHERE document.active_project_id IS NOT NULL
              AND revision.project_metadata IS NOT NULL;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP VIEW IF EXISTS knowledge.published_projects");
        migrationBuilder.DropIndex(
            name: "documents_active_project_id_key",
            schema: "knowledge",
            table: "documents");
        migrationBuilder.DropCheckConstraint(
            name: "revisions_project_metadata_offset_check",
            schema: "knowledge",
            table: "revisions");
        migrationBuilder.DropColumn(
            name: "project_metadata",
            schema: "knowledge",
            table: "revisions");
        migrationBuilder.DropColumn(
            name: "content_start_offset",
            schema: "knowledge",
            table: "revisions");
        migrationBuilder.DropColumn(
            name: "active_project_id",
            schema: "knowledge",
            table: "documents");
    }
}
