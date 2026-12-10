# Verification and operational quickstart (proposed)

- Use locked Node/.NET versions and disposable PostgreSQL via `scripts/verify_knowledge_database.sh`. Development test fixtures use synthetic TOTP secret, owner and injected clock only. No live OAuth or hosted connection in CI.
- Run locked frontend formatting, lint, typecheck, coverage, build and E2E; backend restore/build/test with isolated PostgreSQL and coverage; Spec Kit verification, security scans, MCP reference host and Docker smoke checks in CI.
- Verify no session after GitHub alone; wrong/expired/reused codes and parallel submissions; successful two-step path in both locales; existing document workflows and public regression.
- Seed historical and recent audit records, verify migration/reapplication, cleanup batch/age boundary and grants, durable withdrawn status after cleanup.
- Separate hosted activation checklist: owner accepts MFA risk, provisions unique per-environment authenticator seed and credential version out-of-band directly to secret storage, configure trusted same-origin HTTPS proxy/callback and durable protection keys, validate operator grants, migrations and backup/recovery. Test with actual owner and device before enabling public reachability. If recovery is needed: disable admin, rotate seed/version via trusted secret management, revoke prior sessions and validate re-enrollment; no fallback endpoint. Never send seed through chat, logs, PRs or Git.

This feature does not authorize applying hosted migrations, configuring real credentials or deploying/activating the panel.
