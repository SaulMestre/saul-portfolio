# Tasks: Administrator Release Hardening

**Input**: [spec](spec.md), [plan](plan.md), [research](research.md), [data model](data-model.md), [contract](contracts/admin-hardening.md), [quickstart](quickstart.md).  
**Prerequisite**: Owner approves the proposed requirements, technical plan and task list before any implementation. Tests are mandatory; existing quality gates remain.

## US2 — Durable publication history (first, prerequisite to cleanup)

- [x] T001 [US2] Add real PostgreSQL migration/backfill, publish/retract, failed/replayed/concurrent transition and list-status regressions to `backend/tests/Portfolio.Tests/AdminKnowledgeListTests.cs`, `KnowledgePersistenceTests.cs` and `AdminKnowledgeLifecycleIntegrationTests.cs`.
- [x] T002 [US2] Add field/constraint and additive EF migration/snapshot in `backend/src/Portfolio.Infrastructure/Knowledge/Persistence/PortfolioDbContext.cs` and `Persistence/Migrations/`; update mapping and atomic publish/retract and list SQL in `backend/src/Portfolio.Infrastructure/Knowledge/PostgresKnowledgeDocumentStore.cs`. Verify existing public readers and update disposable migration harness `scripts/verify_knowledge_database.sh` for new migration count.

## US3 — Audit retention (depends on T002)

- [x] T003 [US3] Add integration tests for exact cutoff, 500-row cap, concurrent pruning, old/new events, direct mutation denial, public reader isolation and unchanged document status in `backend/tests/Portfolio.Tests/AdminPersistenceTests.cs` and `AdminKnowledgeListTests.cs`.
- [x] T004 [US3] Add migration for fixed privileged routine and reviewed trigger changes, grants and least-privilege role tests in `backend/src/Portfolio.Infrastructure/Knowledge/Persistence/Migrations/`, `backend/database/knowledge/tests/verify.sql` and `scripts/verify_knowledge_database.sh`. No cleanup before durable status migration.
- [x] T005 [US3] Add narrow audit-retention port/adapter in `backend/src/Portfolio.Application/Administration/` and `backend/src/Portfolio.Infrastructure/Administration/`, bounded cancellation-aware worker in `backend/src/Portfolio.Api/Administration/`; unit-test scheduling/limits/outage and sanitized metrics. Update DB operational guide.

## US1 — Fresh second factor

- [x] T006 [US1] Review/pin library and license, update lockfile and dependency checks; write deterministic RFC 6238, leading-zero, clock-boundary, wrong/reused/concurrent code, challenge expiry, attempt-window, credential rotation and legacy-session test cases under `backend/tests/Portfolio.Tests/`.
- [x] T007 [US1] Map challenge and owner-state rows/constraints/indices, EF migration and transactional store in `backend/src/Portfolio.Infrastructure/Administration/` and `Knowledge/Persistence/`; add application ports and challenge orchestration in `backend/src/Portfolio.Application/Administration/`. Enforce atomic consume/lockout under concurrency and time injection.
- [x] T008 [US1] Adapt `backend/src/Portfolio.Api/Administration/AdminAuthentication.cs`, `AdminOptions.cs`, `AdminEndpoints.cs`, `AdminRequestSecurity.cs` and `AdminTicketStoreAdapter.cs` for pending/full schemes, configuration/version, CSRF, exact origins, bounded requests and safe auth outcomes. Test that every admin endpoint rejects pending/legacy/rotated sessions; keep public API unaffected.
- [x] T009 [US1] Add localized MFA route and tests in `frontend/src/app/[locale]/admin/mfa/`, feature component in `frontend/src/features/admin/`, locale messages and `frontend/e2e/admin.spec.ts`; test retries, keyboard/mobile/accessibility and no document content before full auth.

## US4 — Hosted transport readiness

- [x] T010 [US4] Add proxy and option/security tests for same-origin HTTPS, fixed allowlisted paths, direct API access denial, spoofed headers, cookies, CSRF, body caps, unavailable config and public regression.
- [x] T011 [US4] Implement narrowly scoped Next.js admin/callback proxy under `frontend/src/app/`, backend trusted proxy validation in `backend/src/Portfolio.Api/Administration/`; configure frontend API base/session/login routes, preserve public MCP and local/CI. Do not deploy or enable administration.
- [x] T012 [US4] Update `docs/security/admin-threat-model.md`, `docs/architecture.md`, `docs/development.md` and `backend/database/knowledge/README.md` with operational setup, recovery, retention, grants and release gate. Confirm privacy, security, accessibility and performance.
- [x] T013 Run full locked CI and disposable PostgreSQL integration suite, all coverage floors and Spec Kit; record exact results in `specs/008-admin-release-hardening/verification.md`. Review owner acceptance separately before any hosted activation.

Implementation closure: PR #33 and PR #35 were merged; this follow-up adds explicit expiry, retry and all-protected-route denial regressions. See [verification](verification.md) for merged-head evidence. Merge this follow-up only after its own CI passes. Hosted activation remains a separate owner-approved operation, not a feature 008 coding task.
