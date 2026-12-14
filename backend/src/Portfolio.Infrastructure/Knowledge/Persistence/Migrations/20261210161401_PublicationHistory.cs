using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Portfolio.Infrastructure.Knowledge.Persistence.Migrations;

public partial class _20261210161401_PublicationHistory : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "has_ever_been_published",
            schema: "knowledge",
            table: "documents",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.Sql("""
            UPDATE knowledge.documents AS document
            SET has_ever_been_published = true
            WHERE document.published_revision_id IS NOT NULL
               OR EXISTS (
                   SELECT 1 FROM administration.audit_events AS event
                   WHERE event.document_id = document.id
                     AND ((event.operation = 'knowledge.publish' AND event.outcome = 'published')
                       OR (event.operation = 'knowledge.retract' AND event.outcome = 'retracted')));
            """);

        migrationBuilder.AddCheckConstraint(
            name: "documents_publication_history_check",
            schema: "knowledge",
            table: "documents",
            sql: "published_revision_id IS NULL OR has_ever_been_published");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "documents_publication_history_check",
            schema: "knowledge",
            table: "documents");
        migrationBuilder.DropColumn(
            name: "has_ever_been_published",
            schema: "knowledge",
            table: "documents");
    }
}
