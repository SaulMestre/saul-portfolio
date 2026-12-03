# Implementation Plan: Integrated Web Assistant

**Status**: Proposed. Approval of this design precedes implementation.
**Specification**: [spec.md](spec.md)

## Architecture

Use the existing ASP.NET Core modular backend and Next.js frontend.
Application owns session orchestration, topic/coverage rules, scope and
outcome policy; Infrastructure implements bounded in-memory storage and a
replaceable model port; Api exposes typed HTTP endpoints. The only initial
knowledge source is the approved project catalog via ProjectQueries.
Derive a bounded factual evidence set from approved localized records,
with stable project identifiers and catalog revision/provenance metadata.
Do not create a second inventory or send private data to a provider.

Use a closed result schema with topic, outcome, candidate answer and
evidence identifiers. Validate identifiers against the provided evidence
and outcome rules; a valid identifier alone does not establish factual
entailment. Use conservative abstention and an explicit grounded evaluation
suite. Restrict initial claims to approved project facts; unsupported
personal or biographical questions return insufficient knowledge.
A deterministic fixture adapter is for tests only, never advertised as AI.

## HTTP and UI

Proposed typed operations: GET /api/chat/availability, POST /api/chat/sessions,
POST /api/chat/sessions/{id}/messages, DELETE /api/chat/sessions/{id}.
Return finalized bounded responses including ordered decision events and
covered topics, with explicit error statuses. Specify concrete request/response
schemas, session access controls, cancellation and reset semantics before code.
Use opaque high-entropy session credentials, server validation and isolated
context; no reusable tokens in localStorage. Browser uses same-origin
Next.js server adapter with bounded requests to the configured backend.
No unrestricted proxy or second business backend. Protect cookie-authenticated
mutations against CSRF if cookies are used. Do not cache session responses.

Reuse the question entry, design tokens and localization. Show real messages,
project references, pending state and an outcome panel. Keep project cards
and external MCP independent. Start with one bounded request per turn;
streaming is an explicitly deferred enhancement.

## Delivery slices

1. **Engine contracts and policies**: implement the application core, session
   boundaries and deterministic tests. No production model or enabled UI.
2. **Provider and API**: choose one maintained provider/model after reviewing
   actual pricing, terms, privacy, structured output and cancellation support.
   Obtain owner approval for costs and credentials, use locked dependencies
   if justified, implement the replaceable adapter and typed endpoints.
   Enforce global daily budget, rate limits and concurrency; disabled by default.
3. **Web conversation**: connect the real API to the existing home, show
   actual events and source references, add accessibility and regression tests.
4. **Controlled preview**: run live evaluation and obtain release approval.
   Do not expose paid public calls merely by merging code.

Each slice gets its own focused PR with passing checks before review.
Keep the existing MCP preview untouched until deployment is separately
approved. No new runtime or database service is assumed.

## Security and verification

Treat all inputs, evidence and output as untrusted. Prevent arbitrary tools
and private data access structurally, rather than relying on prompt wording.
Use bounded session capacity, expiry, cancellation and redacted logs.
A process-local global spend counter is not durable across restarts or replicas;
a durable provider-side hard cap or equivalent verified global control is
required before unrestricted public activation. A controlled preview may use
an owner-approved isolated key/project with a bounded allowance. Review
provider retention and user notice before live calls.

Tests cover approved evidence, unsupported questions, malicious instructions,
malformed responses, two-session isolation, repeat topics, expiry, budgets,
timeouts and cancellation. Maintain existing coverage and CI rules, use
locked Prettier, and document actual live evaluation separately from fixtures.
