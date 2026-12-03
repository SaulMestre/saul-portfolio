# Feature Specification: Document Knowledge Base and RAG Foundation

**Feature branch**: `006-knowledge-base`
**Created**: 2026-12-03
**Status**: Proposed; owner review required.

## Goal

Maintain professional knowledge as reviewed documents rather than code changes
per project. Retrieve approved evidence through a shared application capability
for the existing MCP server and future web assistant. ChatGPT supplies its own
answer generation; the retrieval engine does not call a generative model.

## User scenarios

### US1 — Maintain knowledge without application releases (P1)

The owner can import a Markdown or plain-text document, review a revision,
index it and explicitly publish it without rebuilding the application. A
document may cover several projects or topics. Editing creates a draft revision
and leaves the last published revision unchanged until a successful atomic
publication. Retraction immediately removes that document from future public
search and fetch. Retained copies in external assistant conversations cannot
be recalled. Original source, revision, language and approval time are tracked.

### US2 — Retrieve relevant evidence (P1)

A caller submits a Spanish or English question. The shared retrieval service
returns bounded, ranked, attributable published passages using lexical and
semantic retrieval, or explicitly reports empty/unavailable results. No
generative answer is required. Search can find paraphrases and exact technical
names. Drafts, retired revisions and private documents cannot be retrieved by
guessing identifiers or manipulating search filters.

### US3 — Query through external assistants (P1)

The existing MCP list/detail tools continue to work. New read-only search/fetch
tools delegate to the same retrieval contract and return stable source IDs,
titles and safe citation URLs, with useful text fallback. The host chooses
tools and writes the answer. The current ChatGPT preview is independently
retested; Claude remains deferred. No embedded search UI is required initially.

### US4 — Inspect the index (P2)

The authenticated owner can see document/revision status, index failures,
and preview ranked passages. The first operational workflow may use a
local authenticated operator command with separate database credentials;
a protected document manager and search explorer follow in a separate
frontend slice. No public admin write route.

## Functional requirements

- FR-001: Store normalized source documents, immutable revisions, language,
  provenance, content hash, approval and publication state in PostgreSQL.
  Document uploads are data, never Git commits. Knowledge is authoritative;
  embeddings and future structured project cards are derived projections.
- FR-002: Use pgvector as the candidate semantic index and PostgreSQL full-text
  search for lexical retrieval. Establish a lexical baseline and measure
  hybrid retrieval on reviewed bilingual and exact-term cases before enabling
  semantic retrieval publicly. Record quality, latency and cost; if semantic
  retrieval provides no benefit, retain the simpler baseline and revise the
  activation decision.
- FR-003: Chunk text by headings/paragraphs with deterministic bounded
  splitting, stable revision-specific identifiers, order, and offsets. Record
  embedding provider/model/version/dimensions; never mix incompatible spaces.
  Reindexing is repeatable and cannot expose partial or unapproved revisions.
- FR-004: Public retrieval and fetch must enforce publication at query time,
  not trust stale vectors, model instructions or client-provided permissions.
  Separate public read and operator write privileges. Drafts must not be sent
  to an external embedding service without explicit authorization; only
  approved-for-indexing content is eligible. No private repository crawling.
- FR-005: Use replaceable embedding and storage ports. Enforce request,
  document, query, result, concurrency, timeout and spend limits; disable
  paid operations without valid approved configuration. No raw content or
  queries in operational logs; no visitor transcript storage.
- FR-006: Provide consistent typed search and fetch use cases, with bounded
  source items and stable public citation URLs. Use the same application
  contracts in MCP and future web retrieval; no HTTP loopback to MCP.
  Unknown/unpublished IDs produce indistinguishable not-found responses.
- FR-007: Support a safe operator workflow for import, review, index,
  publish, reindex and retract. Preserve old published revision on indexing
  failure. A frontend manager requires maintained authentication, MFA or
  reviewed equivalent, authorization and CSRF controls before exposure.
- FR-008: Preserve the existing catalog, HTTP API, MCP Apps and web shell.
  Do not maintain a second manual project inventory long term; later migrate
  structured views to reviewed document metadata/projections, with parity
  verification. This feature does not replace the current catalog prematurely.
- FR-009: Test against actual isolated PostgreSQL with the target pgvector
  version, migrations, constraints, publication isolation, retrieval quality,
  cancellation, limits, failure, and MCP/HTTP parity when exposed. All existing
  coverage and required checks remain binding.

## Initial scope and proposed limits

UTF-8 Markdown and plain text only, up to 256 KiB per document; bounded
document count and index jobs; chunks target 300–500 tokens with bounded
overlap and hard provider input limits. Query at most 1,000 characters, top
5 results (hard maximum 10), bounded fetch passage text and stable safe
references. Exact token budgets, database limits and model/dimensions are
confirmed in the implementation plan before adding an embedding adapter.
No PDF parsing, autonomous repository ingestion, OCR, raw HTML or remote URL
fetching initially. No real private content in fixtures.

## Success criteria

- SC-001: Import, update, reindex, publish and retract a synthetic or explicitly
  approved source without a code release; failed revision leaves old
  publication intact and direct guessed IDs never expose drafts.
- SC-002: Actual PostgreSQL/pgvector tests demonstrate safe indexed retrieval.
  Compare lexical and hybrid retrieval with at least 30 reviewed queries
  spanning both languages, paraphrases, exact identifiers and no-answer cases.
  Report Recall@5, MRR@5, empty-result behavior and latency. Prefer hybrid only
  with measurable benefit and no publication leak; set precise acceptance
  thresholds with the evaluation dataset before measuring.
- SC-003: Existing two MCP tools remain compatible. New search/fetch return
  bounded approved source results and verify actual ChatGPT calls after
  separate deployment approval.
- SC-004: All required CI and existing tests pass; no costs or secrets
  introduced without separate approval.

## Non-goals

No custom MCP NuGet, new runtime microservice, chat generation, public admin
access, directory submission, external host compatibility claim, automatic
private GitHub ingestion or new project publication without approval.
