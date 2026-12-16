using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Portfolio.Infrastructure.Knowledge.Persistence.Migrations;

[DbContext(typeof(PortfolioDbContext))]
[Migration("20261210183000_AdminMfa")]
public partial class AdminMfa : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "mfa_owner_state",
            schema: "administration",
            columns: table => new
            {
                owner_github_id = table.Column<long>(type: "bigint", nullable: false),
                credential_version = table.Column<int>(type: "integer", nullable: false),
                last_accepted_time_step = table.Column<long>(type: "bigint", nullable: true),
                failed_attempts = table.Column<int>(type: "integer", nullable: false),
                failure_window_started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                locked_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("mfa_owner_state_pkey", x => x.owner_github_id);
                table.CheckConstraint("mfa_owner_state_attempts_check", "failed_attempts BETWEEN 0 AND 5");
                table.CheckConstraint("mfa_owner_state_owner_check", "owner_github_id > 0");
                table.CheckConstraint("mfa_owner_state_version_check", "credential_version > 0");
                table.CheckConstraint(
                    "mfa_owner_state_window_check",
                    "(failed_attempts = 0 AND failure_window_started_at IS NULL AND locked_until IS NULL) OR (failed_attempts > 0 AND failure_window_started_at IS NOT NULL AND (locked_until IS NULL OR locked_until = failure_window_started_at + interval '15 minutes'))");
            });

        migrationBuilder.CreateTable(
            name: "mfa_challenges",
            schema: "administration",
            columns: table => new
            {
                challenge_key_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                owner_github_id = table.Column<long>(type: "bigint", nullable: false),
                credential_version = table.Column<int>(type: "integer", nullable: false),
                issued_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                consumed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("mfa_challenges_pkey", x => x.challenge_key_hash);
                table.CheckConstraint("mfa_challenges_consumed_check", "consumed_at IS NULL OR consumed_at >= issued_at");
                table.CheckConstraint("mfa_challenges_key_hash_check", "challenge_key_hash ~ '^[0-9a-f]{64}$'");
                table.CheckConstraint("mfa_challenges_lifetime_check", "expires_at > issued_at AND expires_at <= issued_at + interval '5 minutes'");
                table.CheckConstraint("mfa_challenges_owner_check", "owner_github_id > 0");
                table.CheckConstraint("mfa_challenges_version_check", "credential_version > 0");
                table.ForeignKey(
                    name: "mfa_challenges_owner_github_id_fkey",
                    column: x => x.owner_github_id,
                    principalSchema: "administration",
                    principalTable: "mfa_owner_state",
                    principalColumn: "owner_github_id",
                    onDelete: ReferentialAction.NoAction);
            });

        migrationBuilder.CreateIndex(
            name: "mfa_challenges_expires_at_idx",
            schema: "administration",
            table: "mfa_challenges",
            column: "expires_at");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "mfa_challenges", schema: "administration");
        migrationBuilder.DropTable(name: "mfa_owner_state", schema: "administration");
    }
}
