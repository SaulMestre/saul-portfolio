# Tasks: Integrated Web Assistant

**Prerequisite**: Owner approves specification and plan. All technical files
are English, UI Spanish/English. Tests precede each implementation slice.

## PR A — Engine contracts and policies

- [ ] T001 Define typed conversation requests, outcomes, evidence identifiers,
  event types, topic coverage semantics and session/expiry policy in
  Application/Chat and Domain as appropriate; add contract tests.
- [ ] T002 Implement bounded session isolation and published-project evidence
  retrieval using ProjectQueries; test expiry, reset, concurrency and provenance.
- [ ] T003 Add replaceable model port and validate candidate outcomes,
  evidence references, scope and coverage; deterministic tests for both
  languages, unsupported facts, injection and malformed results.
- [ ] T004 Run regression and coverage gates; review this disabled engine
  candidate without a paid dependency or public chat endpoint.

## PR B — Provider and HTTP API

- [ ] T005 Research and approve exact model/provider, privacy, spend cap,
  token budget and credentials; document pricing and configuration.
- [ ] T006 Test and implement bounded adapter, cancellation, failure mapping,
  rate limits, concurrency and spend reservations; no live calls in unit tests.
- [ ] T007 Publish typed availability/session/message/reset endpoints and
  verified OpenAPI; test session access, CSRF as applicable, no caching,
  invalid input and disabled configuration.
- [ ] T008 Verify deployment packaging and CI without enabling paid calls.

## PR C — Web conversation

- [ ] T009 Test and implement the localized home conversation and same-origin
  server adapter; preserve disabled/unavailable behavior, project browsing
  and external MCP.
- [ ] T010 Display validated sources, actual ordered decision events and
  covered topics; test reset, retry behavior, keyboard, themes and narrow widths.
- [ ] T011 Run exact formatter, coverage, browser, accessibility and performance
  checks; record evidence.

## PR D — Controlled preview (separate deployment approval)

- [ ] T012 Run bounded real-provider evaluation for supported, insufficient,
  restricted, out-of-scope, bilingual, contextual and injection cases.
- [ ] T013 Verify actual deployed chat and privacy/cost controls; record
  owner acceptance and limitations. Public activation remains a separate decision.

## Traceability

FR-001–004: T001–T007,T012; FR-005: T001,T003,T010;
FR-006: T007,T009–T011; FR-007: T002,T005–T008,T012–T013;
FR-008: T001–T013. SC-001–003: T002–T003,T007,T009–T012;
SC-004: T004,T008,T011; SC-005: T005,T012–T013.
