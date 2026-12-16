# Tasks: Public Portfolio Experience

**Input**: [spec.md](spec.md), [plan.md](plan.md).  
**Prerequisites**: owner approval of this specification, plan and tasks. Tests are mandatory; preserve existing gates.

## Phase 1 — Baseline

- [ ] T001 Confirm current main and feature 008 closure, read constitution, product brief and relevant frontend contracts. Record baseline and exact CI evidence in verification.md. (FR-008)
- [ ] T002 Inspect existing shell, header, tokens, localization, catalog and MCP widget usage. Identify owner-approved content and current truthful MCP status. (FR-002–05)

## Phase 2 — US1: Home identity and illustration

- [ ] T003 [US1] Write shell and locale tests for introduction, main section anchors, theme/language behavior and heading order. Add responsive visual cases at 320/768/1440. (FR-001–02, FR-006–07)
- [ ] T004 [US1] Implement approved hero layout, original optimized illustrated character and functional section links. Use shared semantic tokens and reduced-motion behavior. (FR-001–02, FR-006–07)
- [ ] T005 [US1] Refine public layout/header where needed; preserve private routes, skip link, theme and localization. (FR-002, FR-007–08)

## Phase 3 — US2: Project presentation

- [ ] T006 [US2] Test approved linked/unlinked records, long localized text, empty/unavailable states and shared MCP compatibility. (FR-003, FR-007, FR-009)
- [ ] T007 [US2] Implement responsive visual project grid using approved API content only; avoid fabricated thumbnails, technology tags or destinations. (FR-003, FR-009)

## Phase 4 — US3/US4: AI and journey

- [ ] T008 [US3] Test explicitly unavailable chat, absence of question submission/network requests, verified MCP wording and meaningful actions. (FR-004, FR-009)
- [ ] T009 [US3] Implement question surface and separate MCP integration information using localized, honest copy. (FR-004)
- [ ] T010 [US4] Add localized compact visual journey introduction and test honest presentation without fabricated milestones or nonfunctional controls. Omit unapproved contact actions. (FR-005, FR-009)

## Phase 5 — Quality and acceptance

- [ ] T011 Run locked formatter, lint, typecheck, unit tests/coverage, build and browser checks; preserve 85% coverage floors, all existing CI gates and performance budgets. (SC-001–04)
- [ ] T012 Inspect desktop/mobile screenshots in both themes/locales, keyboard, reduced motion and zoom where available; record actual results and obtain owner visual approval. (SC-001, SC-003)
- [ ] T013 Record verification and remaining release checklist, update affected architecture/status docs, ensure no unapproved content, admin activation or deployment. Open draft implementation PR, mark ready only when exact-head required checks pass. (FR-008, SC-004–05)

Tests precede corresponding implementation. T001–T002 precede all stories. T011–T013 require completed story candidates. No changes to managed Spec Kit manifests.

## Traceability

| Requirements | Tasks |
| --- | --- |
| FR-001–002, FR-006–007 | T002–T005, T011–T012 |
| FR-003 | T002, T006–T007 |
| FR-004–005, FR-009 | T008–T010, T013 |
| FR-008 | T001, T005, T011–T013 |
| SC-001–05 | T011–T013 |
