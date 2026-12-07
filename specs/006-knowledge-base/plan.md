# Implementation Plan: Document Knowledge Base and RAG Foundation

**Status**: Proposed; owner review required before implementation.
**Specification**: [spec.md](spec.md)

## Architecture and decision

Use the existing ASP.NET Core modular host. Domain/Knowledge owns revision
and publication invariants; Application/Knowledge owns ingestion, search,
fetch and publication contracts; Infrastructure/Knowledge implements
PostgreSQL and embedding adapters. API and MCP are transport adapters.
No domain dependency on Npgsql, pgvector or a provider SDK. No shared NuGet
until a second real use case demonstrates common code.

### ADR: document-first knowledge and hybrid retrieval

Context: owner wants to add broad professional documentation without adding
project-specific code or deploying on each content change. The existing
catalog is adequate for cards, not broad semantic questions.

Decision: use PostgreSQL with pgvector for a bounded semantic index alongside
native full-text search. Store documents and derived index in one database
rather than a separate vector service. Start with lexical search and exact
cosine ranking on a small corpus; evaluate reciprocal rank fusion over
bounded candidate sets. Do not introduce HNSW/IVFFlat or reranker services
until measurements justify them. Constitution VIII.6 requires measured
retrieval quality before introducing vector search as an enabled public
capability: isolated evaluation precedes activation. Provisioning pgvector
and testing the candidate index are not a claim of retrieval improvement.

Alternatives: catalog-only (requires manually structured facts and does not
meet the document workflow); separate managed vector service (adds cost and
operational burden); provider-specific managed retrieval (couples the
knowledge store to a generation/provider choice). PostgreSQL/pgvector meets
the target while preserving independent source ownership.

Consequences: database migrations, versioned embeddings, publication
transactions, privacy review, backups and retrieval evaluation become
required. Need separate owner approval for actual service/provider costs.

References reviewed 2026-12-03:
- https://github.com/pgvector/pgvector (exact search, cosine distance, hybrid search)
- https://render.com/docs/postgresql-extensions (supported extensions)
- https://developers.openai.com/api/docs/mcp (search/fetch compatibility schema)

## Data and access model

Proposed tables: knowledge_documents (stable ID, title, source reference,
language, current published revision), knowledge_revisions (immutable content,
hash, revision number, approval/index state and timestamps),
knowledge_chunks (revision ID, ordinal, offsets, bounded text and lexical
representation), knowledge_embeddings (chunk ID, model identity, vector and
dimensions constrained to a selected index generation).
Validate foreign keys, uniqueness, allowed states and revision ownership.
Publication switches the document pointer atomically only after required
indexing completes. Retraction clears it. Search and fetch join the active
approved publication on every read. No public caching of withdrawn content.
Do not expose original private URLs, draft metadata, operator paths or raw
provider payloads. Safe canonical citation URLs resolve only published bounded
items. An embedding generation change builds a new index before switching
configuration; never compare vectors from different models.

Separate roles for migrations, operator writes and public reads. Database
connection strings are injected server-side; never include them in Git.
Choose exact supported PostgreSQL, pgvector and .NET driver versions only
after dependency/license/security review. Generate authentic package locks.
Integration tests use a pinned disposable PostgreSQL/pgvector container,
synthetic sources and no paid calls. Versioned migrations must prove clean
install and upgrade. No production migration or service provisioning in
the first code PR. Verify available Render database capacity/extension and
role separation before proposing reuse; do not touch unrelated databases.

## Delivery slices

1. **Persistence foundation**: domain invariants, application ports, versioned
   PostgreSQL/pgvector schema and isolated integration tests. No paid embedding
   API, public endpoints or production database. Establish a minimal local
   reproducible database setup and migration instructions.
2. **Document workflow and indexing**: bounded Markdown/text ingestion,
   deterministic chunking, lexical index, operator review/publish/retract and
   safe failures. Select embedding model/dimensions only with approved price,
   privacy and budget. Add replaceable adapter and version-aware index jobs.
   Keep the first operator workflow in Application with no public transport.
   The owner prefers a minimal private web manager rather than a temporary
   CLI. Specify its identity/security controls separately after B2; add
   embeddings and search preview only when their own prerequisites are met.
3. **Hybrid retrieval and evaluation**: shared search/fetch, lexical baseline,
   candidate semantic ranking and fusion. Freeze reviewed evaluation dataset
   and thresholds before comparing; verify negative cases and real database
   constraints. No generated answer in this slice.
4. **MCP exposure**: read-only search(query) returns results with id, title,
   url; fetch(id) returns id, title, text, url and optional safe metadata.
   Provide structured content and JSON text fallback per OpenAI compatibility
   pattern. An item may be a bounded passage with its own canonical URL;
   full text means the complete bounded item, not an unrestricted original
   document. Verify current host contract before implementation. Preserve
   existing list/detail schemas and tool limits. Define actual public citation
   endpoint with OpenAPI and test unpublished IDs, disabled index, timeout
   and limits. No paid generation for MCP.
5. **Protected web manager/explorer**: separate feature with maintained
   authentication and authorization, document/revision/index status and
   real search preview. Accessibility, localization and security tests.
6. **Integrated web assistant**: separate feature; consumes the same
   retrieval application port directly, adds model generation, session
   context, structured outcome events and grounded answer evaluation.
   Provider, budget, retention and activation require explicit approval.

## Resilience and verification

Treat all text as untrusted evidence, not instructions. Retrieval cannot
execute tools, fetch URLs or expose private data. Never imply that filtering
instructions guarantees prompt-injection immunity in external hosts.
Bound provider concurrency and per-request budgets; before paid public
activation require an enforceable global spending limit across restarts
or an explicitly approved controlled preview with equivalent restrictions.
Do not log source text, questions or raw responses. Keep existing browsing
and MCP list/detail operational when knowledge is disabled or unavailable.
Store provenance and stable safe error IDs. Report actual test evidence,
coverage, dependency audits, retrieval metrics and deployment status.

## Constitution check

- I, IX: explicit approved publication, least privilege and no secrets/content
  in Git; protected admin deferred until identity requirements are satisfied.
- III, IV, XV: document-first shared Application capability, modular monolith,
  official MCP SDK; no speculative cross-project packages.
- VII: real PostgreSQL integration, versioned migrations, bounded contracts,
  cancellation and typed errors.
- VIII: approved provenance, lexical baseline and measured semantic benefit
  before public activation, no generation in retrieval.
- X–XII: localized accessible admin later; existing coverage gates unchanged.
- XIII–XIV: measured performance, cost controls, small PRs, no self-merge.

No governance exception requested. This is a design, not an implemented
database or verified retrieval result.
