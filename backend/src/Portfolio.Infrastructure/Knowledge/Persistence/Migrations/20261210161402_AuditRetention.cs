using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Portfolio.Infrastructure.Knowledge.Persistence.Migrations;

public partial class _20261210161402_AuditRetention : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE OR REPLACE FUNCTION administration.reject_audit_event_mutation()
            RETURNS trigger
            LANGUAGE plpgsql
            SET search_path = pg_catalog
            AS $function$
            BEGIN
                -- The runtime role never owns this table; only the fixed definer routine elevates it.
                IF TG_OP = 'DELETE'
                    AND current_user = pg_get_userbyid(
                        (SELECT relowner FROM pg_class WHERE oid = TG_RELID))
                    AND OLD.occurred_at < transaction_timestamp() - interval '2160 hours'
                THEN
                    RETURN OLD;
                END IF;
                RAISE EXCEPTION 'Audit events are append-only' USING ERRCODE = '55000';
            END;
            $function$;

            CREATE FUNCTION administration.prune_audit_events()
            RETURNS integer
            LANGUAGE plpgsql
            SECURITY DEFINER
            SET search_path = pg_catalog
            AS $function$
            DECLARE
                removed integer;
            BEGIN
                WITH eligible AS (
                    SELECT event_id
                    FROM administration.audit_events
                    WHERE occurred_at < transaction_timestamp() - interval '2160 hours'
                    ORDER BY occurred_at, event_id
                    LIMIT 500
                    FOR UPDATE SKIP LOCKED
                )
                DELETE FROM administration.audit_events AS event
                USING eligible
                WHERE event.event_id = eligible.event_id;
                GET DIAGNOSTICS removed = ROW_COUNT;
                RETURN removed;
            END;
            $function$;
            REVOKE ALL ON FUNCTION administration.prune_audit_events() FROM PUBLIC;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP FUNCTION administration.prune_audit_events();
            CREATE OR REPLACE FUNCTION administration.reject_audit_event_mutation()
            RETURNS trigger
            LANGUAGE plpgsql
            SET search_path = pg_catalog
            AS $function$
            BEGIN
                RAISE EXCEPTION 'Audit events are append-only' USING ERRCODE = '55000';
            END;
            $function$;
            """);
    }
}
