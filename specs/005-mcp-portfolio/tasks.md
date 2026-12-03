# Tasks: Public Portfolio and First MCP App

**Prerequisite**: Owner approves spec, initial content, plan and tasks.
Tests are mandatory. All source/technical artifacts English, UI ES/EN.

## Phase 1 — Setup and dependency proof

- [x] T001 Confirm main and PR #18 baseline; record in specs/005-mcp-portfolio/verification.md; inspect actual backend projects, frontend and CI.
- [ ] T002 Resolve exact official MCP C# SDK, React bridge/peers and bundler; review license/advisories, generate backend and frontend locks through package managers, validate clean restore and protocol/HTML packaging feasibility. No floating dependencies or fabricated hashes.
- [ ] T003 Document SDK/version, resource packaging and deployment decision in docs/architecture.md and specs/005-mcp-portfolio/research.md; use locked Prettier on changed frontend files.

## Phase 2 — US1: Shared public catalog

- [x] T004 [US1] Write deterministic backend tests in backend/tests/Portfolio.Tests for publication, both locales, invalid catalog, limits, missing IDs and parity-ready DTOs.
- [x] T005 [US1] Implement ProjectRecord fields and Catalog constraints from data-model.md in Domain/Projects and Infrastructure/Projects; include only owner-approved seed. Keep draft fixtures in tests.
- [x] T006 [US1] Implement PublicProjectSummary, PublicProjectDetail and ProjectListResult fields and list/detail queries in Application/Projects; map explicit DTOs in Api/Projects and expose validated HTTP endpoints/OpenAPI.
- [x] T007 [US1] Add web adapter and frontend tests in frontend/src/features/projects and shell; consume authoritative API, distinguish missing service from empty, reuse cards and localization.

## Phase 3 — US2: Public MCP transport

- [x] T008 [US2] Write protocol-level tests in backend/tests/Portfolio.Tests for discovery, schemas, annotations, success/invalid calls, publication and HTTP parity.
- [x] T009 [US2] Register official MCP SDK in Api/Mcp and Program.cs, map /mcp, implement list_projects and get_project_details using the same application queries, structured and textual fallback.
- [x] T010 [US2] Implement and test request bounds, host/origin, rate limiting, cancellation and safe errors/logging in Api; verify /health remains independent.

## Phase 4 — US3: Interactive MCP App

- [x] T011 [US3] Write component/bridge tests in frontend/src/mcp and features/projects for View state fields, tool selection, list/detail transitions, invalid result, empty and error states.
- [x] T012 [US3] Implement React widget with shared ProjectCard/tokens, official bridge, localized labels, safe structured result validation and host theme/keyboard handling; no direct network or arbitrary HTML.
- [x] T013 [US3] Implement reproducible HTML build and backend publish resource handoff; test MIME, metadata, actual resource read and clean publish with no separate Node server at runtime.
- [x] T014 [US3] Exercise actual built view in reference host with real tool interaction; add browser and accessibility regression tests in frontend/e2e.

## Phase 5 — Quality and host verification

- [x] T015 Run full locked build, tests, audit, formatter and existing required checks; record coverage and evidence in specs/005-mcp-portfolio/verification.md. Preserve current floors; no disabling checks.
- [x] T016 Obtain owner code review; request approval for HTTPS test deployment with cost/configuration disclosed.
- [x] T017 Verify ChatGPT preview connection and record observed tool results and owner-reported acceptance. Claude deferred by owner on 2026-12-03; no compatibility claim. Broader release verification remains separate.
- [ ] T018 Update architecture and completed tasks from actual results; keep public CTA, directory submission and integrated chatbot outside this scope.

## Verification status

See [verification.md](verification.md) for the actual green checkpoint and remaining evidence. Tasks with incomplete acceptance criteria remain unchecked. T008, T010, T013 and T014 have green evidence at head 2134aa2. T006 and T015 are verified by the final PR #20 head and merged implementation record; dependency review tasks T002–T003 remain open until all records are complete. T016–T017 have owner-approved preview evidence; T018 remains open for final release documentation. Claude and manual visual acceptance are deferred, not passed.

## Dependencies

T001–T003 before application work; T004 before T005–T006. T007 and
T008 may proceed after T006. T009–T010 before end-to-end T013–T014.
T011 precedes T012. T015 before owner review, T016 before T017.
Do not present a knowingly incomplete or failing candidate for approval.

## Traceability

FR-001–002: T004–T007,T009–T010; FR-003: T002,T008–T010;
FR-004–006: T008–T014; FR-007: T007,T011–T015;
FR-008: T004,T008,T010,T012–T013; FR-009: T001–T003,T015;
FR-010: T016–T018. SC-001: T004–T010; SC-002: T008–T013;
SC-003: T011–T014; SC-004: T014–T015; SC-005: T016–T018.

Prefer one narrow implementation PR after dependency proof, splitting only
when required for authentic lock generation or independent review.
