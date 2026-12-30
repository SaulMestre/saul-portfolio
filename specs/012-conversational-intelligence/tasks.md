---
description: "Test-first implementation tasks for conversational intelligence and shared presentation"
---

# Tasks: Conversational Intelligence & Experience

**Input**: Design documents from `specs/012-conversational-intelligence/`  
**Prerequisites**: [plan](plan.md), [spec](spec.md), [research](research.md), [data model](data-model.md), [contracts](contracts/), [evaluation](evaluation.md), owner approval.  
**Tests**: REQUIRED; write and demonstrate failing tests for new behavior before implementation. All tasks remain open. No implementation in this planning PR.

**Format**: `[ID] [P?] [Story] Description`; [P] only independent different-file tasks; story and FR/SC IDs provide traceability. Paths are relative to repository root; new files explicitly identified.

## Phase 1: Setup

- [X] T001 Confirm owner approval of spec/plan/tasks/evaluation targets, inspect Feature 006 pending knowledge scope and Feature 010 contracts; record approval in `specs/012-conversational-intelligence/plan.md`.
- [X] T002 Capture existing deterministic baseline and regression commands using `backend/tests/Portfolio.Tests/Conversations/HybridEvidenceRetrieverTests.cs`, `ConversationAnswerTests.cs` (same directory), and `specs/012-conversational-intelligence/evaluation.md`; no real provider. (FR-012, SC-001, SC-002)
- [X] T003 Verify existing public reader projection and read-only access support passage/document/revision provenance in `backend/src/Portfolio.Infrastructure/Knowledge/PostgresPublishedKnowledgeReader.cs` and `PostgresSemanticKnowledgeReader.cs` (same directory); stop for owner approval if schema/permissions would change. (FR-002, FR-003, FR-011)

## Phase 2: Foundational (blocking)

### Tests first
- [X] T004 [P] Add provenance/withdrawal/locale/ranking regression tests in `backend/tests/Portfolio.Tests/Conversations/HybridEvidenceRetrieverTests.cs` and `backend/tests/Portfolio.Tests/PublishedKnowledgeQueriesTests.cs` plus `backend/tests/Portfolio.Tests/KnowledgePersistenceTests.cs` (FR-002, FR-003, FR-007).
- [X] T005 [P] Extend `frontend/src/features/projects/project-contract.test.ts` with malformed, unsafe link and bounded project data scenarios (FR-004, FR-006, FR-008).

### Implementation
- [X] T006 Carry validated canonical document/revision identifiers through `backend/src/Portfolio.Application/Knowledge/IPublishedKnowledgeReader.cs`, `PublishedKnowledgeQueries.cs` (same directory) and both existing knowledge reader implementations from T003; preserve publication and bounds (FR-002, FR-003, FR-007).
- [X] T007 Introduce neutral bounded query/focus contract in `backend/src/Portfolio.Application/Conversations/ConversationContracts.cs` and adapt `HybridEvidenceRetriever.cs` (same directory) to accept explicit context without coupling to web session; preserve lexical-only fallback and ranking (FR-001, FR-002, FR-007).
- [X] T008 Reconcile canonical shared project payload and validation limits in `frontend/src/features/projects/project-contract.ts` and `backend/src/Portfolio.Application/Projects/ProjectQueries.cs`; preserve existing catalog wire shapes, no alternate authority (FR-004, FR-008).
- [X] T009 Run T004–T005 and existing regression suites; document no DB/schema change in `specs/012-conversational-intelligence/plan.md`.

**Checkpoint**: Shared contracts and provenance validated before stories.

## Phase 3: User Story 1 - Contextual, grounded conversation (P1) MVP

**Independent test**: Project question, follow-up, explicit switch, ambiguity and reset; current citations and synthetic evaluation.

### Tests first
- [X] T010 [P] [US1] Extend `backend/tests/Portfolio.Tests/Conversations/ConversationAnswerTests.cs` with bilingual contextual answers, topic switch, ambiguity, greeting, unsupported/withdrawn facts, forged source and same-title distinct-document cases (FR-001–003).
- [X] T011 [P] [US1] Extend `backend/tests/Portfolio.Tests/Conversations/ConversationSessionStoreTests.cs` with focus/rolling outline beyond six turns, bounded eviction, reset/expiry, cancellation, stale-topic and no-extra-generation cases (FR-001, FR-011).
- [X] T012 [P] [US1] Add `backend/tests/Portfolio.Tests/Conversations/ConversationEvaluationTests.cs` and synthetic cases/scoring (new file) per evaluation protocol; assert baseline/candidate targets, no live model, record denominator and cases (FR-012, SC-001–002).

### Implementation
- [X] T013 [US1] Implement bounded context resolution in new `backend/src/Portfolio.Application/Conversations/ConversationFocusResolver.cs`; explicit subject takes precedence, ambiguous references clarify, resolve unique older topic via bounded structured outline, no generated text as evidence (FR-001, FR-002).
- [X] T014 [US1] Integrate focus and current evidence retrieval in `backend/src/Portfolio.Application/Conversations/ConversationService.cs` and `ConversationSession.cs` (same directory), maintain deterministic rolling outline (max eight topics/five facets/2 KiB, no additional model call), clear on reset/expiry; preserve grounding and existing bounds (FR-001, FR-002, FR-011).
- [X] T015 [US1] Implement current canonical source grouping in new `backend/src/Portfolio.Application/Conversations/ConversationSourceGrouping.cs` and integrate in ConversationService/Contracts, keep legacy citation wire fields unchanged (FR-003).
- [X] T016 [US1] Run US1 tests and compare baseline/candidate in `specs/012-conversational-intelligence/evaluation.md`; stop for review if target/regression gate fails (SC-001–002).

## Phase 4: User Story 2 - Understand projects visually (P1)

**Independent test**: Validate typed v2 JSON and render list/detail/technologies through inline and expanded views using synthetic catalog.

### Tests first
- [X] T017 [P] [US2] Add `backend/tests/Portfolio.Tests/Conversations/ConversationPresentationTests.cs` (new) covering allowlisted kinds, canonical data, association, publication, forged IDs/links, payload limits and text fallback (FR-004, FR-006).
- [X] T018 [P] [US2] Extend `backend/tests/Portfolio.Tests/Conversations/ConversationEndpointTests.cs` for v1 strict compatibility, v2 negotiation and unknown version rejection (FR-006, FR-013).
- [X] T019 [P] [US2] Extend `frontend/src/features/conversation/conversation-schema.test.ts` and `conversation-api.test.ts` (same directory) for legacy/v2 status, malformed optional extensions and fallback (FR-004, FR-006, FR-013).
- [X] T020 [P] [US2] Extend `frontend/src/features/projects/project-card.test.tsx` and add `frontend/src/features/projects/project-presentation.test.tsx` (new) for shared card/list/detail/technology rendering and safe navigation (FR-005, FR-008).
- [X] T021 [P] [US2] Extend `frontend/src/features/conversation/conversation.test.tsx` for desktop/inline/panel, mobile, keyboard/focus, locale, source groups and real events (FR-003, FR-005, FR-006, FR-013).

### Implementation
- [X] T022 [US2] Add allowlisted candidate and hydrated view contracts/resolver in new `backend/src/Portfolio.Application/Conversations/ConversationPresentation.cs`; integrate with ConversationService after grounding, read ProjectQueries only, drop invalid candidates independently (FR-004, FR-006).
- [X] T023 [US2] Update `backend/src/Portfolio.Infrastructure/Ai/Gemini/GeminiLanguageModelProvider.cs` and application AI contracts in `backend/src/Portfolio.Application/Ai/AiContracts.cs` for optional bounded proposal only; retain one attempt and strict answer validation (FR-004, FR-010).
- [X] T024 [US2] Implement v2 JSON/status negotiation and unchanged v1 mapping in `backend/src/Portfolio.Api/Conversations/ConversationEndpoints.cs` and `ConversationAvailability.cs` (same directory); allowlist proxy version headers in `frontend/src/app/api/conversations/conversation-proxy.ts` (FR-006, FR-013).
- [X] T025 [US2] Add versioned schema and client negotiation in `frontend/src/features/conversation/conversation-schema.ts`, `conversation-api.ts` (same directory); discard invalid optional view without losing core answer (FR-004, FR-006, FR-013).
- [X] T026 [US2] Extract host-neutral project view in new `frontend/src/features/projects/project-presentation.tsx` using `project-card.tsx` and canonical project contracts, injected detail navigation (FR-005, FR-008).
- [X] T027 [US2] Implement conversation-local inline/expanded detail panel and source/event view in `frontend/src/features/conversation/conversation.tsx`, `conversation.css` (same directory) and optional new `conversation-presentation.tsx` beside them; localized strings in `frontend/src/localization/messages.ts`; respect mobile focus/keyboard, no fabricated reasoning (FR-003, FR-005, FR-006, FR-013).
- [X] T028 [US2] Run US2 tests including existing proxy suite `frontend/src/app/api/conversations/conversation-proxy.test.ts`; verify v1 fallback and both locales (SC-003, SC-005).

## Phase 5: User Story 3 - Shared portfolio experience in MCP (P2)

**Independent test**: Read-only tools return published evidence with Gemini generation disabled; shared React view and host-free fallback.

### Tests first
- [X] T029 [P] [US3] Extend `backend/tests/Portfolio.Tests/PortfolioMcpTests.cs` and `PortfolioMcpRequestPolicyTests.cs` (same directory) for search/fetch, text/structured parity, invalid IDs, withdrawal, published-only and generation-independent operation (FR-007, FR-008, FR-011).
- [X] T030 [P] [US3] Extend `frontend/src/mcp/portfolio-app.test.tsx` and `project-explorer.test.tsx` (same directory) for shared presentation, existing tool data, injected detail loader and no-App fallback (FR-006, FR-008, FR-013).

### Implementation
- [X] T031 [US3] Add bounded shared read-only fetch/search use case in `backend/src/Portfolio.Application/Knowledge/PublishedKnowledgeQueries.cs`, with shared query/retriever from T007, explicit locale/subject, current publication and no generation/session dependency (FR-007, FR-008).
- [X] T032 [US3] Register typed tools in `backend/src/Portfolio.Api/Mcp/PortfolioMcpTools.cs`, enforce existing policy in `PortfolioMcpRequestPolicy.cs` (same directory), preserve `PortfolioMcpResources.cs` CSP and catalog contracts; text fallback useful without Apps (FR-007, FR-008, FR-011).
- [X] T033 [US3] Adapt `frontend/src/mcp/project-explorer.tsx` and `portfolio-app.tsx` (same directory) to shared project presentation components from T026; host owns session/layout, no web generation or global sidebar promises (FR-008, FR-013).
- [X] T034 [US3] Run US3 tests; document actual host verification requirement and any unsupported capability in `specs/012-conversational-intelligence/quickstart.md` (SC-003, SC-005).

## Phase 6: User Story 4 - Transparent and resilient interaction (P2)

**Independent test**: Fake errors, real stage events, JSON/SSE parity, cancellation/duplicate and old-client behavior.

### Tests first
- [X] T035 [P] [US4] Extend `backend/tests/Portfolio.Tests/Ai/GeminiProviderTests.cs` for safe 429, 503, timeout, configuration and invalid request category/hints, no auto retry (FR-010, FR-011).
- [X] T036 [P] [US4] Extend `backend/tests/Portfolio.Tests/Conversations/ConversationFailureDiagnosticsTests.cs` and `ConversationObservabilityTests.cs` (same directory) for sanitized diagnostics, allowed metrics, absence of visitor/provider raw data (FR-010, FR-011).
- [X] T037 [P] [US4] Extend `backend/tests/Portfolio.Tests/Conversations/ConversationAdmissionTests.cs` for cancellation, reset, duplicates and single generation attempt (FR-009–011).
- [X] T038 [US4] Add SSE/JSON parity, pre-admission negotiation, terminal failure and disconnect regressions to `backend/tests/Portfolio.Tests/Conversations/ConversationEndpointTests.cs` (FR-009, FR-011, FR-013).
- [X] T039 [P] [US4] Extend `frontend/src/app/api/conversations/conversation-proxy.test.ts` with streamed response, headers, forwarding and abort tests (FR-009, FR-011).
- [X] T040 [P] [US4] Extend `frontend/src/features/conversation/conversation-api.test.ts` for bounded SSE parser, invalid/EOF frames, no automatic resend (FR-009, FR-010).
- [X] T041 [P] [US4] Extend `frontend/src/features/conversation/conversation.test.tsx` for real progress only, manual retry, cancel, configuration/timeout localized states, no partial answer (FR-009, FR-010, FR-013).

### Implementation
- [X] T042 [US4] Categorize safe upstream status and bounded retry hints in `backend/src/Portfolio.Infrastructure/Ai/Gemini/GeminiTransport.cs` and `backend/src/Portfolio.Application/Ai/AiContracts.cs` without payload logging or auto retry (FR-010, FR-011).
- [X] T043 [US4] Update `backend/src/Portfolio.Api/Conversations/ConversationFailureLogger.cs` and `ConversationObservability.cs` (same directory) for safe stage/category/status/aggregate usage and duration (FR-010, FR-011).
- [X] T044 [US4] Emit actual stages from `backend/src/Portfolio.Application/Conversations/ConversationService.cs`; implement SSE adapter in new `backend/src/Portfolio.Api/Conversations/ConversationEventStream.cs` and integrate `ConversationEndpoints.cs` (same directory), preserve existing admission/timeouts and terminal transaction semantics (FR-009, FR-011, FR-013).
- [X] T045 [US4] Stream approved headers/body with cancel propagation in `frontend/src/app/api/conversations/conversation-proxy.ts`; implement bounded parser in `frontend/src/features/conversation/conversation-api.ts` and schema; preserve JSON fallback without auto-resend (FR-009, FR-010).
- [X] T046 [US4] Update `frontend/src/features/conversation/conversation.tsx` and `frontend/src/localization/messages.ts` with real stages, localized failure and explicit retry/cancel behavior; safe hints only (FR-009, FR-010, FR-013).
- [X] T047 [US4] Run US4 tests and verify no duplicate/partial commits, no excess provider calls and unchanged v1 behavior (SC-004–005).

## Phase 7: Polish & cross-cutting validation

- [X] T048 [P] Write ADR documenting shared capability ownership, versioning and safe progress in `docs/adr/012-conversational-intelligence.md` (proposed new directory if no ADR convention exists), update `docs/architecture.md` and relevant API docs to match actual implementation (FR-008, FR-009, FR-013).
- [X] T049 Run complete backend tests/build/coverage and frontend locked formatter, lint, typecheck, unit coverage, build and configured responsive/localized Playwright flows; record exact commands and results in implementation PR and `specs/012-conversational-intelligence/quickstart.md` (SC-003–005).
- [X] T050 Rerun bilingual benchmark and safe publication/abstention evaluation; report baseline/candidate, thresholds, numerator/denominator and limitations in `specs/012-conversational-intelligence/evaluation.md` (FR-012, SC-001–002).
- [X] T051 Review security, accessibility, localization, no secrets/real conversations, coverage, backward compatibility, rate/evidence limits and rollback; record in implementation PR and `specs/012-conversational-intelligence/analysis.md` (FR-011, FR-013, SC-003–005).
- [ ] T052 With separate owner permission only, smoke-test actual compatible MCP host and optional ingress/real model using synthetic prompts; record host/version and limits, omit unsupported streaming capability if unverified; update `specs/012-conversational-intelligence/quickstart.md`. Otherwise explicitly report not run (FR-008, FR-009, FR-013).
- [X] T053 Present coherent implementation PR with actual green required checks and owner-review gates; no automatic merge/deploy. Update feature task statuses only where verified in `specs/012-conversational-intelligence/tasks.md`.

## Phase 8: Amendment - Project cards from published documents (US2, FR-014, SC-006)

**Status**: owner-approved; implementation in progress after T054.

**Independent test**: Import a synthetic project document, confirm no card; publish, and the same card appears in HTTP, MCP and chat without a rebuild or restart; retract, and it disappears.

### Gate

- [X] T054 [US2] Record owner approval of the amendment (spec, plan, YamlDotNet dependency, migration, view and grant) in `specs/012-conversational-intelligence/plan.md`.
- [X] T055 [US2] Add and audit the approved YamlDotNet version in `backend/src/Portfolio.Application/Portfolio.Application.csproj` and update the affected `packages.lock.json` files.

### Tests first

- [X] T056 [P] [US2] Add parser cases per `contracts/project-frontmatter.md` in new `backend/tests/Portfolio.Tests/ProjectFrontmatterTests.cs`, including limits, duplicate keys and documents without a `project` block.
- [X] T057 [P] [US2] Add body-only chunking and coverage-validation cases in `backend/tests/Portfolio.Tests/KnowledgeIngestionTests.cs` and `KnowledgeDomainTests.cs` (same directory).
- [X] T058 [P] [US2] Add `invalid_project_metadata` (no draft stored) and `project_id_conflict` cases in `backend/tests/Portfolio.Tests/AdminKnowledgeImportEndpointTests.cs` and `AdminKnowledgeLifecycleIntegrationTests.cs` (same directory).
- [X] T059 [P] [US2] Add publish, republish, retract, reindex, duplicate-ID and reader-permission cases against isolated PostgreSQL in `backend/tests/Portfolio.Tests/KnowledgePersistenceTests.cs`.
- [X] T060 [P] [US2] Add merge, precedence, ordering, unconfigured fallback, failing reader and 50-project bound cases in `backend/tests/Portfolio.Tests/ProjectCatalogTests.cs` and `ProjectEndpointTests.cs` (same directory).
- [X] T061 [P] [US2] Add chat eligibility cases (cited source document, title mention, retracted project) and the 12-project presentation limit (12 accepted, 13 rejected) in `backend/tests/Portfolio.Tests/Conversations/ConversationPresentationTests.cs`.
- [X] T062 [P] [US2] Add localized error cases in `frontend/src/features/admin/admin-document-form.test.tsx` and `admin-document-actions.test.tsx` (same directory).

### Implementation

- [X] T063 [US2] Implement bounded parsing in new `backend/src/Portfolio.Application/Knowledge/ProjectFrontmatter.cs` using `data-model.md` `ProjectMetadata` and `ProjectRules`; integrate with `KnowledgeDocumentImport.cs` (same directory) and `backend/src/Portfolio.Api/Administration/AdminKnowledgeImportEndpoints.cs`.
- [X] T064 [US2] Carry `data-model.md` `KnowledgeRevision.ProjectMetadata` through `backend/src/Portfolio.Domain/Knowledge/KnowledgeRevision.cs` and reindexing; index only the body in `KnowledgeChunker.cs` and validate it in `KnowledgeChunk.cs`.
- [X] T065 [US2] Add the revision metadata, active project ID, unique index and `knowledge.published_projects` view (`data-model.md` `PublishedProject`) through an EF migration in `backend/src/Portfolio.Infrastructure/Knowledge/Persistence/`.
- [X] T066 [US2] Persist, publish and retract metadata atomically in `backend/src/Portfolio.Infrastructure/Knowledge/PostgresKnowledgeDocumentStore.cs`; map the unique violation to `project_id_conflict` through `KnowledgeDocumentWorkflow.cs` and `AdminKnowledgeLifecycleEndpoints.cs` instead of `admin_unavailable`.
- [X] T067 [US2] Update the grant and expected migration count in `scripts/verify_knowledge_database.sh` and add assertions in `backend/database/knowledge/tests/verify.sql`.
- [X] T068 [US2] Add the published-project port in `backend/src/Portfolio.Application/Projects/` and its adapter in `backend/src/Portfolio.Infrastructure/Projects/`; make `ProjectQueries.cs` asynchronous and merged, and register it on the read-only data source in `backend/src/Portfolio.Api/Program.cs` and `Conversations/ConversationRegistration.cs`.
- [X] T069 [US2] Adapt consumers: `backend/src/Portfolio.Api/Projects/ProjectEndpoints.cs` (503 on reader failure, plus `openapi.json`), `Mcp/PortfolioMcpTools.cs`, `backend/src/Portfolio.Application/Knowledge/PublishedKnowledgeAccess.cs` and `Conversations/ConversationPresentation.cs` (raise `MaximumProjects` to 12) with `ConversationService.cs`.
- [X] T070 [US2] Add both error messages in `frontend/src/features/admin/admin-document-form.tsx`, `admin-document-actions.tsx` and `frontend/src/localization/messages.ts`.

### Validation

- [X] T071 [US2] Document the frontmatter format and the hosted order (migration, grant, code) in `docs/architecture.md` and the knowledge operations documentation under `docs/`.
- [ ] T072 [US2] Run the full backend suite with isolated PostgreSQL, coverage, frontend checks and the `quickstart.md` amendment scenarios; record actual results in `specs/012-conversational-intelligence/quickstart.md`.

**Order**: T054 -> T055 -> T056–T062 -> T063 -> T064 -> T065 -> T066 -> T067 -> T068 -> T069 -> T070 -> T071 -> T072. Tests and implementation ship in one coherent PR.

## Dependencies & Execution Order

- Setup T001–T003 -> Foundation T004–T009 -> US1 T010–T016 -> US2 T017–T028 -> US3 T029–T034 -> US4 T035–T047 -> Polish T048–T053.
- US1 is independently useful with v1 text; US2 can be tested using fake grounded responses; US3 depends on shared renderers T026 and foundation, not on web generation/session; US4 uses v2 negotiation T024 and tests independently with fakes.
- Within each story, finish failing tests before implementation, models before services before transport/UI, then checkpoint. [P] tasks use separate files within their phase; sequential shared-file modifications avoid conflicts. Do not start a later phase before prerequisite checkpoints.
- MVP: US1, then both visual options US2, then MCP parity US3 and reliability US4. All four are required for full feature acceptance. Stop at checkpoints for owner feedback; no deployment implied.
