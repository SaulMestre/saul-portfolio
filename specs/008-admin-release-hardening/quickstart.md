# Verification and operational quickstart

- Use locked Node/.NET versions and disposable PostgreSQL via `scripts/verify_knowledge_database.sh`. Development test fixtures use synthetic TOTP secret, owner and injected clock only. No live OAuth or hosted connection in CI.
- Run locked frontend formatting, lint, typecheck, coverage, build and E2E; backend restore/build/test with isolated PostgreSQL and coverage; Spec Kit verification, security scans, MCP reference host and Docker smoke checks in CI.
- Verify no session after GitHub alone; wrong/expired/reused codes and parallel submissions; successful two-step path in both locales; existing document workflows and public regression.
- Seed historical and recent audit records, verify migration/reapplication, cleanup batch/age boundary and grants, durable withdrawn status after cleanup.
- Separate hosted activation checklist: owner accepts MFA risk, provisions unique per-environment authenticator seed and credential version out-of-band directly to secret storage, configure trusted same-origin HTTPS proxy/callback and durable protection keys, validate operator grants, migrations and backup/recovery. Test with actual owner and device before enabling public reachability. If recovery is needed: disable admin, rotate seed/version via trusted secret management, revoke prior sessions and validate re-enrollment; no fallback endpoint. Never send seed through chat, logs, PRs or Git.

## Separate hosted activation (owner approval required)

1. Confirm the target database, role separation, backup/recovery, and successful
   checks on the exact current `main` commit. Keep administration disabled.
2. Use the existing manual `Migrate and deploy portfolio preview` workflow
   with deployment unchecked; verify migration history and reviewed grants.
   Do not apply a migration from application startup or use a shared database owner.
3. Prepare the real Next.js HTTPS origin and fixed backend origin. Review the
   server-only settings in [development.md](../../docs/development.md), the
   GitHub OAuth callback, durable Data Protection key storage and the
   [database runbook](../../backend/database/knowledge/README.md).
4. Provision the per-environment seed, proxy secret and OAuth credentials
   directly in trusted secret storage; never transmit them through Git or chat.
   Keep the admin disabled until transport and persistence are verified.
5. After separate approval, deploy the exact checked commit and verify public
   health, portfolio routes and MCP. Enable administration only for the owner
   smoke test: GitHub plus fresh TOTP, no access before MFA, document import,
   review, publication/retraction and logout. Verify direct API denial and
   cookie/security behavior on the actual HTTPS origin.
6. If a hosted check fails, disable administration and retain public operation.
   Do not downgrade a committed MFA version or restore stale credential state;
   follow the documented recovery procedure and confirm durable revocation.

This feature does not by itself authorize hosted migrations, real credentials,
deployment or administration activation. The public frontend redesign can be
implemented independently while admin stays disabled.
