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

## Relationships and transitions

- Session -> bounded successful turns + rolling outline -> optional focus; current query + focus -> published evidence; answer citation IDs must be subset of that evidence. Source groups preserve all cited IDs. No source or presentation from withdrawn records.
- Candidate -> resolve published projects -> validated view, or omit. Text answer independently validated; no untrusted frontend interpretation.
- Request: validated -> admitted -> retrieving -> generating (only if needed) -> validating -> completed OR safe failed/cancelled. Stage events emitted only when actual work starts; one successful terminal commit. Other terminal outcomes release lease. Duplicate successful request uses existing idempotency semantics, not a second generation.
- Outline supplements six-turn context beyond that window; explicit recent subject takes precedence; older reference must uniquely resolve or clarify. Outline is a navigation/index aid, never factual evidence, and requires no additional provider call. No new storage or persistent session history. No browser storage of transcript or panel data. Existing project detail on-demand reads revalidate publication.
