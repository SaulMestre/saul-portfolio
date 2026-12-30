# Pre-implementation Consistency Review

Design-only review of specification, plan, contracts and tasks against repository constitution. No implementation or application tests executed. Owner approval outstanding.

| Requirements | Task coverage | Acceptance |
|---|---|---|
| FR-001–002 | T004, T006–007, T010–014, T031 | US1, SC-001–002 |
| FR-003 | T003–006, T010, T015, T021, T027 | US1/US2, SC-002–003 |
| FR-004–006 | T005, T008, T017–028, T030 | US2, SC-003/005 |
| FR-007–008 | T004, T006–008, T029–034, T048, T052 | US3, SC-003/005 |
| FR-009–010 | T023, T035–047, T052 | US4, SC-004/005 |
| FR-011 | T003, T011, T014, T029, T032, T036–039, T042–045, T051 | US1/US3/US4, SC-002/004 |
| FR-012 | T002, T012, T016, T050 | SC-001–002 |
| FR-013 | T018–021, T024–028, T030, T033, T038, T041, T044, T046, T048–052 | SC-003/005 |

Resolution of potential conflicts: v1 wire compatibility is explicit negotiation, not a silently extended strict decoder. MCP host generation is independent; only shared retrieval/presentation reused. The six-turn window is supplemented by a bounded deterministic rolling outline, not another model call or historical factual evidence. Progress does not expose unvalidated tokens or reasoning; manual retry retains prior no-auto-retry policy. Duplicate citations use document/revision IDs, not titles. No schema or permission change assumed; T003 is a blocking review gate. No production config, migration, paid calls or host claims. Tests precede implementation per constitution. Targets are proposed and unmeasured.

Remaining gates: owner approves design, confirms benchmark expectations, implementation and actual checks, compatible host/ingress validation only if explicitly authorized. All implementation tasks are unchecked. No constitution exception requested.

## Implementation review (2026-12-29)

An independent review of the implementation reported six defects. All were reproduced or confirmed in code and fixed with regression tests:

| Severity | Finding | Resolution |
|---|---|---|
| High | Questions about the owner stayed attached to the last project | A pronoun is a reference only when the question offers no antecedent of its own |
| High | Some first questions asked for clarification instead of searching | Broad questions are searched as written |
| Medium | "Professional" counted as the name of the catalog project | Generic words never identify a subject, and a leading title word alone is not enough in broad questions |
| Medium | A slow embedding discarded lexical results in MCP searches | The embedding wait is limited to three seconds on that path |
| Medium | A provider 408 or 504 changed the version 1 status | The original outcome is kept; only the version 2 category changes |
| Medium | The detail panel lost keyboard focus on retry or when switching project | Every explicit opening moves focus to the panel |

| Area | Result |
|---|---|
| Security and privacy | No secrets or real conversations. Published data only. No provider text in responses or logs. Threat model updated. |
| Compatibility | Without the version header, shape, statuses and waits are covered by tests. Existing MCP tools are unchanged. |
| Accessibility and localization | Keyboard, focus and automated scans at two widths; all new copy in Spanish and English. No manual screen reader review was done. |
| Limits | One generation attempt per request; existing evidence, rate and time limits unchanged. |
| Rollback | Revert the feature commits. No migration, dependency or required setting was added. |

Post-merge status (2026-12-29): T009 and T049 are satisfied by the successful required CI run on PR #52 and its merge commit; T053 is satisfied by the green checks and owner merge. T052 remains open: no external MCP client, real model or deployed ingress smoke test was run.
