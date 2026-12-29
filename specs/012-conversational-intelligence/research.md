# Phase 0 Research

Reviewed main at `715fa5ab0fffd43948b0c921d08eaa65aa02d3d0`, Features 006, 010, 011, constitution, architecture and current application/frontend seams. Findings are repository observations, not live performance measurements.

| Decision | Evidence and rationale | Alternatives rejected |
|---|---|---|
| Context before retrieval | ConversationService currently retrieves using only the normalized current message; prior turns reach generation later. HybridEvidenceRetriever already combines lexical and semantic rank. Resolve bounded references before shared retrieval, validating against current publication. | Full transcript queries dilute ranking; a mandatory model rewrite adds quota, latency and injection risk. |
| Rolling context | Keep six recent turns plus a deterministic bounded outline of approved subjects and asked facets/outcomes, evicted by recency; useful for long conversations without another model call or storing older prose. Re-retrieve facts every time. | Full history or LLM summarization adds token cost, leakage, stale factual claims and latency. |
| Shared provenance | PublishedPassage has document/revision IDs; PublishedKnowledgeQueries currently drops these when mapping items. Carry them through readers and evidence; group visible citations by revision, not title. | Title dedup merges unrelated documents; storing transcript or copying generated facts adds risk. |
| Shared project UI | ProjectCard and strict project-contract already serve MCP ProjectExplorer and public website; PortfolioApp validates tool data and injects detail loading. Extract reusable project list/detail/technologies with host adapters. | Duplicate chat and MCP cards drift; embedding web chat inside MCP violates independence; arbitrary generated JSX unsafe. |
| Typed presentation | Server resolves published catalog IDs with ProjectQueries. Validate kind, bounds, association and publication; invalid presentation falls back to validated answer. | Model-generated URLs/HTML or unbounded component registry bypass trust gates. |
| Versioning | Existing conversationResponseSchema is strict; extra fields break old clients. Explicit v2 negotiation with v1 unchanged. | Silent additive changes are not backward compatible for deployed readers. |
| Real progress | Gemini generation currently uses complete strict JSON; validation precedes commit. Emit only actual coarse stages and validated terminal result; optional SSE, no partial tokens. | Simulated typing stages mislead; streaming raw tokens leaks unvalidated facts. |
| Safe availability | Gemini transport maps 429 to RateLimited, 401/403 to Misconfigured, 400 to InvalidRequest, other status to Unavailable. Prior generic unavailable is not evidence of quota. Preserve no auto retry; classify safe numeric status/stage without provider body. | Blind retries consume quota and can duplicate requests; changing model or billing is outside scope. |
| MCP search/fetch | Existing tools list_projects/get_project_details are read-only; Feature 006 deferred knowledge search/fetch. Share query/reader policy, use explicit host query and preserved text fallback. | Web-session coupling and double generation violate ownership and increase cost. |
| Validation | Test bilingual retrieval, context switch, rejection, provenance, UI compatibility and failure recovery with deterministic fakes; compare candidate against existing baseline. | Real-provider-only tests are nondeterministic, costly, and unsuitable for routine CI. |

## Boundaries and verification still needed

- Verify provenance columns actually visible to existing read-only lexical and semantic queries; no schema/permission escalation authorized.
- Verify host tool registration and MCP request policy, app resource CSP and client support against current build. No real host test has been executed.
- Verify optional response streaming across existing proxy and deployment ingress before advertising it; no live calls or configuration changes in planning.
- Evaluation thresholds are proposed, no baseline has been executed.
- Versioned wire schemas below are proposed contract decisions; implement tests before code and maintain Feature 010 v1 behavior.
