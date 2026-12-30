# Implementation Plan: Conversational Intelligence & Experience

**Branch**: `fix/catalog-only-follow-up` | **Date**: 2026-12-29 | **Spec**: [spec.md](spec.md)
**Status**: Original implementation merged in PR #52. The document-driven project-card amendment is owner-approved and in implementation.

## Summary

The merged Feature 012 implementation extends Feature 010 with contextual retrieval, shared project presentation, MCP knowledge tools and progress events. This amendment changes the source for new project cards: owner-reviewed metadata in imported Markdown revisions becomes a published projection shared by the website, chat and MCP, so new projects do not require per-project code changes. See [research](research.md), [data model](data-model.md), [contracts](contracts/), [evaluation](evaluation.md), [quickstart](quickstart.md).

## Technical Context

**Language/Version**: C#/.NET 11; strict TypeScript, Next.js 16, React 19 (existing locked versions).
**Primary Dependencies**: Existing ASP.NET Core, EF Core/Npgsql, Gemini adapters, Zod, MCP SDK and ext-apps, xUnit, Vitest/Testing Library, Playwright; owner-approved YamlDotNet 18.1.2 for strict Markdown frontmatter parsing.
**Storage**: Existing PostgreSQL knowledge revisions and published-only reader; ephemeral bounded conversation state. The additive migration stores validated project metadata per revision, tracks the active project identifier and adds a security-barrier published-project view readable only by the public read role.
**Testing**: Tests first, deterministic fakes, bilingual synthetic benchmark, parser and lifecycle tests, isolated PostgreSQL migration/permission tests, contract/compatibility/security tests, accessible UI tests, optional owner-approved host smoke tests.
**Target Platform**: Current standalone portfolio, same-origin web conversation, standard MCP and MCP Apps.
**Project Type**: Existing modular monolith and feature-oriented frontend.
**Performance Goals**: Preserve default 20s server deadline (configured max 60s); max 1,000 input characters, 4,000 answer characters, max 10 evidence passages / 16,000 evidence characters, six prior turns, default five live conversations, existing rate limits (5/min conversation, 10/min peer, 60/min global). Measure baseline vs candidate provider calls and latency; no new mandatory model call.
**Constraints**: Public approved data only; no raw provider output, visitor text, identifiers, private prompts, credentials or sensitive exceptions in telemetry; no production migration/deployment, new paid service or session persistence. The dependency and additive schema/view changes are approved for implementation, not hosted application.
**Scale/Scope**: ES/EN; project list/detail/technologies; existing process-local session store; MCP host controls its conversation and app container.

## Constitution Check

*GATE: The original implementation was approved and merged after required CI passed. The owner approved this amendment on 2026-12-30 for implementation; hosted database changes and deployment remain separately gated.*

| Principle | Design result |
|---|---|
| I–III | PASS for proposed design: safe English documentation, synthetic data, owner review and traceable test-first tasks. |
| IV–VI | PASS: explicit application ports, two real consumers of shared views, independent adapters, bounded authoritative state. |
| VII–VIII | PASS: typed bounded contracts, validated public evidence, no generated executable UI, no private reasoning; real coarse events only. |
| IX–XI | PASS: publication-only, existing ingress policy, localized accessible fallback, verified safe links. |
| XII–XIV | PASS: mandatory focused tests and coverage, single generation attempt, documented compatibility and rollback, no merge/deploy. |

No exception is requested. Design review is not evidence that implementation or validation has occurred.

## Architecture and Decisions

1. **Shared retrieval**: Extend published query items with existing validated passage/document/revision provenance through lexical and semantic readers. Preserve ranking, bounded retrieval and current-publication restrictions. Introduce a focused application query context with explicit query and optional canonical subject IDs; web context resolver derives a bounded subject from validated prior turns, explicit new topics win, ambiguous references yield clarification. MCP input is explicit and stateless. Maintain an ephemeral rolling outline beyond six turns, at most eight canonical topics with five fixed question facets per topic (overview, technologies, architecture, AI, experience, other; select at most five), supported/unresolved outcomes, and recency. Deterministically update on successful terminal outcomes, using approved topic IDs and allowlisted intent categories; no raw old questions/answers, no generated summary or extra model call. Use recent explicit focus first; if a reference uniquely matches an older topic, re-retrieve current evidence; ambiguous references clarify. Evict least recently updated topic/facet deterministically, clear on reset/expiry. Bound serialized outline to 2 KiB; omit oldest entries if necessary. No extra LLM for query rewriting initially.
2. **Answer and sources**: Current evidence remains separate from history. Validate answer citations against retrieved passages and group by canonical document/revision. Do not copy previous answer text as evidence. Grouping and safe presentation selection occur after scope and grounding gates.
3. **Presentation**: A provider may propose an allowlisted kind and candidate canonical project IDs; backend resolves through published `ProjectQueries`, verifies association with the grounded evidence or explicit approved catalog query, and hydrates bounded DTOs. Invalid candidate is dropped, not a reason to discard a separately valid answer. Use existing project contracts/React cards; extract shared list/detail/technology display only where MCP and chat need it. Adapters inject navigation/detail loaders; no host SDK in shared components. Web panel is conversation-local state, mobile expanded detail is accessible; MCP host owns container. Never override MCP CSP or expose arbitrary URLs.
4. **Transport**: Introduce explicit v2 negotiation on existing POST (opt-in header and Accept for JSON or event stream); legacy absent header preserves byte-compatible v1 shape and behavior. Validate v2 before reservation, authenticate same proxy, and use one send orchestration. Proxy allowlists the fixed headers and streams body without buffering; return JSON fallback via v2 when client selects it, never auto-resend a submitted request. Real progress arises at stage boundaries; emit final validated outcome once; disconnect cancels downstream and releases admission. See HTTP contract for exact semantics.
5. **Reliability**: Maintain one generation request per accepted attempt; classify sanitized upstream 429 vs overload vs configuration/invalid request vs timeout. Do not assume generic 503 means exhausted free quota. Existing outer admission/rate limits apply, manual retry with request-ID semantics and bounded Retry-After. Aggregate safe stage/outcome/duration/token counts if provided; no logs of raw text or payloads. Do not add a paid fallback or increase budgets.
6. **MCP**: Keep list_projects/get_project_details and UI resource stable. Add narrow search/fetch of approved public evidence (Feature 006 deferred capability); no web generation, session IDs or chat proxy access. If embedding unavailable, lexical-only shared retrieval with truthful outcome; no mandatory generation provider for MCP. Provide typed and text fallback.
7. **Evaluation**: Capture baseline using current query-only hybrid retrieval; compare candidate with same deterministic fixtures. Record gate results and limitations. Optional real host/model smoke only with owner approval and no private data. Do not claim real host compatibility from unit tests.
8. **Document-backed projects**: Parse an optional, bounded YAML `project` frontmatter block from Markdown imports. Validate one stable project ID, bilingual title/summary/detail, shared technologies and optional HTTPS link against existing project limits. Reject malformed present metadata with a specific import error; documents without the block and plain-text imports remain ordinary knowledge. Preserve the original content for inert administration review and hashing, but index only the body after the frontmatter.
9. **Published projection**: Store the parsed value with its immutable knowledge revision. A single additive migration adds nullable revision metadata and the active project ID on the document, a uniqueness constraint for active project IDs, and a `security_barrier` view joining only the active published revision. The public read role receives `SELECT` on that view only, as a documented operator step (existing migrations do not grant), never on drafts or base tables. Hosted order is migration, grant, then code; otherwise every project read fails, including the existing portfolio card. Publication atomically updates the active revision and project ID; retraction clears both. No automatic publication.
10. **Shared project queries**: Add a read-only published-project application port and PostgreSQL adapter over the new view. Make `ProjectQueries` asynchronous and have HTTP project routes, MCP project tools and conversation presentation consume the same merged result. Active document-backed entries override matching legacy static IDs; other existing static entries remain a compatibility fallback when the published database is unconfigured. A configured reader failure is surfaced, not silently hidden by static data. New imports never require a source-code catalog entry.

## Project Structure

### Documentation (this feature)

```text
specs/012-conversational-intelligence/
├── spec.md
├── plan.md
├── research.md
├── data-model.md
├── evaluation.md
├── quickstart.md
├── contracts/
│   ├── conversation-http.md
│   ├── presentation.md
│   └── mcp-knowledge.md
├── checklists/requirements.md
├── analysis.md
└── tasks.md
```

### Source Code (repository root; proposed changes)

```text
backend/src/Portfolio.Application/{Conversations,Knowledge,Projects}/
backend/src/Portfolio.Infrastructure/{Knowledge,Ai/Gemini}/
backend/src/Portfolio.Api/{Conversations,Mcp}/
backend/tests/Portfolio.Tests/{Conversations,Ai}/
frontend/src/features/{conversation,projects}/
frontend/src/app/api/conversations/
frontend/src/mcp/
frontend/src/localization/messages.ts
```

**Structure Decision**: Extend existing modules and test locations. Application owns policy and contracts; infrastructure implements ports; API/proxy handle transport; React uses validated contracts. No new service or cross-channel session store.

The amendment adds the Markdown project-frontmatter contract, a published-project read port/adapter, revision metadata persistence, an additive migration and focused parser/database/project-query tests. Existing public project DTOs, routes and MCP tool schemas remain unchanged.

## Delivery, rollout and rollback

- Deliver US1 first (context, evidence, benchmark), then US2 (v2 JSON, shared views), US3 (MCP tools and shared view adapter), US4 (optional streaming/reliability). Independently test each; final integration gates all.
- Readers-first rollout: v2 clients can use v1 fallback if capability is not explicitly advertised; old clients never see extra fields. Keep v1 and existing MCP contracts. Activate no new capabilities or remote setting during design.
- Document-backed project cards appear only after explicit publication; importing a draft does not publish or expose it.
- The amendment's additive migration must be reviewed and verified on isolated PostgreSQL before any hosted migration. The existing static catalog keeps current behavior when the published reader is unconfigured. If a configured published-project read fails, return the standard unavailable error rather than stale success-shaped static data.
- Implementation PR must document consequential architecture decisions, update architecture and API docs to match actual behavior, run all required checks, and obtain owner approval. No automatic merge or deploy. Rollback retains the existing static catalog and reverses the additive migration only through a separately reviewed database rollback.
- If host cannot support shared view, keep textual MCP capability and record limitation. If streaming does not work through ingress, retain v2 JSON and do not claim streaming validated.

## Complexity Tracking

The approved amendment uses one YAML parser dependency and an additive migration/view. No new service or paid provider is proposed. If strict frontmatter validation, publication isolation or read-role access cannot be proved in isolated PostgreSQL, stop and seek owner review rather than silently expanding scope.

## Implementation Record

- **T003/T009, no data change**: `knowledge.published_chunks` already exposes `document_id` and `revision_id` to the published reader, so provenance needed no migration, view or permission change. Only the semantic reader projection was extended.
- **T008, no contract change**: the frontend schema and `ProjectRules` already agree on identifier, text, technology, link and catalog bounds. T005 adds regression coverage.
- **Subjects** are canonical published documents. Documents whose titles share their distinctive words are treated as one subject for focus only; citations are always grouped by document and revision.
- **Clarification** is internal until v2 negotiation (T024). Version 1 clients receive `insufficient_knowledge`, as the HTTP contract specifies.
- **Amendment approval**: on 2026-12-30 the owner approved implementation of the document-backed project-card amendment, including the pinned YamlDotNet dependency, additive migration, public read view and operator grant, after the implementation checklist gate. This approval does not authorize applying a hosted migration, deploying or importing real project content. Existing project-card API and MCP response shapes remain unchanged.
