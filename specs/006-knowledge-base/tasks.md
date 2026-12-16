# Tasks: Document Knowledge Base and RAG Foundation

**Prerequisite**: Owner approves specification and plan. Engineering artifacts
in English; UI Spanish/English. Each slice has a focused PR and real checks.

The owner approved this specification and plan on 2026-12-16. Work is limited
to local code/tests and synthetic fixtures; no hosted database, migration,
Render interaction, remote provider or deployment is authorized.

## PR A — Persistence foundation

Split into A1 (SQL migrations and isolated database checks) and A2 (.NET
invariants, ports, adapter and authentic dependency locks) for focused review.
A1 merged in PR #24; SQL checks passed in run 47142273468 on PostgreSQL 17.
A2 targets PostgreSQL 18 to match the proposed shared Render instance. The
Npgsql 10.0.4 dependency locks were generated and restored in run 47150393176.
A2 merged in PR #25 after all four checks passed (engineering run 47162668480,
secret scanning 47162668382): 48 tests, 91.90% backend lines, real PostgreSQL 18
and pgvector 0.8.7. No production connection or schema changes have been made.

- [x] T001 Confirm current source layout, exact supported database/driver/vector
  versions and license/advisory status; document rationale and generate locks.
- [x] T002 Write deterministic publication/revision invariant tests and implement
  Domain/Knowledge and narrow Application persistence contracts.
- [x] T003 Add versioned PostgreSQL schema/migrations and isolated pinned
  PostgreSQL/pgvector integration tests for constraints, revision ownership,
  atomic publication and public-read filtering; no production DB.
- [x] T004 Implement minimal infrastructure adapter and local setup; test clean
  install, re-run behavior, failures, cancellation, retraction, role separation
  and existing API/MCP regression. Verify all required CI before review.

## PR B — Document ingestion and indexing

B1: T005 import, deterministic splitting and lexical storage; B2: controlled
operator application workflow; B3: embeddings. B1 merged in PR #26; EF migration
and preview release checks followed in PRs #27–29. The owner prefers a single
private web manager over a temporary CLI. B2 stays transport-independent.
B2 merged in PR #30 after engineering run 47803960298 and secret scanning
47803960296 passed on its head: 73 tests, 93.72% backend lines.

- [x] T005 Implement/test bounded UTF-8 text/Markdown import, revision hashes,
  deterministic chunks and lexical search index.
- [x] T006 Implement/test internal operator use cases for review, index,
  publication, reindex and retract; distinguish failures from success. No
  unauthenticated transport; private web management is separately specified.
- [ ] T007 Review multilingual embedding model/provider, dimensions, cost,
  privacy and limits with owner; implement versioned embedding adapter/index
  generation using deterministic fixtures and no paid CI calls.

## PR C — Retrieval and evaluation

- [x] T008 Implement/test shared bounded lexical search and fetch over the
  restricted published view, with normalized queries, hard result/context
  limits, cancellation, safe public projections and publication-isolation
  tests. Unit tests passed; the PostgreSQL integration test is added but was
  not run because its harness applies migrations.
- [ ] T009 Establish an owner-reviewed evaluation dataset and thresholds before
  testing; compare the lexical baseline with exact-vector/hybrid retrieval and
  record quality, latency, no-answer cases and operational costs. Blocked
  pending evaluation and model confirmation. The Gemini adapter, versioned indexing, and exact-vector/hybrid retrieval are implemented in the follow-up candidate; CI and owner-reviewed evaluation are pending.
- [x] T010 Keep semantic retrieval disabled until recorded evaluation benefit
  and separate owner approval; the implemented shared capability uses lexical
  retrieval by default; hybrid mode is opt-in.

## PR D — MCP integration

- [ ] T011 Test and implement read-only search/fetch tools with canonical public
  source item URLs, structured/text compatibility and typed HTTP contract
  where exposed; preserve existing tools, security and UI fallback.
- [ ] T012 Run full locked CI and real protocol/negative tests. After separate
  owner approval, deploy to preview and test ChatGPT. Claude deferred.

## Separate features

The owner prefers to specify the minimal protected manager after B2, before
adding embeddings. Search preview follows retrieval; no public admin routes.

- [ ] T013 Specify protected web manager/explorer with identity and security
  requirements, then implement through a separate approved feature. The
  manager is specified in [feature 007](../007-admin-knowledge-manager/spec.md);
  the search explorer follows retrieval.
- [x] T014 Specify integrated web assistant over shared retrieval; provider,
  context, outcome events, privacy and spending controls. No generation here.
  Implementation follows [feature 010](../010-web-conversational-assistant/spec.md).
- [ ] T015 Plan migration of structured catalog to reviewed projections with
  stable identifiers and parity; no duplicate manually maintained facts.

## Traceability

FR-001–004: T001–T010; FR-005: T001,T004,T007–T012;
FR-006: T008,T011–T012; FR-007: T002–T006,T013;
FR-008: T004,T011–T012,T015; FR-009: T001–T012.
SC-001: T002–T006; SC-002: T003,T007–T010;
SC-003: T011–T012; SC-004: all implementation slices.
