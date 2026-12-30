# Feature Specification: Conversational Intelligence & Experience

**Feature Branch**: `012-conversational-intelligence`  
**Created**: 2026-12-29  
**Status**: Existing implementation merged in PR #52; amendment for document-driven project cards is being clarified and is not yet approved or implemented.
**Input**: Improve the portfolio chat into a reliable, contextual assistant; share knowledge, contracts and React presentation with MCP wherever meaningful; support inline cards and a detail panel.

## Clarifications

### Session 2026-12-29

- Q: How should each new imported project provide validated card metadata? → Use structured frontmatter in the Markdown source; after implementation, importing and explicitly publishing a project document must update its card without an application code release.
- Q: Should a project's Markdown frontmatter contain both Spanish and English card data in one document, or should separate language-specific documents be merged by a shared project ID? → One project document contains localized Spanish and English title, summary and detail fields, plus shared technologies and an optional public URL.
- Q: If a Markdown file includes a `project` frontmatter block but its fields are invalid, should the import be rejected, while files without that block remain valid ordinary knowledge documents? → Reject the import with a specific validation error when the `project` block is invalid; a document without that block remains ordinary knowledge.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Contextual, grounded conversation (Priority: P1)

A recruiter or visitor can ask an initial question, follow up naturally, change subjects and obtain an accurate answer supported by currently published evidence, in Spanish or English.

**Why this priority**: Answer quality is the fundamental product.
**Independent Test**: Ask about a synthetic project, follow up about its technologies, switch to another project, and reset. Verify current evidence and correct subject or clarification without a live provider.

**Acceptance Scenarios**:
1. **Given** a grounded answer about a project, **When** the visitor asks what technologies it uses, **Then** the assistant retrieves current evidence about the same subject and answers only supported facts.
2. **Given** a prior subject, **When** the visitor explicitly asks about another project, **Then** the new subject takes precedence.
3. **Given** ambiguous, unpublished, withdrawn, unrelated or insufficient evidence, **When** asked for facts, **Then** the assistant clarifies or abstains without inventing facts or sources (legacy clients may abstain).
4. **Given** multiple passages from the same published document revision, **When** citing them, **Then** one visible source group retains all passage references; unrelated documents with identical titles remain separate.
5. **Given** reset, expiry or cancellation, **When** another question arrives, **Then** no stale context is silently reused.
6. **Given** a session longer than six turns, **When** the visitor refers to a previously discussed subject or asks what remains unexplored, **Then** a compact rolling topic/intent outline can supplement recent turns; explicit new subjects win, ambiguous references clarify, and historical facts must be retrieved again.

### User Story 2 - Understand projects visually (Priority: P1)

A visitor can see project lists, details and technologies in accessible interactive components alongside the answer, and expand suitable content into a detail panel without leaving the conversation.

**Why this priority**: The portfolio should demonstrate work, not only describe it.
**Independent Test**: Use a deterministic published catalog and validated presentation payload, expand a card, navigate back, repeat on mobile and dismiss the panel.

**Acceptance Scenarios**:
1. **Given** an answer supported by published project data, **When** a project representation adds value, **Then** the chat renders typed cards inline, with an explicit detail/expand action.
2. **Given** a suitable list or detailed view, **When** the assistant presents it, **Then** the wide-screen panel may open without stealing focus; users can dismiss or reopen it. Narrow screens use an accessible expanded view rather than obscuring the composer.
3. **Given** an unsupported, invalid or withdrawn presentation, **When** rendering, **Then** the validated plain-text answer remains usable and no arbitrary executable content or unapproved link appears.
4. **Given** a valid source group, **When** inspecting sources or events, **Then** the visitor sees factual retrieval/validation outcomes, not fabricated reasoning or private prompts.
5. **Given** a Markdown knowledge document with valid bilingual project frontmatter, **When** the owner imports, reviews and explicitly publishes its revision, **Then** its canonical project data appears in the shared project catalog and cards in both locales without a code release; retracting that document removes its project from public views.
6. **Given** a Markdown file with a `project` frontmatter block that is invalid, **When** the owner imports it, **Then** the request is rejected with a specific validation error and no draft is stored; a file without a `project` block remains a valid ordinary knowledge document.

### User Story 3 - Shared portfolio experience in MCP (Priority: P2)

A visitor using an external MCP host can access the same published knowledge and project views with no dependency on the web conversation or its model.

**Why this priority**: Reuse the reliable core and React components across channels without duplicating business rules.
**Independent Test**: Invoke read-only search/fetch and existing catalog tools with a synthetic published catalog; render a shared project view and verify textual fallback without the Apps runtime.

**Acceptance Scenarios**:
1. **Given** an explicit knowledge query and locale from a host, **When** the tools execute, **Then** they use shared published retrieval and return bounded public evidence with stable identifiers.
2. **Given** a known published project, **When** a compatible host opens its application view, **Then** the same project content and reusable components render; host capabilities determine layout.
3. **Given** the web AI is disabled, rate limited or unavailable, **When** MCP catalog or lexical retrieval is used, **Then** these independent public capabilities remain usable.
4. **Given** unsupported Apps rendering or unsupported tool requests, **When** invoked, **Then** bounded text/structured output is available or the request is rejected safely; no access to web-session history or unpublished facts.

### User Story 4 - Transparent and resilient interaction (Priority: P2)

A visitor receives useful localized progress and recoverable error states rather than a generic unavailable message, without spurious model calls.

**Why this priority**: Free-tier quotas, service failures and long responses must not undermine the experience.
**Independent Test**: Exercise fake providers returning rate-limit, timeout, configuration and unavailable outcomes; cancel an event stream and retry a recoverable request.

**Acceptance Scenarios**:
1. **Given** an event-capable client, **When** confirmed retrieval/generation/validation stages occur, **Then** it receives bounded real progress; only the final validated answer is committed.
2. **Given** a provider rate limit, **When** the request fails, **Then** a localized retry state and bounded safe retry hint are shown when known; no automatic generation retry occurs.
3. **Given** a non-retryable configuration or malformed request failure, **When** it occurs, **Then** the UI avoids misleading quota claims and logs only safe categorized diagnostics.
4. **Given** a disconnected, timed-out, reset or duplicate request, **When** it terminates, **Then** admission is released and no duplicate or partial answer is committed.
5. **Given** an older web client or an unsupported streaming environment, **When** sending a message, **Then** the existing JSON contract still works.

### Edge Cases

- A greeting or broad portfolio question receives brief supported orientation, not a random project guess; out-of-scope requests never become general web research.
- Explicit topic switch, ambiguous pronouns, unsupported locale, oversized input, expired session, duplicate request ID, cancellation and topic reset preserve existing safe bounds.
- Sources and presentation may disappear after withdrawal; each turn and detail request revalidates current publication.
- Same-title documents cannot be merged merely by text. Failed presentation never masks a valid grounded answer.
- No proof of quota exhaustion from generic upstream unavailability; no provider payload, secret, visitor transcript or private reasoning reaches UI or logs.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Use bounded server-owned conversational context for retrieval of follow-ups; explicit subject changes override prior focus; clarify ambiguous cases and clear context on reset/expiry. Maintain a bounded rolling schematic outline of canonical subjects, question facets and supported/unresolved outcome categories beyond the last six turns, updated only from validated server decisions without an additional model call; discard on reset/expiry. Never treat outline as evidence.
- **FR-002**: Retrieve current approved public evidence each turn through the shared knowledge capability, honor locale, separate instructions from untrusted evidence, and abstain if unsupported. Never promote generated text to factual evidence.
- **FR-003**: Group citations by validated document/revision identity while preserving passage provenance; retain distinct same-title documents and current-publication validation.
- **FR-004**: Produce bounded, versioned, allowlisted presentation descriptors for published project lists, project details and technology lists; server resolves canonical data and validates publication, links and scope. No model-supplied executable markup or URLs.
- **FR-005**: Provide reusable accessible inline and expanded detail views; web uses a responsive panel with user control, localization, keyboard operation and meaningful focus restoration.
- **FR-006**: Maintain grounded text and sources even when presentation cannot render; retain catalog behavior and separate unsupported presentation from answer validity.
- **FR-007**: Provide bounded read-only MCP knowledge search/fetch using shared published retrieval and provenance; preserve existing catalog tools and scope, and support text/structured fallback.
- **FR-008**: Share host-neutral project components and data contracts where two actual consumers exist; MCP host owns model, conversation context and layout. Never call web generation or share web session state from MCP.
- **FR-009**: Offer optional real progress events and one validated terminal result; preserve existing JSON transport and compatibility; cancel and release resources without partial commits.
- **FR-010**: Distinguish safe quota, temporary unavailability, timeout, configuration and validation categories; keep generation single-attempt, manual retry only with existing idempotency and safe bounded hints; no fallback paid provider.
- **FR-011**: Enforce existing admission, session, input/output/evidence, deadline, proxy and rate limits across transports. No persisted transcripts, private knowledge, raw provider output/exception or visitor identifiers in logs; aggregate safe usage/latency only.
- **FR-012**: Establish deterministic bilingual evaluation of retrieval, answer support/abstention, context and publication safety; compare baseline and candidate before owner approval for release.
- **FR-013**: Preserve independent website, web assistant and MCP behavior, ES/EN and existing design system; test accessibility, unsupported hosts, version compatibility and regressions.
- **FR-014**: Build document-backed project-card data from schema-validated structured frontmatter on the active published revision, never from model-generated fields. A project document provides a stable canonical ID, Spanish and English title/summary/detail, a shared bounded technology list and an optional safe HTTPS URL, following existing project contract limits. Invalid present project metadata MUST reject import with a specific validation error; absent project metadata MUST remain valid for ordinary knowledge documents. Importing and publishing a new project document updates the shared website/chat/MCP project views without a code release; unpublished or retracted revisions never appear publicly. Existing source-code catalog entries may remain as a temporary compatibility fallback during migration, but newly imported projects MUST NOT require per-project code changes. Chat project list and technology presentations MUST accept up to 12 published projects.

### Key Entities

- Conversational focus: bounded validated subject references, derived from ephemeral turns, not facts.
- Rolling conversation outline: compact canonical subjects and asked facets/outcomes, including older turns, with no free-form transcript or generated summary; temporary navigation/context aid, never evidence.
- Evidence passage and source group: current published passage, canonical document/revision identity and safe citation.
- Presentation: typed revisioned read-only view over approved data; independent of answer prose.
- Project metadata: owner-reviewed structured Markdown frontmatter identifying one canonical project and its bounded bilingual card fields; malformed present metadata rejects import, while absent metadata denotes a normal knowledge document. Only the active published revision may contribute to the public project projection, and a document cannot define multiple project IDs.
- Progress event / terminal outcome: coarse actual stage or safe final result; no reasoning trace.
- Evaluation case: synthetic locale, context, expected evidence and acceptable outcome.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: On a fixed owner-reviewed synthetic bilingual benchmark, at least 90% of context-follow-up cases resolve the intended subject or correctly clarify, and retrieval hit@5 is at least 85% overall on supported cases; report baseline and candidate using the same fixtures.
- **SC-002**: At least 90% of all benchmark cases yield supported answers or appropriate abstention/clarification; 100% of security/publication negative cases refuse or omit unsafe material, and zero fabricated source identifiers.
- **SC-003**: All defined desktop/mobile keyboard flows, both locales, invalid presentation and MCP no-App fallback tests pass; shared views use the same validated project data.
- **SC-004**: Every tested request obeys the existing deadline, rate and generation-attempt bounds; no partial or duplicate answer commits, and all modeled error paths release admission.
- **SC-005**: Existing API/MCP compatibility tests and mandatory coverage floors pass (85% backend executable lines; 85% frontend lines, statements, functions and branches independently).
- **SC-006**: After a valid bilingual project document is imported and published, project list/detail responses in both locales include its metadata without rebuilding or restarting the application; retraction removes it from subsequent public reads. An ordinary document without project metadata remains searchable and creates no card.

## Assumptions & Scope

- Published knowledge documents are authoritative for new project-card projections; existing project entries remain available during migration. No new model, production setting or paid call is approved. Any dependency or database migration required for the projection must be justified in the plan and approved before implementation.
- Project list/detail and technology views are the initial allowlist. Architecture diagrams, timeline, contact and further view types can be designed later only with reviewed structured data and explicit scope; no invented project details or demo timeline facts.
- Optional server progress is not token streaming: do not show unvalidated LLM output. External host sidebar or streaming compatibility is not guaranteed.
- No transcript persistence, arbitrary tools, external web search, new administrative operations, multi-process session store, automatic provider retries, or new monetization. Project documents still require explicit owner review and publication; importing never publishes automatically.
- Evaluation thresholds are proposed acceptance targets, not measured results; owner review of this document precedes implementation.
