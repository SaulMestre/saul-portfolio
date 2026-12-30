# Phase 1 Data Model

Logical application contracts; not database tables or implementation code. Existing storage/ports remain authoritative.

| Entity | Fields / invariant | Owner / lifecycle |
|---|---|---|
| ContextualQuery | locale, normalized current query, optional bounded canonical subject IDs; max 1,000 characters for visitor input and at most 2 subject IDs; explicit topic overrides implicit focus | Application; derived per request, never persisted |
| ConversationFocus | validated subject IDs from successful grounded turns, at most six prior turns; ambiguous focus does not become a fact | Existing ephemeral conversation session; reset/expiry clears |
| RollingConversationOutline | up to eight canonical topic IDs, up to five allowlisted question facets/topic (overview, technologies, architecture, AI, experience, other), safe supported/unresolved outcome, relative recency; max 2 KiB serialized; no raw text or facts | Existing ephemeral session; update only on committed terminal outcomes; deterministic least-recent eviction, reset/expiry clears |
| PublishedEvidence | passage ID, document ID, revision ID, locale, title, bounded passage text; actual published reader provenance only | Published knowledge reader; rechecked per retrieval |
| SourceGroup | stable document/revision key, title, locale, approved optional URL, distinct passage IDs; no raw passage text in diagnostics | Application; derived from validated cited current evidence |
| PresentationCandidate | allowlisted kind, bounded canonical project IDs only; untrusted until resolved | Application; discard invalid or non-associated IDs |
| PresentationView | version 1, typed project list/detail/technologies; canonical catalog payload validated against approved contracts | Application via ProjectQueries; UI holds transient selection only |
| ConversationProgress | stage enum, sequence; terminal typed result or safe failure; no user or model text except validated terminal answer | HTTP adapter; lifetime of request only |
| SafeProviderFailure | category, stage, allowlisted numeric status if available, bounded retry-after seconds if known | API/transport diagnostics; no raw payload, exception or visitor identifiers |
| EvaluationCase | synthetic ID, locale, prior turns, expected focus, expected passage IDs/outcome, negative-case flag | Test fixtures only; no real visitor or unpublished facts |
| ProjectMetadata | stable project ID, bilingual localized title/summary/detail, 1–12 shared technology names, optional HTTPS href; validated against the existing project and frontend contract limits | Parsed from an optional Markdown `project` frontmatter block at import; immutable with its knowledge revision |
| KnowledgeRevision | original imported content, raw-content hash, optional validated ProjectMetadata, locale and source metadata; imported revision remains a draft until explicit publication | Knowledge admin store; immutable once created |
| PublishedProject | canonical card fields resolved from the active published revision of a knowledge document; IDs unique among active document-backed projects | Read-only application projection; available only through the restricted `knowledge.published_projects` view |

## Relationships and transitions

- Session -> bounded successful turns + rolling outline -> optional focus; current query + focus -> published evidence; answer citation IDs must be subset of that evidence. Source groups preserve all cited IDs. No source or presentation from withdrawn records.
- Candidate -> resolve published projects -> validated view, or omit. Text answer independently validated; no untrusted frontend interpretation.
- Request: validated -> admitted -> retrieving -> generating (only if needed) -> validating -> completed OR safe failed/cancelled. Stage events emitted only when actual work starts; one successful terminal commit. Other terminal outcomes release lease. Duplicate successful request uses existing idempotency semantics, not a second generation.
- Outline supplements six-turn context beyond that window; explicit recent subject takes precedence; older reference must uniquely resolve or clarify. Outline is a navigation/index aid, never factual evidence, and requires no additional provider call. No new storage or persistent session history. No browser storage of transcript or panel data. Existing project detail on-demand reads revalidate publication.
- Import parses metadata before persisting a draft. Missing `project` frontmatter is valid for normal Markdown and text knowledge; malformed or invalid present project metadata rejects the import without creating a revision. The raw Markdown remains available to administrators, while indexing and retrieval use only the Markdown body. Chunk offsets stay relative to the original content (UTF-16), and index validation requires full coverage from the start of the body.
- `PublishedProject` also carries its source document ID, used only server-side to associate cited evidence with a card; it is never part of a public DTO.
- A knowledge document has at most one project ID. The active project projection is the metadata of its active published revision; publication switches revision and project ID atomically, and retraction removes the projection. A uniqueness constraint prevents two active documents from publishing the same project ID. Draft and retracted metadata never enters the public view.
- The legacy static catalog remains a compatibility seed. A published document with a matching ID takes precedence; remaining seed entries are retained. The query result is shared by HTTP, MCP and conversation presentation, and a configured reader error is not converted into a stale static success.
