# Implementation Plan: Web Conversational Assistant

**Branch**: `010-web-conversational-assistant` | **Date**: 2026-12-16 | **Spec**: [spec.md](spec.md)

**Status**: Approved by the owner, including the provider-independence amendment (ILanguageModelProvider / IEmbeddingProvider).

## Summary

Add a feature-local conversational flow to the existing home, backed by typed ASP.NET Core conversation use cases. The application orchestrates bounded ephemeral session state, published-knowledge retrieval, policy outcomes and a replaceable generation port. The production composition remains disabled without an explicitly approved provider configuration; deterministic generation is confined to tests. No database schema, migration, remote secret, deployment or transcript persistence is introduced.

The assistant calls the shared published-knowledge application capability directly. It does not call MCP over HTTP, access persistence from the frontend, or gain tools or write capabilities. The first implementation uses bounded non-streaming responses; streaming is deferred unless a separately reviewed contract can provide a concrete benefit.

## Technical Context

**Language/Version**: C#/.NET 11; TypeScript strict mode, Next.js 16 and React 19.

**Primary Dependencies**: Existing ASP.NET Core, EF Core/Npgsql knowledge adapter, Next.js/React, Vitest, Playwright and xUnit. No new runtime package or provider SDK is approved.

**Storage**: Published evidence remains in the existing knowledge database and is read through the shared published-knowledge port. Conversation state is bounded process memory with expiry only; no transcript persistence or schema changes.

**Testing**: xUnit unit/API tests with fake retrieval and deterministic generation ports; Vitest and React Testing Library for UI; Playwright for localized keyboard and responsive flows. Existing quality gates and 85% coverage floors remain mandatory.

**Target Platform**: Existing ASP.NET Core API and localized public Next.js application.

**Project Type**: Existing web application with a modular ASP.NET Core backend.

**Performance Goals**: Reject invalid input before retrieval or generation; non-streaming requests have a 20-second server timeout; retrieval uses at most 5 evidence items by default, 10 maximum and a 16,000-character aggregate passage budget. Session context contains at most 6 prior turns, 1,000 active sessions and 4,000 answer characters.

**Constraints**: Disabled by default; no real provider, paid calls, deployment, remote configuration or secret manager, migrations, new database schema, persisted transcript, private knowledge, tools or write access. Request size and rate limits must be enforced server-side. The shared proxy credential is injected only through server-side environment configuration and fails closed when absent. No question, transcript, retrieved text, peer/IP address, credential or raw provider payload in logs.

**Scale/Scope**: One web conversation surface, Spanish and English, ephemeral sessions in the current single API process. In-memory sessions are intentionally not a horizontally shared or durable store; process restart or expiry returns a typed recoverable outcome.

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle | Gate | Evidence / constraint |
|---|---|---|
| I. Public by design, private by default | PASS | Synthetic tests only; no prompts, credentials, visitor transcripts or unapproved facts in Git. |
| III. Specification-driven scope | PASS, pending owner approval | This spec, plan and tasks are proposed for one joint owner review. No assistant implementation before approval. |
| IV. Architecture and modularity | PASS | Application owns use cases and ports; Infrastructure owns the provider/retrieval adapters; API composes; frontend uses HTTP only. |
| VII. API/data/integrations | PASS | Typed bounded HTTP contract, Problem Details, cancellation and replaceable adapters. No schema or migration. |
| VIII. Conversational safety | PASS | Only published evidence, typed abstention/outcomes, server-owned ephemeral state, separated untrusted evidence, no tools, redacted telemetry and deterministic evaluation. |
| IX. Security/privacy | PASS | Disabled by default, no transcript persistence, server-side validation, rate/concurrency limits and a dedicated threat model. |
| X–XI. Accessibility/localization/content | PASS | Reuse feature 009 tokens/components; ES/EN, themes, responsive layout, keyboard access and localized states. |
| XII–XIII. Quality/reliability | PASS | Focused tests, unchanged coverage floors, timeout/cancellation and independent catalog/MCP availability. |
| XIV. Workflow | PASS | Small coherent candidate and draft PR after approval; no merge or deployment by the implementing agent. |

No constitution exception is requested. Provider activation, public release and hosted scaling remain separate gates.

## Architecture and Decisions

### Request and outcome flow

1. The browser requests availability and conversation operations only through same-origin Next.js route handlers. Disabled or incomplete provider/proxy-auth configuration performs no question request.
2. The fixed Next.js proxy allowlists status, message and reset routes/methods, validates same-origin requests, bounds bodies, obtains the peer address only from trusted ingress metadata, overwrites browser-supplied authorization and forwarding headers, adds a server-only bearer credential and trusted peer address, forwards only approved headers, and propagates abort signals to the backend.
3. The API rejects missing or invalid proxy credentials, trusts peer metadata only on authenticated proxy requests, validates locale, request ID, session ID and message length, then applies the chat-specific rate/concurrency policy and timeout.
4. The conversation application obtains or validates an opaque session, allows one generation per conversation, and keeps bounded prior turns in ephemeral server memory.
5. A global session admission limit allows at most five live conversations by default, including sessions between messages; the generation gate uses the same limit. When full, return the typed busy outcome and a retry hint; always release the slot on success, failure, timeout or cancellation.
6. It applies the scope/outcome policy, calls shared published-knowledge search for bounded evidence, then passes separately typed instructions, visitor turns and untrusted evidence to the generation port.
7. The application validates the provider result against the structured outcome contract. Unsupported or malformed results become safe abstention or operational failure, never a successful fabricated answer.
8. The API returns a typed non-streaming response with safe source IDs/titles and decision events. The frontend renders text as plain text and exposes only verified safe source links when a canonical route exists.

### Session and resource limits

- The configurable idle timeout is validated between 1 minute and 24 hours, with a default of 20 minutes.
- Assistant answers are limited to 4,000 characters.
- Session IDs are server-generated opaque random identifiers. State is held only in process memory, expires after a configurable idle timeout (default 20 minutes), and is bounded to the configured concurrent conversation limit (default five), without LRU eviction. Reset removes the state; expired or reset IDs return an explicit recoverable session-expired response.
- Retain at most 6 prior conversation turns and the latest idempotent request result. A repeated request ID returns the existing result; concurrent requests for one session are rejected rather than racing state.
- A message is at most 1,000 characters; retrieval is capped at 5 passages by default, 10 maximum and 16,000 passage characters in aggregate.
- Configure at most 5 simultaneous generation conversations by default, with a validated override from 1 to 20. Permit only one generation per conversation. When all global slots are occupied, return `conversation.busy` with `Retry-After: 5`; the UI gives a localized retry-later message. This limit is independent of request-frequency limits.
- Limit message submissions to 5 per conversation per minute, all conversation API requests to 10 per peer/IP per minute, and all conversation API requests to 60 globally per minute. Apply peer/global limits to status, message and reset routes. The Next.js ingress adapter must obtain peer identity only from hosting-platform trusted metadata, strip browser-supplied forwarding headers and send the normalized address only with the authenticated proxy request; the API ignores peer metadata on unauthenticated requests. If trusted peer metadata is not available, status remains unavailable and message submission fails closed. Do not persist or log peer addresses. Test each limit and spoofing boundary independently. No provider cost can be incurred while disabled; any later provider activation needs a separately approved enforceable budget.
- Use a 20-second request timeout and propagate cancellation through retrieval, provider call and session workflow. Do not retry generation automatically.

### Provider and grounding boundary

- Define application-level `ILanguageModelProvider` and `IEmbeddingProvider` ports with project-owned request, result, usage and failure contracts (`Portfolio.Application.Ai`); no SDK, model or exception type crosses the adapter boundary. Adapters throw or return only `AiProviderFailure` kinds (`unavailable`, `timeout`, `rate_limited`, `invalid_request`, `invalid_response`, `misconfigured`); `AiProviderGuard` converts any other exception to `unavailable` without exposing its message.
- Providers are selected by configuration. Infrastructure registers `ILanguageModelProviderFactory` / `IEmbeddingProviderFactory` implementations; `AiProviderSelector` picks the factory whose `ProviderId` matches `Conversation:LanguageModel:Provider` and, independently, `Conversation:Embeddings:Provider`. Model, endpoint, timeout and free-form parameters come from the same configuration sections. No factory is registered in production composition in this feature, so the assistant is unavailable until a later approved adapter is added; deterministic factories exist only in the test assembly.
- Embeddings: `EmbeddingModelDescriptor` (model id, version, dimensions), `EmbeddingCompatibility` (compatible vs reindex-required), `EmbeddingGenerator` (batching by the provider's maximum batch size, dimension/finite-value validation, cancellation). The embedding port is not used by the assistant yet; semantic retrieval will implement `IEvidenceRetriever` using it, replacing `LexicalEvidenceRetriever` without changing `ConversationService`.
- The assistant's availability requires the enabled flag, a valid proxy token and a resolvable language-model provider. A configured but unresolvable embedding provider does not disable the assistant (retrieval is lexical) and is reported only as a reason code.
- A generator receives immutable, separately labeled instruction, visitor-turn and evidence fields, with a fixed maximum context budget. Evidence is delimited and explicitly marked untrusted. It has no tool interface.
- Keep any deterministic provider in test assemblies. Production registration exposes the assistant only when it is explicitly enabled and a complete provider configuration resolves to a registered factory; incomplete or unknown configuration fails closed.
- The server owns allowed scope and outcome classification. Provider outputs are parsed and validated; sources are restricted to evidence IDs supplied for that request.
- Store no conversation, query or answer in persistent storage. Structured logs/metrics contain only outcome code, duration, locale and bounded operational counters; never session IDs or content.

### API and UI

- Add a conversation endpoint group under the API's existing composition root and Problem Details handling. Require a server-to-server bearer credential from the same-origin proxy for every conversation route; validate the API-side `ConversationProxy:SharedToken` configuration and fail closed when it is absent. The POST request contains a message, locale, caller-generated request ID and optional server-issued conversation ID. A reset DELETE removes that ephemeral session.
- Add `GET /api/conversations/status` with only an availability boolean; disabled or incomplete provider, proxy-auth or trusted-peer configuration returns `available: false`. The frontend checks this through its same-origin proxy before enabling question submission.
- Errors use stable safe problem types for invalid input, disabled/unavailable, expired session, rate limit, global busy capacity, timeout and same-session conflict. A full global generation limit returns `conversation.busy` with a retry hint; do not distinguish private or guessed knowledge identifiers.
- Reuse the public home section and existing tokens, messages, components and feature boundaries. Suggested questions remain prompts for the visitor, not canned responses. Keep history in transient UI state only; the server's copy is authoritative for model context.
- Add fixed Next.js route handlers for status, messages and reset under `frontend/src/app/api/conversations/`. Resolve the backend only from server configuration; require server-only `CONVERSATION_PROXY_TOKEN` configuration and return a safe unavailable response if absent. Reject cross-origin requests and unallowlisted methods/paths, bound the request body and forwarded headers, overwrite any browser authorization header with the configured bearer credential, forward only the `Retry-After` response header, and propagate request cancellation. Configure the API's `ConversationProxy:SharedToken` with the same value; neither value is committed or exposed to the browser.
- Use non-streaming responses initially, so cancellation is ordinary HTTP cancellation. No token-by-token live region announcements or streaming reconnection protocol is needed.
- The response exposes only stable published passage IDs, reviewed titles/locales and safe citation URLs where an implemented canonical route exists. It never exposes original source references or internal revision/document identifiers.

## Project Structure

### Documentation (this feature)

```text
specs/010-web-conversational-assistant/
├── spec.md
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   ├── conversation-api.md
│   └── conversation-events.md
├── checklists/
│   └── requirements.md
└── tasks.md
```

### Source Code (repository root)

```text
backend/src/
├── Portfolio.Application/Conversations/   # Policies, outcomes, session and generator ports
├── Portfolio.Infrastructure/Conversations/ # Bounded in-memory session store and provider adapter registration
└── Portfolio.Api/Conversations/             # Typed endpoints, validation and error mapping
backend/tests/Portfolio.Tests/               # Conversation application/API regression tests
frontend/src/features/conversation/          # API schema/client, hook, components and tests
frontend/src/app/api/conversations/           # Same-origin status/message/reset proxy handlers
frontend/src/features/shell/                 # Home composition only
frontend/src/localization/messages.ts        # ES/EN user-facing strings
frontend/e2e/                                # Critical accessible conversation journey
docs/security/chat-threat-model.md           # Trust boundaries, abuse cases and mitigations
```

**Structure Decision**: Extend the existing modular backend and feature-oriented frontend. Do not add a service, shared package, database entity or second state store.

## Verification Plan

- Architecture tests: own-interface use, substitutability, generation/embedding independence, provider-failure translation, no provider SDK in Domain/Application, disabled without operational provider, test providers unresolvable in production composition.
- Unit tests: normalization/validation, session expiry and bounds, concurrency/idempotency, policy outcomes, output/source validation, cancellation and disabled configuration.
- API tests: request/response schema, Problem Details, missing/invalid proxy authentication, peer/conversation/global rate limits, spoofed peer metadata rejection, timeout, reset and no question reaches retrieval/provider when disabled.
- Admission/session tests: configurable global concurrency (default 5), one generation per conversation, busy response, cancellation/failure slot release, configurable idle expiry and recovery after a slot becomes available.
- Proxy tests: same-origin enforcement, fixed backend destination, server-only authentication injection, rejection when the credential or trusted peer metadata is missing, browser authorization/forwarding-header stripping, route/method allowlist, body/header bounds and cancellation propagation.
- Frontend tests: unavailable state and no request by default, submit/follow-up/cancel/retry/reset, safe plain-text rendering, citation display, localization/theme and accessible status behavior.
- Browser tests: keyboard-only flow at mobile/desktop sizes, localized outcomes, cancellation and recovery. No real provider or database.
- Run exact locked frontend formatter before frontend validation, then frontend format check, lint, typecheck, unit/coverage and relevant Playwright checks. Run locked .NET restore state, targeted xUnit tests, then backend build and full required checks when feasible.
- Do not run deployment, hosted database commands, migrations or paid-provider tests. Use synthetic fixtures only. Report any unavailable checks and exact results.

## Complexity Tracking

No constitution violations or additional runtime projects are proposed.
