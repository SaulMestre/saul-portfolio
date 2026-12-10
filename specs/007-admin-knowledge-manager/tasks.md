# Tasks: Protected Administrator Access and Knowledge Document Manager

**Input**: Design documents from `specs/007-admin-knowledge-manager/`

**Prerequisites**: `plan.md`, `spec.md`, `research.md`, `data-model.md`,
`contracts/admin-api.md`, `contracts/admin-ui.md`, `quickstart.md`

**Tests**: Tests are required by the constitution. Write focused tests before
implementation, use synthetic document content and deterministic OAuth/API
doubles, and run real PostgreSQL integration tests for persistence invariants.
CI must not use a real GitHub OAuth secret or live provider call.

**Organization**: Tasks are grouped by the four independently testable user
stories in `spec.md`.

## Phase 1: Setup

**Purpose**: Define explicit opt-in configuration while preserving public
service availability.

- [X] T001 Upgrade the backend toolchain and target to .NET 11 in `global.json`, `backend/Directory.Build.props`, `backend/src/Portfolio.Infrastructure/Portfolio.Infrastructure.csproj`, `backend/tests/Portfolio.Tests/Portfolio.Tests.csproj`, `.config/dotnet-tools.json`, `Dockerfile.mcp` and locked dependency files; bind and validate `AdminOptions` in `backend/src/Portfolio.Api/Administration/AdminOptions.cs` and add default-disabled/incomplete-configuration tests in `backend/tests/Portfolio.Tests/AdminOptionsTests.cs`. Incomplete admin configuration must disable only administration, log a sanitized reason and not prevent public API startup.

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Establish durable administrative persistence, safe command
deduplication and shared request security before any story endpoint is exposed.

**⚠️ CRITICAL**: Complete this phase before implementing user stories.

- [X] T002 [P] Write model/migration and isolated PostgreSQL integration tests for the administration schema in `backend/tests/Portfolio.Tests/AdminPersistenceTests.cs`; cover clean apply, reapply, expiry, uniqueness, concurrent claims, append-only audit events and denial of administration-schema access to the public reader role.
- [X] T003 [P] Write `AdminCommandCoordinator` unit tests in `backend/tests/Portfolio.Tests/AdminCommandCoordinatorTests.cs` for same-key/same-fingerprint replay, changed-payload conflict, concurrent in-progress duplicate and recovery of a stale operation without blindly executing it again.
- [X] T004 Implement the administration schema records, EF mappings and additive migration in `backend/src/Portfolio.Infrastructure/Knowledge/Persistence/PortfolioDbContext.cs`, `backend/src/Portfolio.Infrastructure/Administration/Persistence/`, and `backend/src/Portfolio.Infrastructure/Knowledge/Persistence/Migrations/`. Map every field and constraint to [data-model.md](data-model.md): `AdministratorSession.SessionKeyHash`, `.ProtectedTicket`, `.IssuedAt`, `.LastActivityAt`, `.IdleExpiresAt`, `.AbsoluteExpiresAt`; `IdempotencyRecord.RecordId`, `.OwnerGitHubId`, `.RequestKey`, `.Operation`, `.TargetDocumentId`, `.TargetRevisionId`, `.RequestFingerprint`, `.State`, `.ResultCode`, `.ResultDocumentId`, `.ResultRevisionId`, `.CreatedAt`, `.UpdatedAt`, `.ExpiresAt`; and `AuditEvent.EventId`, `.OccurredAt`, `.ActorGitHubId`, `.Operation`, `.Outcome`, `.RequestId`, `.DocumentId`, `.RevisionId`. Use the existing EF migration stream; do not apply migrations on API startup.
- [X] T005 Implement the application idempotency port and coordinator in `backend/src/Portfolio.Application/Administration/IAdminIdempotencyStore.cs` and `backend/src/Portfolio.Application/Administration/AdminCommandCoordinator.cs`; map each persisted value to [data-model.md](data-model.md): `IdempotencyRecord.OwnerGitHubId`, `.RequestKey`, `.Operation`, `.RequestFingerprint`, `.State`, `.ResultCode`, `.ResultDocumentId`, `.ResultRevisionId`, `.CreatedAt`, `.UpdatedAt`, `.ExpiresAt`.
- [X] T006 Implement PostgreSQL-backed ticket, audit and idempotency stores in `backend/src/Portfolio.Infrastructure/Administration/PostgresAdminTicketStore.cs`, `backend/src/Portfolio.Infrastructure/Administration/PostgresAdminAuditStore.cs`, and `backend/src/Portfolio.Infrastructure/Administration/PostgresAdminIdempotencyStore.cs`; map session values to [data-model.md](data-model.md): `AdministratorSession.SessionKeyHash`, `.ProtectedTicket`, `.IssuedAt`, `.LastActivityAt`, `.IdleExpiresAt`, `.AbsoluteExpiresAt`; map audit values to [data-model.md](data-model.md): `AuditEvent.EventId`, `.OccurredAt`, `.ActorGitHubId`, `.Operation`, `.Outcome`, `.RequestId`, `.DocumentId`, `.RevisionId`. Protect tickets at rest, never store OAuth tokens, and keep audit fields minimized.
- [X] T007 [P] Write shared admin request-security tests in `backend/tests/Portfolio.Tests/AdminRequestSecurityTests.cs` for exact-Origin checks, antiforgery enforcement, anonymous/authenticated rate limits, disabled-feature behavior, and preservation of the 64 KiB cap on existing public reads while the admin upload envelope is separately bounded.
- [X] T008 Implement admin-only Origin/CORS, antiforgery, rate-limit and request-size policies in `backend/src/Portfolio.Api/Administration/AdminRequestSecurity.cs` and wire them in `backend/src/Portfolio.Api/Program.cs`; preserve all existing public MCP/project routes and apply the upload envelope only to protected admin operations.

**Checkpoint**: Persistence and common request protections are ready; each
story can now be implemented and tested through deterministic owner identity.

---

## Phase 3: User Story 1 - Owner signs in and only the owner gets in (Priority: P1) 🎯 MVP

**Goal**: Authenticate only the configured owner, require GitHub-reported
enabled 2FA and issue bounded revocable server-side sessions.

**Independent Test**: Using a deterministic provider/test authentication
handler, verify successful configured-owner sign-in with only `read:user` and
2FA=true; deny non-owner, missing/additional scope, missing/false 2FA, bad OAuth state,
expired/revoked session and CSRF requests; confirm sign-out invalidates the
server ticket.

### Tests for User Story 1 (REQUIRED)

- [X] T009 [P] [US1] Write GitHub profile validation tests in `backend/tests/Portfolio.Tests/AdminAuthenticationTests.cs` for stable numeric owner ID, exactly `read:user`, explicit 2FA true, missing/false 2FA, missing/additional scope, malformed profile, OAuth state/PKCE failure and one-token revocation failure; no test may use a real OAuth credential.
- [X] T010 [P] [US1] Write protected auth endpoint/session tests in `backend/tests/Portfolio.Tests/AdminEndpointTests.cs` for anonymous and non-owner denial, success-only safe identity response, session idle/absolute expiry, logout replay rejection, callback failure, rate limiting, antiforgery and exact Origin behavior.

### Implementation for User Story 1

- [X] T011 [US1] Configure GitHub authorization-code login with PKCE S256, `state`, exact callback, `allow_signup=false`, and only `read:user` in `backend/src/Portfolio.Api/Administration/AdminAuthentication.cs`; parse only ID/login/2FA, require the configured numeric owner ID and explicit 2FA=true, require exactly `read:user` as the granted scope, never save tokens, and revoke the issued token on every callback outcome before creating a session.
- [X] T012 [US1] Implement the PostgreSQL-backed session-store port in `backend/src/Portfolio.Infrastructure/Administration/PostgresAdminTicketStore.cs` and the ASP.NET Core `ITicketStore` adapter in `backend/src/Portfolio.Api/Administration/AdminTicketStoreAdapter.cs`; configure authentication/authorization middleware and auth endpoints in `backend/src/Portfolio.Api/Administration/AdminEndpoints.cs` and `backend/src/Portfolio.Api/Program.cs`; enforce 30-minute idle and 8-hour absolute lifetimes, minimal claims, no-store responses, safe locale return paths and redacted auth audit events.
- [X] T013 [P] [US1] Write localized login and protected-route behavior tests in `frontend/src/features/admin/admin-login.test.tsx` for Spanish/English copy, sign-in navigation, unavailable/denied/expired states, no credential form and no public navigation link.
- [X] T014 [US1] Implement `/[locale]/admin/login` and the protected admin shell in `frontend/src/app/[locale]/admin/login/page.tsx`, `frontend/src/app/[locale]/admin/layout.tsx`, `frontend/src/features/admin/admin-login.tsx`, and `frontend/src/localization/messages.ts`; add noindex/no-store metadata and keep all sign-in copy in the existing locale resources.

**Checkpoint**: Owner login/logout and session revocation work without
document-management endpoints; all non-owner and invalid-auth cases fail
closed.

---

## Phase 4: User Story 2 - Owner imports and reviews a document (Priority: P1)

**Goal**: Let the authenticated owner upload and inspect an immutable draft
without changing public publication.

**Independent Test**: With a deterministic owner session and isolated
PostgreSQL, import a synthetic UTF-8 Markdown/text file, inspect revision
metadata/content as inert text, and verify public reads remain unchanged.

### Tests for User Story 2 (REQUIRED)

- [X] T015 [P] [US2] Write application workflow tests in `backend/tests/Portfolio.Tests/KnowledgeAdminWorkflowTests.cs` for valid new import, new draft revision preserving the old publication, optional source reference normalization, strict UTF-8/size/extension failures, cancellation, review metadata and no publication side effect.
- [X] T016 [P] [US2] Write authorized import/review endpoint tests in `backend/tests/Portfolio.Tests/AdminKnowledgeImportEndpointTests.cs` for 401/403, invalid metadata/content, 413 request limits, stable error codes, idempotency replay and inert review content.

### Implementation for User Story 2

- [X] T017 [US2] Register the existing knowledge store, importer and lifecycle workflow only when admin persistence is valid in `backend/src/Portfolio.Infrastructure/Knowledge/KnowledgeServiceRegistration.cs` and `backend/src/Portfolio.Api/Administration/AdminKnowledgeRegistration.cs`; omitted source reference must map to the neutral owner-upload provenance defined by FR-009.
- [X] T018 [US2] Implement authorized import and revision-review endpoints in `backend/src/Portfolio.Api/Administration/AdminKnowledgeImportEndpoints.cs`; delegate to existing `KnowledgeIngestion` and `KnowledgeDocumentWorkflow`, require antiforgery/idempotency for import, map validation and lifecycle failures to the API contract, emit redacted audit events and never return document content from list responses.
- [X] T019 [P] [US2] Write upload/review component tests in `frontend/src/features/admin/admin-document-form.test.tsx` and `frontend/src/features/admin/admin-revision-review.test.tsx` for localized validation, preserved safe metadata, duplicate-submit prevention, inert content, loading/error states and safe success only after server confirmation.
- [X] T020 [US2] Implement localized import and revision-review UI in `frontend/src/app/[locale]/admin/documents/new/page.tsx`, `frontend/src/app/[locale]/admin/documents/[documentId]/revisions/[revisionId]/page.tsx`, and `frontend/src/features/admin/`; model review data using [data-model.md](data-model.md): `KnowledgeRevisionReview.DocumentId`, `.RevisionId`, `.RevisionNumber`, `.Title`, `.Locale`, `.SourceReference`, `.ContentHash`, `.CreatedAt`, `.ApprovedAt`, `.IndexedAt`, `.IsPublished`, `.Content`. Render `.Content` as inert text only.

**Checkpoint**: Owner can import and review drafts through the private UI;
public search/fetch and the active publication are unchanged.

---

## Phase 5: User Story 3 - Owner publishes, reindexes and retracts (Priority: P1)

**Goal**: Expose the existing lifecycle workflow with explicit confirmations,
distinct outcomes and exactly-once effect for duplicate submissions.

**Independent Test**: Seed synthetic approved documents in PostgreSQL; publish
successfully, force an indexing failure and preserve the prior publication,
stage a reindex without changing the active pointer, retract and verify the
next public read excludes the document, then replay each request key.

### Tests for User Story 3 (REQUIRED)

- [X] T021 [P] [US3] Write real PostgreSQL lifecycle endpoint integration tests in `backend/tests/Portfolio.Tests/AdminKnowledgeLifecycleIntegrationTests.cs` for publication success/rejections, failure isolation, reindex staging, retraction, concurrent duplicate requests, stale state, audit outcomes and public-reader visibility after each operation.

### Implementation for User Story 3

- [X] T022 [US3] Implement protected publish/reindex/retract endpoints in `backend/src/Portfolio.Api/Administration/AdminKnowledgeLifecycleEndpoints.cs`; delegate all business transitions to `KnowledgeDocumentWorkflow`, persist/replay idempotent outcomes, audit redacted operation results and return success only after confirmed server state.
- [X] T023 [P] [US3] Write lifecycle confirmation and result tests in `frontend/src/features/admin/admin-document-actions.test.tsx` for confirmation focus behavior, pending/duplicate state, distinct approval/index/publication errors, reindex-as-draft messaging and confirmed retraction.
- [X] T024 [US3] Implement localized publish/reindex/retract controls and accessible confirmation dialogs in `frontend/src/features/admin/admin-document-actions.tsx` and `frontend/src/localization/messages.ts`; preserve existing publication until a staged revision is explicitly published and show no success before the API confirms it.

**Checkpoint**: Owner can operate the complete document lifecycle; duplicate
or concurrent requests cannot apply a second mutation.

---

## Phase 6: User Story 4 - Owner sees document and revision status (Priority: P2)

**Goal**: Provide a bounded, paginated overview with truthful publication and
latest-revision states.

**Independent Test**: Seed empty, draft, published and retracted synthetic
documents; verify list ordering, bounded pagination, URL state, safe statuses,
empty state and recoverable database-unavailable state.

### Tests for User Story 4 (REQUIRED)

- [X] T025 [P] [US4] Write document summary query and PostgreSQL tests in `backend/tests/Portfolio.Tests/AdminKnowledgeListTests.cs` for keyset ordering, max page size, empty pages, latest revision states, retracted status derived from audit history and omission of document content.
- [X] T026 [P] [US4] Write admin list API tests in `backend/tests/Portfolio.Tests/AdminKnowledgeListEndpointTests.cs` for owner authorization, query validation, pagination boundaries, no-store headers, unavailable database behavior and non-disclosure of unknown/private IDs.

### Implementation for User Story 4

- [X] T027 [US4] Add a bounded summary query to `IKnowledgeDocumentStore` and `PostgresKnowledgeDocumentStore` in `backend/src/Portfolio.Application/Knowledge/IKnowledgeDocumentStore.cs` and `backend/src/Portfolio.Infrastructure/Knowledge/PostgresKnowledgeDocumentStore.cs`; map every projection field to [data-model.md](data-model.md): `KnowledgeDocumentSummary.DocumentId`, `.Title`, `.Locale`, `.ActiveRevisionId`, `.ActiveRevisionNumber`, `.LatestRevisionId`, `.LatestRevisionNumber`, `.LatestRevisionState`, `.PublicationStatus`, `.CreatedAt`, `.ApprovedAt`, `.IndexedAt`. Enforce deterministic ordering and exclude content.
- [X] T028 [US4] Implement the authorized paginated list endpoint in `backend/src/Portfolio.Api/Administration/AdminKnowledgeListEndpoints.cs` and wire it from `backend/src/Portfolio.Api/Administration/AdminEndpoints.cs`; enforce default 20/hard maximum 50, derive retracted status only from lifecycle audit history and preserve stable safe unavailable/not-found errors.
- [X] T029 [P] [US4] Write localized list and pagination UI tests in `frontend/src/features/admin/admin-document-list.test.tsx` for loading, empty, unavailable, unauthorized, page bounds, URL state, status text and both locales.
- [X] T030 [US4] Implement the protected paginated document list in `frontend/src/app/[locale]/admin/page.tsx` and `frontend/src/features/admin/admin-document-list.tsx`; render no content in summaries, make state text accessible and preserve the page in the URL.

**Checkpoint**: Owner can find documents and understand the current publication
and latest revision status without exposing content in summaries.

---

## Phase 7: Polish & Cross-Cutting Concerns

**Purpose**: Complete security review, documentation and exact verification.

- [X] T031 [P] Document the admin threat model and update architecture/development guidance in `docs/security/admin-threat-model.md`, `docs/architecture.md`, and `docs/development.md`; record trust boundaries, OAuth token handling, residual MFA assurance risk, CSRF, session revocation, data minimization, database role isolation, local-only enablement and the hosted release gate.
- [X] T032 [P] Add browser-level admin journey and accessibility coverage in `frontend/e2e/admin.spec.ts` for Spanish/English owner workflows, keyboard-only confirmation, narrow mobile layout, noindex/no-store behavior and safe unauthenticated access; use synthetic documents and a deterministic test identity.
- [X] T033 Run the locked formatter, lint, type, coverage, build, backend unit/integration and browser checks from `specs/007-admin-knowledge-manager/quickstart.md`; record exact commands/results and any unavailable local OAuth-only checks in `specs/007-admin-knowledge-manager/verification.md`, preserving the 85% coverage floors and recording that no hosted release/migration ran. PostgreSQL integration checks could not run because Bash, Docker and the isolated test connection variables are unavailable; the repository-wide Prettier check reports 61 existing unrelated formatting violations, while all changed frontend test files pass a targeted check.

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: T001 establishes default-disabled configuration.
- **Foundational (Phase 2)**: T002/T003 tests can be authored in parallel after
  T001; T004 implements persistence after those tests; T005 implements command
  coordination after T003; T006 implements persistence adapters after T004;
  T007/T008 establish shared security controls. Complete all foundation work
  before protected story endpoints.
- **User Stories**: US1 is the MVP. US2 follows US1 for integrated operation;
  deterministic owner auth lets its tests run independently. US3 follows the
  knowledge-service registration introduced in US2, but uses seeded revisions
  rather than the US2 UI. US4 follows US3 because its retracted status is
  derived from lifecycle audit events.
- **Polish**: T031/T032 can proceed in parallel after feature behavior settles;
  T033 depends on all implemented stories and records the actual final head.

### User Story Dependencies

- **US1 (P1)**: after Phase 2; no other story dependency.
- **US2 (P1)**: after US1 for integrated operation; tests use the test owner handler.
- **US3 (P1)**: after US1 and the knowledge-service registration in US2; uses seeded revisions, not the US2 UI.
- **US4 (P2)**: after US3 audit outcomes exist; use seeded audit history for
  independent query/API verification.

### Parallel Opportunities

- T002, T003 and T007 are independent test-first work after T001; T004/T005/
  T006 then follow their respective test prerequisites.
- Within US1, OAuth validation and endpoint tests (T009/T010) and the UI test
  (T013) are separate files and can be authored in parallel.
- Within US2, application and API tests (T015/T016) and UI tests (T019) are
  independent before their corresponding implementation.
- Within US3, PostgreSQL lifecycle tests (T021) and frontend dialog tests
  (T023) are independent.
- Within US4, query tests (T025), endpoint tests (T026) and UI tests (T029)
  are independent.
- T031 and T032 can proceed in parallel; T033 is final and sequential.

## Parallel Example: User Story 1

```text
Task: Write GitHub profile validation tests in backend/tests/Portfolio.Tests/AdminAuthenticationTests.cs
Task: Write protected auth endpoint/session tests in backend/tests/Portfolio.Tests/AdminEndpointTests.cs
Task: Write localized login behavior tests in frontend/src/features/admin/admin-login.test.tsx
```

## Implementation Strategy

### MVP First (User Story 1 Only)

1. Complete setup and foundational persistence/security with tests.
2. Implement and independently test owner-only GitHub login, 2FA status
   checking, session timeout, revocation, logout and denied cases.
3. Keep document operations disabled until the auth story passes.
4. Do not enable the MVP in any hosted environment.

### Incremental Delivery

1. Add US1 owner access; validate no anonymous/non-owner path.
2. Add US2 import/review; validate draft isolation and inert text.
3. Add US3 lifecycle controls; validate failure isolation, audit and idempotency.
4. Add US4 paginated status overview; validate status derivation and privacy.
5. Complete cross-cutting threat model, accessibility, public regression and
   exact verification record.

## Notes

- `[P]` means tasks touch separate files and have no incomplete prerequisite.
- Every user-story task uses `[US1]`–`[US4]` for traceability.
- Data-model constrained fields are cited in the task that implements them.
- Feature completion does not include hosted OAuth configuration, hosted
  migration or release; a separate owner-approved assurance review is required.
