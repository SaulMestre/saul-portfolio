using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Portfolio.Infrastructure.Knowledge.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261207164747_Administration : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "administration");

        migrationBuilder.CreateTable(
            name: "admin_sessions",
            schema: "administration",
            columns: table => new
            {
                session_key_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                protected_ticket = table.Column<byte[]>(type: "bytea", nullable: false),
                issued_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                last_activity_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                idle_expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                absolute_expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("admin_sessions_pkey", x => x.session_key_hash);
                table.CheckConstraint("admin_sessions_absolute_expiry_check", "absolute_expires_at > issued_at AND absolute_expires_at <= issued_at + interval '8 hours'");
                table.CheckConstraint("admin_sessions_activity_check", "last_activity_at >= issued_at");
                table.CheckConstraint("admin_sessions_expiry_order_check", "idle_expires_at <= absolute_expires_at");
                table.CheckConstraint("admin_sessions_idle_expiry_check", "idle_expires_at > last_activity_at AND idle_expires_at <= last_activity_at + interval '30 minutes'");
                table.CheckConstraint("admin_sessions_key_hash_check", "session_key_hash ~ '^[0-9a-f]{64}$'");
                table.CheckConstraint("admin_sessions_ticket_check", "octet_length(protected_ticket) > 0");
            });

        migrationBuilder.CreateTable(
            name: "audit_events",
            schema: "administration",
            columns: table => new
            {
                event_id = table.Column<Guid>(type: "uuid", nullable: false),
                occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                actor_github_id = table.Column<long>(type: "bigint", nullable: true),
                operation = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                outcome = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                request_id = table.Column<Guid>(type: "uuid", nullable: true),
                document_id = table.Column<Guid>(type: "uuid", nullable: true),
                revision_id = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("audit_events_pkey", x => x.event_id);
                table.CheckConstraint("audit_events_actor_check", "actor_github_id IS NULL OR actor_github_id > 0");
                table.CheckConstraint("audit_events_operation_check", "operation ~ '^[a-z][a-z0-9._-]{0,119}$'");
                table.CheckConstraint("audit_events_outcome_check", "outcome ~ '^[a-z][a-z0-9._-]{0,79}$'");
            });

        migrationBuilder.CreateTable(
            name: "idempotency_records",
            schema: "administration",
            columns: table => new
            {
                record_id = table.Column<Guid>(type: "uuid", nullable: false),
                owner_github_id = table.Column<long>(type: "bigint", nullable: false),
                request_key = table.Column<Guid>(type: "uuid", nullable: false),
                operation = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                target_document_id = table.Column<Guid>(type: "uuid", nullable: true),
                target_revision_id = table.Column<Guid>(type: "uuid", nullable: true),
                request_fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                state = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                result_code = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                result_document_id = table.Column<Guid>(type: "uuid", nullable: true),
                result_revision_id = table.Column<Guid>(type: "uuid", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("idempotency_records_pkey", x => x.record_id);
                table.CheckConstraint("idempotency_fingerprint_check", "request_fingerprint ~ '^[0-9a-f]{64}$'");
                table.CheckConstraint("idempotency_operation_check", "operation ~ '^[a-z][a-z0-9._-]{0,119}$'");
                table.CheckConstraint("idempotency_owner_check", "owner_github_id > 0");
                table.CheckConstraint("idempotency_request_key_check", "request_key <> '00000000-0000-0000-0000-000000000000'");
                table.CheckConstraint("idempotency_result_check", "(state = 'in_progress' AND result_code IS NULL AND result_document_id IS NULL AND result_revision_id IS NULL) OR (state IN ('completed', 'failed') AND result_code IS NOT NULL AND result_code ~ '^[a-z][a-z0-9._-]{0,79}$')");
                table.CheckConstraint("idempotency_state_check", "state IN ('in_progress', 'completed', 'failed')");
                table.CheckConstraint("idempotency_time_order_check", "created_at < expires_at AND created_at <= updated_at AND expires_at <= created_at + interval '24 hours'");
            });

        migrationBuilder.CreateIndex(
            name: "admin_sessions_absolute_expires_at_idx",
            schema: "administration",
            table: "admin_sessions",
            column: "absolute_expires_at");

        migrationBuilder.CreateIndex(
            name: "admin_sessions_idle_expires_at_idx",
            schema: "administration",
            table: "admin_sessions",
            column: "idle_expires_at");

        migrationBuilder.CreateIndex(
            name: "audit_events_document_id_occurred_at_idx",
            schema: "administration",
            table: "audit_events",
            columns: new[] { "document_id", "occurred_at" });

        migrationBuilder.CreateIndex(
            name: "audit_events_occurred_at_idx",
            schema: "administration",
            table: "audit_events",
            column: "occurred_at");

        migrationBuilder.CreateIndex(
            name: "idempotency_records_expires_at_idx",
            schema: "administration",
            table: "idempotency_records",
            column: "expires_at");

        migrationBuilder.CreateIndex(
            name: "idempotency_records_owner_github_id_request_key_key",
            schema: "administration",
            table: "idempotency_records",
            columns: new[] { "owner_github_id", "request_key" },
            unique: true);

        migrationBuilder.Sql("""
            REVOKE ALL ON SCHEMA administration FROM PUBLIC;
            REVOKE ALL ON ALL TABLES IN SCHEMA administration FROM PUBLIC;
            CREATE FUNCTION administration.reject_audit_event_mutation()
            RETURNS trigger
            LANGUAGE plpgsql
            AS $function$
            BEGIN
                RAISE EXCEPTION 'Audit events are append-only' USING ERRCODE = '55000';
            END;
            $function$;
            CREATE TRIGGER audit_events_append_only
            BEFORE UPDATE OR DELETE ON administration.audit_events
            FOR EACH ROW EXECUTE FUNCTION administration.reject_audit_event_mutation();
            REVOKE ALL ON ALL FUNCTIONS IN SCHEMA administration FROM PUBLIC;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "admin_sessions",
            schema: "administration");

        migrationBuilder.DropTable(
            name: "audit_events",
            schema: "administration");

        migrationBuilder.DropTable(
            name: "idempotency_records",
            schema: "administration");

        migrationBuilder.Sql("""
            DROP FUNCTION administration.reject_audit_event_mutation();
            DROP SCHEMA administration;
            """);
    }
}
