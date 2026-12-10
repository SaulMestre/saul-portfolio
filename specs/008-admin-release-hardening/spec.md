# Feature Specification: Administrator Release Hardening

**Feature Branch**: `008-admin-release-hardening`  
**Created**: 2026-12-10  
**Status**: Proposed; owner approval required before implementation.  
**Input**: Close the authentication-assurance and audit-retention gaps of feature 007 without adding user management or changing public portfolio capabilities.

## User Scenarios & Testing

### User Story 1 — Prove a fresh second factor (Priority: P1)

As the sole owner, I sign in through GitHub and enter a time-based authenticator code for this portfolio before any protected document operation becomes available.

**Independent test**: A deterministic GitHub identity and synthetic authenticator secret complete a two-step login; GitHub-only, incorrect, expired, reused and concurrent duplicate codes never grant a full session.

1. Given the configured GitHub numeric identity and successful OAuth verification, when GitHub redirects back, then only a short-lived pending challenge is issued, never an owner session.
2. Given a valid unused authenticator code and an unexpired pending challenge, when the owner submits it, then exactly one full owner session is issued and the challenge is consumed.
3. Given an invalid, stale or already consumed code, an expired challenge or an exceeded attempt limit, when verification is requested, then no session is issued and the owner receives safe localized guidance.
4. Given a pending challenge or a legacy GitHub-only session, when any existing protected API or page is accessed, then access is denied.
5. Given a lost device, when the owner uses the documented offline recovery procedure, then the old secret and sessions are invalidated without a public reset or enrollment endpoint.

### User Story 2 — Preserve document state independently of audit retention (Priority: P1)

As the owner, I expect a document to remain marked withdrawn even after historical audit events expire, while approved/published behavior and public retrieval remain unchanged.

**Independent test**: Seed documents with no publication, active publication and confirmed withdrawal; migrate, publish, withdraw, retry and remove old audit events. The document summaries and public-reader visibility remain truthful.

1. Given an active pointer, when publication succeeds, then the document records durable publication history atomically with the pointer.
2. Given an active document, when it is withdrawn successfully, then its pointer is cleared but publication history persists in the same transaction.
3. Given a draft or an unsuccessful publish, when a summary is displayed, then the document is not falsely marked published or withdrawn.
4. Given pre-migration records, when the additive migration runs, then active pointers and confirmed historic publish/withdraw events are used for backfill; a prior unrecorded withdrawal is not guessed from indexing alone.

### User Story 3 — Retain minimized audit data for 90 days (Priority: P1)

As the owner, I want old redacted audit events removed automatically in bounded batches without giving the application arbitrary mutation permissions over audit records.

**Independent test**: Seed events around the 90-day boundary and verify scheduled cleanup, limits, retries, concurrent invocations, permissions and document-state independence in disposable PostgreSQL.

1. Given old and recent audit records, when cleanup runs, then only events older than 90 days are removed in bounded batches.
2. Given the normal operator or public reader role, when arbitrary update/delete or access to private audit data is attempted, then permissions deny it (operator may read/append only; public reader cannot read).
3. Given a failed or unavailable cleanup, when the next run occurs, then it safely resumes; maintenance is observable without logging record details.

### User Story 4 — Prepare a secure hosted configuration (Priority: P1)

As the owner, I can enable the administration in a separately approved deployment once the controls pass, while the public portfolio and MCP remain available even if the private configuration is missing.

**Independent test**: Exercise a representative HTTPS same-origin proxy setup, disabled/misconfigured states, hostile forwarded headers, direct backend requests, CSRF, size limits and public regression tests. No hosted resources are changed by this feature.

## Functional Requirements

- **FR-001** Preserve GitHub numeric owner ID, minimal scope, state/PKCE, explicit account 2FA and token revocation checks. Require fresh portfolio-specific second factor before issuing owner session.
- **FR-002** Pending challenge MUST be random, server-side, bounded to five minutes, single-use, HttpOnly and scoped to MFA routes; it grants no owner authorization. Full session remains server-side with existing idle/absolute expiry and a verified MFA marker. Legacy sessions fail closed.
- **FR-003** TOTP verification MUST use a reviewed library, a unique secret provisioned out-of-band, six-digit codes, 30-second steps and bounded clock skew. Accept each matched time-step at most once per credential version across concurrent requests and restarts; use durable per-owner attempt limits (five failures in a rolling 15-minute window). Never store/log codes or expose the secret to the browser or Git. Invalid config disables administration.
- **FR-004** Require CSRF, exact trusted origin, strict body bounds and safe localized messages for pending/failed/locked/expired/retry states. Audit redacted outcomes. Offline rotation MUST invalidate old challenges and full sessions; no recovery bypass or public enrollment.
- **FR-005** Maintain durable publication history independently of audit, atomically with existing publish/retract operations; keep summaries bounded/content-free and public retrieval based exclusively on active approved revisions.
- **FR-006** Additive idempotent migration must preserve evidence, never rewrite document content or guess unrecorded history. Document limitations in historical backfill and rollback.
- **FR-007** Keep audit immutable for the runtime operator. Dedicated narrowly granted maintenance routine MUST delete only older-than-90-day events, bounded to 500 per call, with an hourly bounded runner and sanitized aggregate result; fail/retry safely, do not delete newer events or document state.
- **FR-008** Hosted mode MUST require explicit opt-in, HTTPS and one browser origin for private frontend/API/callback. No broad CORS, arbitrary proxy/forwarded-header trust, direct external admin bypass or public MCP changes. Keep local/CI and hosted fail-closed configuration. No hosted release or secrets in this feature.
- **FR-009** Preserve accessibility, ES/EN, existing public routes, no-store/noindex and quality floors. Add tests for security boundaries, migrations, role grants, concurrency, lifecycle and browser journeys.

## Success Criteria

- **SC-001** All existing protected operations deny unauthenticated, GitHub-only, expired, revoked and replayed credentials; deterministic integration tests prove only one session can be issued for the same valid code.
- **SC-002** Every seeded published/draft/withdrawn summary and public retrieval state survives cleanup unchanged; concurrent and failed transitions preserve invariants.
- **SC-003** PostgreSQL tests prove the age/batch limits, operator/public-role isolation and reapplication of migrations; no secrets or document text in audit/maintenance telemetry.
- **SC-004** Locked frontend/backend, 85% coverage floors, browser, security, MCP reference host and Docker CI remain green. Hosted readiness is a separate explicit owner sign-off with real end-to-end authentication and operational checks.

## Non-goals

No multi-user accounts, passwords, public registration, email/SMS recovery, provider replacement, public knowledge retrieval, conversational engine, production activation, deployment or hosted migrations. TOTP is not phishing-resistant; this residual risk must be accepted by the owner before hosted use. Passkeys remain a stronger alternative for future review.
