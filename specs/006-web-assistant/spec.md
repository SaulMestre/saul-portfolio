# Feature Specification: Integrated Web Assistant

**Feature branch**: `006-web-assistant`
**Created**: 2026-12-03
**Status**: Proposed; owner review required.

## Goal

Enable the existing Ask me / Pregúntame entry point to answer professional
portfolio questions in Spanish and English using approved public content.
The visitor can use the web assistant without installing an external app.
The existing web project browsing and ChatGPT MCP connection stay independent.

## User Scenarios & Testing

### US1 — Ask a grounded question (P1)

Given the assistant is enabled and a published project exists, when a visitor
asks what it does or which technologies it uses, the assistant returns an
answer supported by the same approved project details used by HTTP and MCP.
A visible source reference identifies the supporting project. If the knowledge
does not support the requested fact, the assistant says so.

### US2 — Continue a conversation (P1)

Given a successful first question, when the visitor asks a contextual follow-up,
the server uses only that visitor's bounded session context and the approved
knowledge. Starting a new conversation clears the context. Reloading or expiry
does not silently recover private transcripts. Two concurrent visitors never
share history or topic state.

### US3 — Understand the result (P1)

The UI displays actual engine events: topic, scope, knowledge availability
and final outcome. A topic is covered only when a supported answer has been
accepted by the server, not merely mentioned. Repeated answers do not duplicate
covered topics. No hidden reasoning, internal instructions or raw model output
is exposed. Unsupported, restricted, out-of-scope and operational failure
outcomes are distinguishable.

### US4 — Safe failure and availability (P1)

Invalid input, malicious instructions, expired sessions, timeouts, disabled
configuration, exhausted budgets and provider errors produce bounded, truthful
localized responses or an unavailable state. Normal project browsing and MCP
remain functional. No visitor account is required.

## Functional requirements

- FR-001: Reuse the published project queries and catalog. Only explicitly
  approved public facts and their provenance can support an answer. Missing
  biography, employment history, metrics, links or unpublished projects must
  not be invented.
- FR-002: A replaceable server-side model adapter produces typed candidate
  results. The application validates scope, citations and outcome before
  returning a response. The model cannot invoke arbitrary tools, browse,
  access private repositories or change state.
- FR-003: Maintain server-owned, isolated, expiring conversational context.
  No transcript persistence, analytics or visitor accounts. Limit memory and
  remove expired sessions. A restart may clear sessions; disclose this.
- FR-004: Distinguish supported, insufficient_knowledge, out_of_scope,
  restricted and operational_failure. An unknown or malformed provider result
  must not be presented as a verified answer.
- FR-005: Provide actual structured decision events, in order, and a covered
  topics panel derived from accepted answers. No fabricated progress or
  chain of thought. This first increment may return events with the final
  response; token streaming and live incremental events are deferred.
- FR-006: Enable the existing question entry only when the server reports
  availability. Provide accessible input, submit, pending, cancellation,
  error, reset and conversation states in both locales. Render plain text
  and validated project references, not untrusted HTML.
- FR-007: Enforce input/context, request, session, concurrency, time and spend
  limits before paid calls. Credentials remain backend-only. Log redacted
  operational metadata rather than questions or responses. Default disabled;
  live calls require owner-approved provider, model, privacy and spending
  settings.
- FR-008: Verify typed HTTP contracts, deterministic provider fixtures,
  multilingual grounding, unknown facts, scope, injection, session isolation,
  event fidelity, cancellation, cost limits and existing regression gates.
  Controlled live provider evaluation precedes public activation.

## Proposed limits for the first preview

Maximum 1,000 characters per question, 8 submitted questions per session,
30 minutes idle expiry, one in-flight request per session, a 20-second
request deadline and explicit bounded input/output token budgets. The plan
must also enforce a global session capacity, rate limits and conservative
cost reservations before each call. Provider pricing and daily spending
ceiling require separate owner approval; absence of valid settings disables
paid calls. No automatic retry of paid requests.

## Success criteria

- SC-001: Both locales answer the approved portfolio examples with valid
  project references, and abstain on missing or out-of-scope facts.
- SC-002: Follow-up and reset work; concurrency and session isolation tests
  pass. Limits, cancellation and provider failure are observable.
- SC-003: Every displayed decision event and covered topic can be traced
  to a validated engine outcome; no hidden reasoning is rendered.
- SC-004: Existing HTTP/MCP behavior and quality gates are preserved.
- SC-005: The owner can test a real provider-backed answer in a controlled
  preview after approving the provider, costs and data policy.

## Non-goals

No new project publication, CV, timeline, admin interface, persistent database,
vector search, fine-tuning, general web assistant, model-generated HTML,
public rollout or additional external-host verification. No secret or paid
provider setup in this design PR.
