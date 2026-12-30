# Architecture

Status: localized web shell, public project catalog, HTTP API and MCP tools/resource implemented in feature 005; ChatGPT preview accepted by owner on 2026-12-03; Claude and public release verification remain pending. Other capabilities remain proposed. The
constitution is authoritative. See [the foundation plan](../specs/002-engineering-foundation/plan.md)
for the implementation sequence and decision rationale.

## System context

```mermaid
flowchart LR
    Visitor[Visitor browser] --> Web[Next.js frontend]
    Admin[Owner browser] --> Web
    Web --> API[ASP.NET Core API]
    Hosts[Compatible AI assistants] --> MCP[Public MCP transport]
    MCP --> Application
    Hosts -. renders .-> Views[Embedded React views]
    API --> Application[Application use cases]
    Application --> Domain[Domain]
    Infrastructure[Infrastructure adapters] -. implements ports .-> Application
    Infrastructure --> Database[(PostgreSQL when needed)]
    Infrastructure --> AI[Replaceable AI provider when needed]
```

The web and backend run independently. The backend build consumes a generated, self-contained React HTML resource from the locked frontend build; no Node process is required by the published API. The browser never
receives provider credentials or a database connection. The public experience
must remain usable when the chat provider is unavailable.

## Frontend

Implemented baseline: Next.js App Router, React, strict TypeScript and Tailwind CSS.
Use static/prerendered public routes where feasible; introduce a Node runtime
only when an approved requirement needs request-time rendering. Keep chat,
timeline and administration interactive features isolated. The bootstrap uses the Node server for locale redirection. Final deployment and
content publication strategy remain open. Do not implement authentication or database access in
Next.js as a second business backend.

Feature folders own their components, hooks, API calls and schemas. Shared UI
primitives use common tokens. Localization resources start with Spanish and
English infrastructure; do not publish unreviewed translations. Server data,
URL state and transient UI state have distinct owners.

The localized home now composes an original illustrated hero, static conversational entry,
visual featured-project grid, MCP preview information (feature 009) and an illustrated timeline (feature 011).
The timeline is a static client feature with labelled example milestones; its biography and contact destinations remain subject to owner approval. The entry is disabled and does not collect questions; project cards accept
approved presentation data without host or routing dependencies. The home fetches the approved catalog from the backend using server-side, bounded request-time rendering; missing configuration or failure is distinct from an empty catalog. The conversational engine remains unavailable. Feature 005 records MCP verification.
The web-only visual project wrapper does not change the shared host-neutral project card or backend contract.

## Backend

Target project names:

- Portfolio.Domain: domain types, invariants and rules; framework independent.
- Portfolio.Application: use cases and interfaces for persistence and external services.
- Portfolio.Infrastructure: concrete adapters, EF Core/PostgreSQL when required.
- Portfolio.Api: endpoints, validation, middleware, authorization and composition.

Allowed dependencies:
- Application -> Domain.
- Infrastructure -> Application and Domain.
- Api -> Application; Infrastructure only for registration and composition.
- Domain -> no other application project.

A single modular backend host is sufficient. Implement modules only as their
feature specifications require. Publish real contracts using OpenAPI. Feature 005 embeds a versioned OpenAPI 3.1 document for the two project read endpoints, served at /api/portfolio/openapi.json. Integration tests compare the documented response shapes to actual HTTP DTOs in both locales. This small explicit contract avoids an additional runtime package; it is not an automatic OpenAPI generator. Keep it synchronized when the routes or DTOs change. EF Core owns versioned PostgreSQL migrations and knowledge persistence.
Parameterized SQL is retained for PostgreSQL row locks, conflict-safe document
creation and restricted published-view reads. The dedicated Render database was
checked by the owner; its knowledge schema was empty and vector 0.8.7 available.
The owner verified the initial hosted preview migration and the controlled
release workflow. Public knowledge retrieval and provider registration remain
disabled. Feature 007 conditionally
registers PostgreSQL-backed administration and knowledge stores plus GitHub
OAuth only when complete loopback configuration is explicitly enabled. It
provides sign-in, session inspection, logout, idempotent document import and
revision review through the existing Application workflow, protected
publication/reindex/retraction operations and a bounded paginated document
list. Startup never applies migrations. Feature 008 implements durable publication
history and bounded audit retention, pending/full authentication with an
independent TOTP challenge, and a narrow same-origin Next.js transport proxy.
The merged implementation persists a rolling failure window and monotonic MFA
credential versions, and checks full owner sessions against that durable state.
The API remains responsible for authorization and proof of MFA. The proxy
uses a fixed destination and explicit route/method allowlist, forwards only
approved headers, and authenticates itself to the API. No additional backend
service or public knowledge exposure is introduced. The implementation passed locked CI on the merged PR #35 commit. Hosted activation
remains blocked pending live transport, credential and persistence verification
and separate owner approval.

## AI-native interoperability

The web, integrated assistant and external AI hosts are independent entry
points to the same approved portfolio capabilities. MCP is an inbound
transport, not a second application core or a replacement for the web chat.

- Public MCP tools expose only bounded read operations for approved profile,
  project, experience, skills and contact content. They delegate to the
  same Application contracts as HTTP and the integrated conversational engine.
- MCP Apps resources render interactive React views in compatible hosts.
  Keep shared presentation components independent of Next.js routing,
  host bridge APIs and network transport. Host-specific wrappers own
  lifecycle, tool invocation, theme adaptation and navigation.
- Provide useful structured/text results independently of embedded UI.
  Unsupported hosts and unavailable assistants must not prevent public browsing.
- Prefer the existing ASP.NET Core host for MCP transport. The selected
  SDK and UI packaging use ModelContextProtocol.AspNetCore 2.4.0, ext-apps 2.0.4, client 2.4.0 and Vite 8.3.8 with singlefile 2.3.4. The /mcp endpoint exposes four read-only tools and the embedded HTML resource. `list_projects` and `get_project_details` read the catalog; `search_knowledge` and `fetch_knowledge` read published passages through the retrieval shared with the web assistant and report `unavailable` when no published reader is configured. A free Render HTTPS preview is live, and direct ChatGPT tool calls plus owner acceptance are recorded in feature 005. Claude is deferred; public release remains separate. Additional runtime services require an ADR.
- Public MCP access is separate from administration and private chat state.
  Validate publication status, schemas, payload sizes, resource policies,
  rate limits and safe links on the appropriate server/host boundaries. Explicit configured browser origins can use CORS only for the MCP route, without credentials or wildcard origins. Defaults allow local host names and no cross-origin browsers.
- Protocol tests, embedded-view tests and independent real-client verification
  are required for each host compatibility claim. The owner deferred Claude
  testing for the initial ChatGPT preview. Directory listing and visitor
  onboarding are separate from transport implementation.

References: [MCP Apps SDK](https://github.com/modelcontextprotocol/ext-apps),
[OpenAI Apps SDK](https://developers.openai.com/apps-sdk/),
[Claude custom connectors](https://support.claude.com/en/articles/11175166-get-started-with-custom-connectors-using-remote-mcp).

## Document knowledge base (in development)

Feature 006 implements the persistence foundation for owner-reviewed versioned
documents in PostgreSQL with
pgvector as a candidate semantic index and native full-text search. Evaluate
hybrid retrieval against a lexical baseline before public activation. Only
active approved revisions enter public search/fetch; the original documents,
revision provenance and publication policy remain authoritative. External
assistants receive bounded evidence via read-only MCP tools and generate their
own answers; the future web assistant consumes the same Application contract
and uses a separate generation adapter. Existing project catalog remains
available until reviewed derived projections replace it with verified parity.
B1 adds bounded UTF-8 Markdown/text import, deterministic
chunking and a native lexical index. B2 coordinates review, explicit publication
with indexing, staged reindexing and retraction in Application. No public
retrieval or document-management transport is enabled. T008 adds an internal
shared bounded lexical search/fetch capability over the restricted published
view; semantic retrieval remains unevaluated and disabled. Feature 007 provides
local/CI administrator authentication, protected document import/review and
protected publish/reindex/retract operations; no embedding model has been
provisioned.
Use the official MCP SDK directly;
no custom package until real reuse justifies extraction. See
[feature 006](../specs/006-knowledge-base/plan.md).

Feature 007's administrator trust boundaries, mitigations and hosted release
gate are documented in the [administrator threat model](security/admin-threat-model.md).

## Product capabilities (future)

- Portfolio content: verified profile and project case studies.
- Timeline: approved biography; the interactive presentation exists with example milestones.
- Conversational engine: authoritative session state, scope and outcome policy,
  approved knowledge, structured public events and replaceable AI adapter.
- Administration: feature 007's local/CI-only owner authentication, private
  shell, import/review, document lifecycle operations and bounded paginated
  listing are implemented.

These are feature boundaries, not claims of existing code. The engine does
not obtain unrestricted access to other repositories or databases.

## Security and deployment

The public repository contains safe examples only. Runtime secrets are
server-side. Separate public and admin operations; protected resources require
server-side authorization. Define visitor-data retention before persistence.

Render is the proposed deployment platform. Initial deployment should use the
fewest services consistent with rendering and runtime requirements. CI must
validate the actual builds and tests before application changes are merged.

## Conversational assistant (feature 010)

The assistant is disabled by default. The Application layer owns provider-neutral ports (`ILanguageModelProvider`, `IEmbeddingProvider`), their request/result/failure/usage contracts, `AiProviderSelector`, `ConversationService`, session abstractions and `IEvidenceRetriever` (lexical today; semantic retrieval, feature 006 T009, remains pending). Infrastructure holds the in-memory session store; concrete provider adapters will be Infrastructure classes registered in the composition root. No adapter exists yet, so production reports `available: false`. Providers and models are selected by `Conversation:LanguageModel:*` and `Conversation:Embeddings:*`, independently. The Next.js app exposes same-origin proxy routes that authenticate to the API with a server-only bearer token. See `specs/010-web-conversational-assistant/` and `docs/security/chat-threat-model.md`.

## Conversational intelligence and shared presentation (feature 012)

Decisions and alternatives are recorded in [ADR 012](adr/012-conversational-intelligence.md).

- **Context**: `ConversationQuestion` reads a question deterministically in Spanish and English. `ConversationFocusResolver` combines it with recent validated subjects and the bounded `ConversationOutline`, and produces a `ContextualQuery` for `IEvidenceRetriever`. Both published readers return document and revision identifiers.
- **Version 2 contract**: the opt-in `X-Portfolio-Conversation-Version: 2` header adds source groups, project views, subject clarification, failure categories and bounded retry hints. Requests without it receive the unchanged feature 010 contract. The Next.js proxy forwards only the supported version and validates each extension separately.
- **Project views**: `ConversationPresentationResolver` accepts only allowlisted kinds and identifiers and hydrates them from `ProjectQueries`. The React components in `frontend/src/features/projects` are shared by the chat and the MCP view; each host injects its own detail loading. The website reads one project through the same-origin `/api/projects/{id}` route, which checks publication on every request.
- **Progress and failures**: `ConversationEventStream` sends stages that started and one terminal frame. The proxy validates and rewrites every frame. Each accepted request makes at most one generation attempt, and retries are manual.
- **Metrics**: outcome, locale, stage duration and aggregate token counts only.

### Document-backed project cards

Markdown knowledge imports may carry optional validated YAML project frontmatter.
The immutable revision retains the original document and validated metadata, while
chunking and retrieval use only the body. Publishing a revision atomically selects
its project metadata; retraction clears it. A partial unique index prevents two
published documents from claiming the same project identifier.

The restricted public data source reads the
`knowledge.published_projects` security-barrier view. `ProjectQueries` merges
that projection with the legacy static catalog, with published document values
taking precedence. HTTP, MCP and conversation presentation therefore share one
asynchronous catalog. If the published reader is not configured, the static
compatibility seed remains available; a configured reader failure is surfaced.
New project documents do not require frontend or backend source changes.

The migration must be applied and the public read role granted `SELECT` on the
new view before deploying code that reads it. See the
[knowledge operations guide](knowledge-operations.md) for the operator sequence
and rollback boundary.
