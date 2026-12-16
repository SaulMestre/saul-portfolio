# Feature 010 Verification

Commands run locally on Windows (PostgreSQL harness not run: it applies migrations, which are prohibited).

| Command | Result |
|---|---|
| `dotnet build backend\Portfolio.slnx` | Passed, 0 warnings/errors |
| `dotnet test backend\Portfolio.slnx --filter "FullyQualifiedName!~Persistence&FullyQualifiedName!~AdminKnowledgeList&FullyQualifiedName!~LifecycleIntegration"` | Passed, 234 tests |
| `dotnet test backend\Portfolio.slnx` (unfiltered) | 26 failures, all PostgreSQL-dependent tests (no database available); 236 passed |
| `dotnet format backend\Portfolio.slnx --verify-no-changes --no-restore --include <new/changed C# files>` | Passed |
| Backend coverage (`report_backend_coverage.py`) | Aggregate below 85% only because PostgreSQL-backed Infrastructure code was not exercised; new Ai/Conversations code is covered except 3 lines in `InMemoryConversationSessionStore`. CI with the database harness is authoritative. |
| `python scripts\verify_spec_kit.py` | Passed (2 tests) |
| Frontend `npm run lint`, `npm run typecheck`, `npm run build`, `npm run test:coverage` | Passed; 372 tests, coverage 89.9% statements / 87.01% branches / 94.3% functions / 93.06% lines |
| Playwright `conversation.spec.ts` | 12/12 passed; `chat-first-home` and `accessibility` specs passed |
| Prettier 3.6.2 (locked) on changed frontend files | Passed. Repo-wide `format:check` fails on pre-existing CRLF checkouts. |

Not verified: real provider adapters, production knowledge reader wiring, real ingress peer header, full e2e suite.

## Follow-up candidate (pending CI)

- Corrected admission to bound live sessions, not just concurrent generations; no LRU eviction. Atomic session reservation, reset invalidation and failed/cancelled initial-request cleanup are covered by regression tests (not executed yet).
- Added configurable frequency limits and separate optional published-view reader registration, with synthetic configuration tests; no hosted credentials, database or provider calls.
- Local SDK unavailable in the review environment; no local build or test claim for this candidate. Full locked CI, PostgreSQL integration, formatter and browser verification remain mandatory before approval. Ingress trust, real provider, semantic retrieval and paid activation remain deferred.

## CI follow-up

On the original candidate, frontend and Spec Kit passed; backend compiled and 266 of 267 tests passed. The PostgreSQL lexical ranking regression exposed an all-terms match where partial matching was expected. Use individual normalized terms, rank by matched term count first, then relevance; keep the published-view and locale filters. The secret scanner flagged a prose-only sentence in the original specification commit; rewrite that sentence and use a clean candidate commit based on main. The original branch is retained for audit. No scanner exemptions or test exclusions. Reverification pending.

## Provider and semantic candidate

Gemini generation and embedding adapters, versioned indexing and hybrid retrieval implemented. Synthetic HTTP and PostgreSQL regression tests added; not executed locally. CI, bilingual evaluation, deployment role permissions, existing-document indexing and actual provider configuration remain pending. No remote calls made.
