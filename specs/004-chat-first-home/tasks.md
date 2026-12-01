# Tasks: Chat-first Home

**Input**: [spec.md](spec.md), [plan.md](plan.md), [research.md](research.md),
[data-model.md](data-model.md), [contracts/ui.md](contracts/ui.md),
[quickstart.md](quickstart.md).
**Prerequisites**: PR #15 specification approved; owner approval of this
plan/tasks before implementation. Tests are required; all existing gates
remain mandatory. Paths are relative to the repository root.

## Phase 1 — Setup

- [x] T001 Confirm current main, approved specification and clean dependency baseline; record PR #15 successful checks and any current advisory changes in specs/004-chat-first-home/verification.md.

## Phase 2 — Foundation

- [x] T002 Inspect frontend/src/localization/messages.ts, frontend/src/features/shell/portfolio-shell.tsx and existing layout/tokens; keep metadata and footer copy separate from new home strings. No dependency or CI changes.

## Phase 3 — US1: Conversational entry point (P1)

Independent test: localized heading and disabled question area, no submission.

- [ ] T003 [P] [US1] Write frontend/src/features/shell/question-entry.test.tsx covering localized label, explanation, native disabled semantics and absence of form or submit behavior (FR-001–002, SC-002).
- [ ] T004 [US1] Implement frontend/src/features/shell/question-entry.tsx and localized strings in frontend/src/localization/messages.ts for QuestionEntry.locale, QuestionEntry.availability, QuestionEntry.label and QuestionEntry.explanation in [data-model.md](data-model.md); enforce unavailable-only state per [UI contract](contracts/ui.md) (FR-001–002, FR-005–006).
- [ ] T005 [US1] Update frontend/src/features/shell/portfolio-shell.test.tsx and frontend/src/app/[locale]/localized-routes.test.tsx for new localized heading, existing metadata and unique layout landmark; integrate question entry in frontend/src/features/shell/portfolio-shell.tsx (FR-001, FR-005, SC-001).

## Phase 4 — US2: Featured projects (P2)

Independent test: empty collection and synthetic approved linked/unlinked entries.

- [ ] T006 [P] [US2] Write frontend/src/features/projects/project-card.test.tsx and frontend/src/features/projects/featured-projects.test.tsx with synthetic records and empty collection, covering optional links and localized labels (FR-003–004, SC-003).
- [ ] T007 [US2] Implement frontend/src/features/projects/project-card.tsx and frontend/src/features/projects/featured-projects.tsx for FeaturedProject.id, FeaturedProject.title, FeaturedProject.description, FeaturedProject.href, FeaturedSection.locale and FeaturedSection.projects per [data-model.md](data-model.md). Use shared Card and host-neutral React presentation; no fictional destinations or data store (FR-003–006).
- [ ] T008 [US2] Add localized featured heading/empty text in frontend/src/localization/messages.ts; compose section after question area in frontend/src/features/shell/portfolio-shell.tsx with empty approved collection (SC-001, SC-003).

## Phase 5 — US3: Accessible localized home (P2)

Independent test: both locales/themes and responsive viewports without regression.

- [ ] T009 [US3] Add frontend/e2e/chat-first-home.spec.ts for heading order, disabled question area, empty state, lack of submission, 320/768/1440 widths, both locales/themes and no overflow; preserve existing keyboard, reduced-motion and axe checks (FR-005–007, SC-001–004).
- [ ] T010 [US3] Adjust only relevant home presentation in frontend/src/features/shell and frontend/src/features/projects using existing tokens and responsive primitives. Check existing navigation, locale preference and noindex tests (FR-005–009, SC-004–005).

## Phase 6 — Verification and review

- [ ] T011 Run [quickstart.md](quickstart.md) commands where available and all four required CI contexts on the coherent implementation candidate; record coverage, audit, run IDs and screenshots/metrics in specs/004-chat-first-home/verification.md. Never lower gates (FR-008, SC-004–005).
- [ ] T012 Perform visual, keyboard, 200% zoom and touch review where available; record actual findings and remaining manual/owner acceptance in specs/004-chat-first-home/verification.md (FR-007, FR-009).
- [ ] T013 Review scope, documentation and evidence; mark completed tasks only with evidence, update docs/architecture.md only for implemented changes and obtain owner review before merge. No deployment or external assistant compatibility claim.

## Dependencies and execution order

T001–T002 precede implementation. T003 precedes T004–T005; T006 precedes
T007–T008. T003 and T006 can be authored independently; coordinate shared
localization edits. T009 precedes final presentation review in T010.
T011–T013 require all stories. Write tests before corresponding implementation
and run them locally where possible; do not open a knowingly uncompilable
candidate to force a red CI run. Use a draft if local execution is unavailable.

## Traceability

| Requirement | Tasks |
| --- | --- |
| FR-001–002 | T003–T005, T009 |
| FR-003–004 | T006–T009 |
| FR-005–006 | T002, T004–T010 |
| FR-007 | T009–T012 |
| FR-008 | T001, T009–T011, T013 |
| FR-009 | T010, T012 |
| SC-001–005 | T005, T008–T013 |

Deliver a single small application PR after this plan is approved. No
additional framework, AI provider, MCP connection, backend or public project
inventory is part of this increment.
