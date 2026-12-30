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

## Document-driven project-card amendment (2026-12-29)

| Decision | Evidence and rationale | Alternatives rejected |
|---|---|---|
| Put structured card metadata in optional Markdown YAML frontmatter | The admin import already accepts Markdown documents and stores an immutable revision. One document can carry both Spanish and English fields while retaining ordinary prose for knowledge retrieval. The user's confirmed requirement is one bilingual project document. | A separate project upload/form duplicates content; editing a source catalog requires a code release for each project. |
| Parse and validate at import; retain raw source and revision metadata | Import is the earliest place to reject malformed present metadata before creating a draft. Keep original content and hash for administration/audit; store the validated value with the immutable revision so publish/retract is explicit and repeatable. Files without a `project` block remain normal knowledge; `.txt` remains supported without card metadata. | Inferring card fields from prose is not deterministic; making every imported document a project violates normal-document behavior. |
| Keep frontmatter out of searchable passages | The metadata has a dedicated validated projection and should not be surfaced to the model as YAML evidence. Chunk only the body, while preserving the original revision content and UTF-16 offsets by treating the body as an indexed source segment. | Indexing YAML risks exposing parser syntax and duplicates the card's structured source. |
| Publish through an additive PostgreSQL projection | Current document publication is explicit and revisions are immutable. Store metadata on the revision, add an active project ID to the owning document, and expose only a security-barrier view joining the published revision. The current public reader uses a separate restricted database data source, so grant it view-only access. | Parsing only the static catalog or reading drafts violates no-code updates or publication-only access. |
| Share one asynchronous project query across consumers | `ProjectQueries` currently reads the static `IProjectCatalog`; HTTP, MCP and conversation presentation depend on it. Extend the application query to merge the published read port with the legacy static seed, with published values winning matching IDs. Preserve the seed when no published reader is configured; surface configured reader failures. | Separate website/chat/MCP queries would drift; silently falling back on a failed configured reader would return stale cards. |
| Use a bounded YAML parser dependency, pending owner approval | The NuGet version lookup reported YamlDotNet 18.1.2 as latest stable on 2026-12-29. No parser dependency exists in the project and none has been added. Before implementation, confirm strict single-document parsing, duplicate/unknown-key rejection, size/depth limits and package compatibility; audit the package and pin it in the application project. | A hand-written YAML subset parser adds security and maintenance risk; accepting JSON only changes the agreed Markdown frontmatter format. |
| Preserve client contracts and public-data boundaries | Existing public project DTOs, HTTP routes and MCP project tool schemas already transport cards. Only their server-side data source changes. The view and grants expose active metadata only; no draft content, user sessions, hidden prompts or arbitrary model data is included. | Adding public API fields or provider-generated card content is unnecessary and expands scope. |

### Repository evidence

- `KnowledgeDocumentImport.ReadAsync` accepts Markdown and text, while `KnowledgeRevision` retains the source text. `KnowledgeChunker.Split` currently indexes the entire revision and validates UTF-16 offsets; the amendment must add a tested body-offset path without weakening coverage validation.
- `ApprovedProjectCatalog.Create()` is a static seed. `ProjectQueries` synchronously localizes it, and HTTP, MCP and `ConversationPresentationResolver` share those queries.
- Publication is held on the knowledge document's active revision. `PostgresPublishedKnowledgeReader` uses a dedicated read-only data source and the `knowledge.published_chunks` view; the new public project view must follow that boundary.
- Feature 006 already describes approved project data deriving from reviewed/published documents; this amendment aligns Feature 012's card source with that requirement.

### Unresolved implementation gates

- The owner approved the revised plan, YamlDotNet 18.1.2 and the additive schema/view/grant on 2026-12-30.
- Strict parser behavior and safe limits are covered by deterministic unit tests using the approved package.
- Isolated PostgreSQL tests are implemented. Hosted migration, grant, deployment and real project import still require separate owner-operated rollout steps.
