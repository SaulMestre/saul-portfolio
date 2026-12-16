# Research: Web Conversational Assistant

**Date**: 2026-12-16

## Decision: Reuse the existing backend and feature-oriented frontend

- **Decision**: Implement conversation use cases in `Portfolio.Application`, adapters and ephemeral state in `Portfolio.Infrastructure`, HTTP in `Portfolio.Api`, and UI in `frontend/src/features/conversation/`.
- **Rationale**: The repository architecture already establishes these dependency directions and the home feature already owns the disabled question entry.
- **Alternatives considered**: A separate service or a direct frontend-to-provider integration. Both violate the modular-monolith boundary, expose provider access to the browser or add unnecessary operational dependencies.
- **Evidence**: `docs/architecture.md`; `backend/src/Portfolio.Api/Program.cs`; `frontend/src/features/shell/question-entry.tsx`.

## Decision: Consume shared published retrieval directly

- **Decision**: The assistant calls the knowledge Application contract; it does not call an MCP endpoint over HTTP and does not query persistence directly.
- **Rationale**: Search/fetch and publication filtering have one authoritative implementation shared across public surfaces.
- **Alternatives considered**: Calling MCP over loopback or duplicating SQL in the assistant. Those choices duplicate business rules and bypass application contracts.
- **Evidence**: `specs/006-knowledge-base/plan.md` (shared retrieval and MCP delivery slices); `backend/src/Portfolio.Application/Knowledge/IPublishedKnowledgeReader.cs`; `backend/src/Portfolio.Infrastructure/Knowledge/PostgresPublishedKnowledgeReader.cs`.

## Decision: Keep sessions ephemeral and bounded

- **Decision**: Maintain only bounded process-local session state with idle expiry and no transcript persistence.
- **Rationale**: This supports contextual follow-ups while honoring the constitution's no-transcript default and the explicit no-schema constraint. Process restart, expiry or capacity eviction returns a recoverable session-expired outcome.
- **Alternatives considered**: Database persistence (requires schema and retention review); browser-owned history as authoritative context (allows untrusted client history to bypass server policy); encrypted client tokens (still expose transcript data to the browser and complicate rotation).
- **Evidence**: `.specify/memory/constitution.md` VIII.11; `specs/010-web-conversational-assistant/spec.md` FR-004 and FR-008.

## Decision: Do not add a real generation provider in this feature

- **Decision**: Define a provider-neutral application port and keep the production assistant disabled unless a real provider is separately approved and completely configured. Use deterministic providers only in tests.
- **Rationale**: The product brief lists provider choice, cost and privacy as open decisions; repository rules prohibit unapproved paid calls and fabricated public answers.
- **Alternatives considered**: Selecting a vendor or exposing a canned/test provider publicly. Neither is authorized or safe.
- **Evidence**: `docs/product-brief.md` open decisions; `specs/006-knowledge-base/plan.md` integrated assistant slice; `.specify/memory/constitution.md` VIII and XIII.

## Decision: Start with bounded non-streaming responses

- **Decision**: Use one bounded request/response and ordinary HTTP cancellation for the initial implementation. Defer streaming.
- **Rationale**: Streaming would add sequence, reconnection, partial-answer, cancellation and event-fidelity contracts without a selected provider or approved public activation.
- **Alternatives considered**: Server-sent events in the first version. This adds complexity and live-region concerns without a verified user benefit.
- **Evidence**: `.specify/memory/constitution.md` VII.9; `specs/010-web-conversational-assistant/spec.md` FR-010.

## Decision: Apply separate peer, conversation and global chat budgets

- **Decision**: Limit message submissions to 5 per conversation per minute, all conversation API requests to 10 per peer/IP per minute, and all conversation API requests to 60 globally per minute, in addition to the bounded generation concurrency limit. Obtain peer identity only from trusted ingress metadata, strip browser-supplied forwarding headers, keep counters ephemeral, do not log peer addresses, and fail closed if trusted peer metadata is unavailable.
- **Rationale**: Current public-read limits (60 per peer and 600 global per minute) are appropriate for reads but too permissive for potentially billable generation.
- **Alternatives considered**: Reusing the existing public-read budget. It does not address generation cost or concurrency.
- **Evidence**: `backend/src/Portfolio.Api/Security/PublicReadSecurity.cs`.

## Decision: Authenticate the same-origin proxy to the API

- **Decision**: Require a server-to-server bearer token on every conversation API route. The Next.js proxy reads `CONVERSATION_PROXY_TOKEN` from server-only environment configuration and overwrites browser-supplied authorization; the API validates the matching `ConversationProxy:SharedToken` setting and rejects missing or invalid credentials. Missing configuration fails closed.
- **Rationale**: A same-origin browser proxy alone does not prevent callers from reaching a separately exposed API origin. The repository has no existing server-to-server identity mechanism for public routes, so this boundary must be explicit and independently tested.
- **Alternatives considered**: Relying on CORS, host validation or an unguessable API URL. These do not authenticate a direct API caller. A platform workload identity would require deployment/platform decisions outside this proposal.
- **Evidence**: `specs/010-web-conversational-assistant/spec.md` FR-015 and SC-010; `.specify/memory/constitution.md` IX.

## Decision: Bound process-local session capacity and output

- **Decision**: Cap the process-local session store at 1,000 sessions, retain at most six prior turns, limit assistant answers to 4,000 characters, and reject new sessions safely when every slot is active.
- **Rationale**: Explicit bounds keep ephemeral state predictable without relying on a database, while the error state remains honest if the one-process capacity is exhausted.
- **Alternatives considered**: Unbounded memory or silent eviction of active sessions. Both can cause resource exhaustion or unexpected loss of an in-progress conversation.
- **Evidence**: `.specify/memory/constitution.md` VII.5 and VIII.8; `specs/010-web-conversational-assistant/data-model.md`.

## Decision: Enforce configurable generation admission and idle expiry

- **Decision**: Permit at most five simultaneous generation conversations globally by default, configurable from 1 to 20; allow one generation per conversation; use a configurable session idle timeout with a 20-minute default and a 1-minute to 24-hour validation range. Return a busy response with retry guidance when the global slots are full, and release each slot on every terminal path.
- **Rationale**: This provides a concrete resource/cost ceiling, prevents same-session races and frees abandoned session state without persistence.
- **Alternatives considered**: Unbounded generation concurrency, concurrent generations within one session or a fixed non-configurable expiry. These either weaken safety or prevent reasonable operations tuning.
- **Evidence**: Owner's approval of feature 010 concurrency and expiry decisions (current session); `.specify/memory/constitution.md` VII.5 and VIII.8.

## Decision: Use a fixed same-origin Next.js proxy

- **Decision**: Expose only status, message and reset operations through fixed Next.js route handlers and forward them to the configured backend origin with a strict method/path allowlist and cancellation propagation.
- **Rationale**: The browser must not receive the backend origin or credentials, and the repository already keeps frontend/backend runtimes separate.
- **Alternatives considered**: Direct browser-to-backend calls or an arbitrary reverse proxy. Direct calls require broad CORS and expose the backend origin; an arbitrary proxy creates SSRF and method/header forwarding risks.
- **Evidence**: `docs/architecture.md`; `specs/008-admin-release-hardening/contracts/admin-hardening.md`; `frontend/src/app/api/` route conventions.

## Decision: No database or remote operations

- **Decision**: Tests use fake retrieval, synthetic evidence and deterministic generation. No migrations, hosted database access, remote configuration or deployment.
- **Rationale**: These are explicit owner constraints; tests need not access external infrastructure.
- **Alternatives considered**: Running against hosted or disposable migration-backed databases. Both are unnecessary for this feature's conversation workflow and prohibited for this work.
