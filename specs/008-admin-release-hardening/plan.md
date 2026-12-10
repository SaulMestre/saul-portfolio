# Implementation Plan: Administrator Release Hardening

**Branch**: `008-admin-release-hardening` | **Date**: 2026-12-10 | **Spec**: [spec.md](spec.md)

**Status**: Proposed; approval of requirements, plan and tasks is required before coding.

## Summary and technical context

Extend feature 007's single-owner OAuth flow with an independent portfolio TOTP challenge and separate long-lived document publication state from short-lived audit history. Preserve the .NET 11, EF Core/Npgsql, PostgreSQL 18 and Next.js 16 architecture and existing migration/CI harness. No new hosting service or subscription is proposed. Review a narrowly scoped, maintained RFC 6238 library, exact version, license and vulnerability status before locking it; no custom crypto. Use existing data protection, time provider, cookie and antiforgery infrastructure. No hosted operations or live credentials in CI.

## Constitution check

- Security: fresh factor, explicit trusted configuration, fail closed, CSRF, rate limits and no auth bypass; security review required before hosted activation.
- Architecture: Application owns challenge orchestration and lifecycle invariants; API owns transport/auth/safe DTOs; Infrastructure implements atomic persistence. No frontend trust; no direct persistence access by frontend.
- Privacy: minimize audit, avoid content/secret logging, no public exposure; 90-day cleanup never changes document history.
- Quality: tests first, same locked CI and coverage floors, resource limits, ES/EN, accessibility, public MCP/API regression. No speculative multi-user layers.
- Governance: owner approval for this proposal first, then implementation PR(s); no automatic merge, hosted migrations or deployment.

## Phase 1 — Durable document publication history

Add `has_ever_been_published` to the existing document entity with false default, check constraint requiring true when an active revision exists, and additive EF migration. Backfill true only from active pointers or confirmed historical successful publication/retraction audit events. Existing unrecorded prior withdrawals are unknowable; do not infer them from indexed revisions. Update `PublishAsync` and `RetractAsync` atomically; ensure writes from all workflows maintain the invariant. Remove summary dependency on audit joins; maintain existing keyset ordering and projection. Test fresh/reapply/upgrade and failure/concurrency with real PostgreSQL, including prior-success/failed-publish/cleanup cases. No public visibility change.

## Phase 2 — Bounded audit retention

After durable history is verified, change deletion guard narrowly for a reviewed fixed `SECURITY DEFINER` routine owned by the migration role, with fully qualified names, locked search path, no dynamic SQL and no caller-provided cutoff. It may delete strictly older than database time minus 90 days, at most 500 ordered rows with `FOR UPDATE SKIP LOCKED` per call. Revoke PUBLIC execution; grant execute only to the operator/maintenance role through explicit deployment grants. Normal operator keeps SELECT/INSERT and cannot directly UPDATE/DELETE; public reader has no access to administration. The migration's existing audit trigger must still reject all updates and direct runtime deletes; allow the trusted routine's narrowly eligible deletes only. Verify this with real roles and concurrent cleanup tests; keep owner-level privileges out of runtime config.

Run a cancellation-aware bounded hosted background worker hourly (no additional Render service), with at most ten batches per tick, first run after startup readiness, and sanitized count/error logs. It operates only after migration and explicit configuration, never auto-applies schema. A scheduler failure cannot affect public traffic. Document alert/retry/backlog and retention limits (eligible events are cleaned on scheduled runs; outages may delay removal). Recovery requires a backup and explicit migration-owner review; rollback cannot restore removed audit events.

## Phase 3 — Independent TOTP challenge

Keep `AdminAuthentication` GitHub OAuth checks and token revocation. Route successful identity to a separate short-lived pending scheme instead of `PortfolioAdminCookie`; server stores only hashed random challenge key, owner ID, issue/expiry, credential version and consumed state. MFA route issues antiforgery token, checks exact origin and challenge. Route verification through application service with atomic DB transaction for per-owner attempt window, replay watermark and challenge consumption; use injected `TimeProvider` and library's matched-step result. Use only a bounded previous/current/next step; monotonically consume strictly newer accepted steps. Keep persisted lockout effective across challenges and restarts. Session issuance uses existing ticket adapter with verified MFA/credential-version claims; authorization requires those claims and current version. Never echo secrets or OTP. Rotate a high-entropy secret and explicitly increment credential version via secret-manager configuration; reject old challenges and sessions regardless of restart/rollback, document revocation and offline enrollment/recovery. Fail closed if rotation version is stale relative to DB. No public factor enrollment.

## Phase 4 — Hosted transport readiness (no deployment)

Browser must use a single HTTPS origin. Current frontend SSR forwards host-only cookies, so separate public API origins are not sufficient. Introduce a narrowly scoped same-origin Next.js server proxy for admin endpoints and `/signin-github`, not a generic URL proxy. Backend validates server-to-server proxy authentication and exact configured external origin; fixed destination, strict path/method allowlist, bounded request/body and timeout, strip spoofable forwarded headers and never trust user-supplied proxy credentials. Generate callback URL from configured trusted external origin. Keep secure host-only HttpOnly cookies, preserve Set-Cookie safely, no-store/noindex, antiforgery and public MCP isolation. Local mode can use loopback with existing safe restrictions; no hosted-mode auth bypass. Verify application-level direct backend denial and representative HTTPS proxy integration; deployment DNS/TLS/real provider callback, durable data protection keys and database grants need separate approval.

## Phase 5 — Verification and release gate

Run locked formatter, lint, typecheck, frontend coverage/build/E2E, backend restore/build/coverage and `scripts/verify_knowledge_database.sh`, official MCP reference host, Docker and secret scanning. Record exact head and evidence. Review threats, deployment/recovery/runbook with the owner, including residual TOTP phishing risk. Keep admin disabled by default after merge. Hosted activation requires separate approval and real production-like smoke checks; do not store secrets in Git or chat.

## Design references

[Research](research.md) · [Data model](data-model.md) · [Contracts](contracts/admin-hardening.md) · [Quickstart](quickstart.md) · [Tasks](tasks.md)
