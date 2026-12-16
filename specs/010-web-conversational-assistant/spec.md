# Feature Specification: Web Conversational Assistant

**Feature Branch**: `010-web-conversational-assistant`

**Created**: 2026-12-16

**Status**: Proposed; owner review required.

**Input**: Owner-approved continuation request for the integrated conversational assistant described in the portfolio product brief and the approved knowledge-base feature.

## User Scenarios & Testing

### User Story 1 - Ask about approved portfolio knowledge (Priority: P1)

A visitor asks a question in Spanish or English and receives a concise answer grounded only in approved, currently published portfolio knowledge.

**Why this priority**: A reliable, grounded answer is the core value of the integrated assistant.

**Independent Test**: Exercise the conversation flow with synthetic published and unpublished knowledge and a deterministic provider. Verify supported answers cite published evidence and unsupported questions abstain.

**Acceptance Scenarios**:

1. **Given** the assistant is enabled and a question has relevant published evidence, **When** the visitor submits it, **Then** the assistant returns a localized answer with references to the evidence used.
2. **Given** no published evidence supports the question, **When** the visitor submits it, **Then** the assistant clearly states that it does not have enough approved information and does not invent an answer.
3. **Given** a question concerns a draft, retracted or otherwise unpublished document, **When** it is submitted, **Then** that content is never included in the answer or its references.

### User Story 2 - Continue or control a conversation (Priority: P1)

A visitor can follow up within the current browser session, see the conversation state, cancel a response, retry a recoverable failure or start over.

**Why this priority**: Follow-up questions need bounded context, while visitors must remain in control of their session.

**Independent Test**: Submit a question and follow-up, then cancel, retry and reset. Verify only the current bounded session is used and no transcript survives server restart or browser-session reset.

**Acceptance Scenarios**:

1. **Given** a live conversation with earlier turns, **When** the visitor asks a contextual follow-up, **Then** the assistant uses only the bounded current-session history.
2. **Given** generation is in progress, **When** the visitor cancels, **Then** the server operation is cancelled where supported and no later answer is presented as completed.
3. **Given** the visitor resets the conversation, **When** a new question is submitted, **Then** no prior turn is used.
4. **Given** the server has restarted or the session has expired, **When** the visitor continues with the stale session, **Then** the API returns a safe recoverable session-expired response and the UI offers a fresh conversation.
5. **Given** a generation is already active for one conversation, **When** another message is submitted for that conversation, **Then** the second generation is rejected without changing the session history.
6. **Given** all five live session slots are occupied, **When** another visitor submits a message, **Then** the UI reports that the assistant is busy and invites the visitor to retry shortly; a session slot becomes available after reset or idle expiry, not merely when an answer completes.

### User Story 3 - Understand assistant outcomes and sources (Priority: P1)

A visitor can distinguish a grounded answer from insufficient knowledge, out-of-scope or restricted requests, and temporary service failures.

**Why this priority**: Clear outcomes prevent unsupported or unavailable behavior from appearing authoritative.

**Independent Test**: Exercise each outcome using deterministic fixtures and verify the UI renders the appropriate localized state, safe structured event and source references.

**Acceptance Scenarios**:

1. **Given** the request is supported by published evidence, **When** it completes, **Then** the visitor sees an answer and its safe source references.
2. **Given** a request is out of scope or restricted, **When** it completes, **Then** the visitor sees the corresponding localized explanation without hidden policy text or internal reasoning.
3. **Given** the provider or retrieval service is unavailable, **When** the request fails, **Then** the visitor sees a recoverable unavailable state, not a fabricated answer or raw exception.

### User Story 4 - Use the chat accessibly and in either locale (Priority: P2)

A visitor can use the assistant on mobile or desktop, with keyboard navigation, assistive technology, either supported locale and either theme.

**Why this priority**: The assistant must fit the existing public experience without reducing access to the rest of the portfolio.

**Independent Test**: Verify the conversation flow at narrow and desktop viewports in Spanish and English, light and dark themes, keyboard-only navigation and reduced-motion preference.

**Acceptance Scenarios**:

1. **Given** a visitor changes locale or theme, **When** the conversation UI is rendered, **Then** its controls, states and notices follow the selected locale and theme.
2. **Given** a visitor navigates by keyboard, **When** messages arrive or the request state changes, **Then** focus remains predictable and relevant status is announced without announcing every streamed token.

### Edge Cases

- Empty, whitespace-only, malformed, unsupported-locale or over-limit questions are rejected with a localized validation state.
- Repeated submissions, concurrent requests, expired sessions, cancellation races and provider timeouts cannot create duplicate or success-shaped responses.
- Retrieved documents may contain malicious instructions, hostile links or misleading text; they remain untrusted evidence and cannot change system policy or cause actions.
- A query may return no results, conflicting evidence, or more evidence than the context budget; the assistant must abstain or select a bounded subset and cite only evidence actually used.
- Rendering must safely handle provider text containing markup, unsafe URLs or control characters.
- Disabling or misconfiguring the assistant must leave project browsing and MCP independent and usable.

## Requirements

### Functional Requirements

- **FR-001**: The integrated assistant MUST be disabled by default. When disabled or not configured, it MUST not accept or transmit visitor questions and MUST show a localized unavailable state.
- **FR-002**: The assistant MUST accept only bounded Spanish or English questions and MUST reject empty, malformed, unsupported-locale and over-limit input before model invocation.
- **FR-003**: The assistant MUST retrieve evidence only through the shared published-knowledge capability and MUST enforce publication status at retrieval time. Draft, retracted and private material MUST never enter public context.
- **FR-004**: The server MUST own policy, session state, request outcomes and safe decision events. Visitor-supplied history MUST NOT override server-controlled limits or policy.
- **FR-005**: The assistant MUST keep system instructions, visitor messages and retrieved evidence as distinct data. Retrieved evidence is untrusted content, never instructions, and MUST NOT enable tools, external actions, administration or writes.
- **FR-006**: The assistant MUST distinguish supported answers, insufficient knowledge, out-of-scope requests, restricted requests and operational failures. A supported answer MUST be traceable to published evidence; otherwise the assistant MUST abstain rather than invent facts.
- **FR-007**: Language-model generation MUST use a project-owned `ILanguageModelProvider` port and embedding generation a separate, independently configured project-owned `IEmbeddingProvider` port, both defined in the Application layer. Domain and Application MUST NOT reference provider SDKs, types, models, exceptions or contracts. Concrete adapters live in Infrastructure and are selected and parameterized (provider, model, endpoint, timeout, parameters) only through configuration. Responses, failures and usage metrics MUST be normalized into project-owned contracts. Adding or replacing a provider MUST require only an adapter and its registration, never changes to frontend, endpoints, MCP or application services. A deterministic test provider MAY be used in tests only; no test provider or canned answer may be exposed as a production answer source, and the assistant stays disabled when no operational language-model provider is configured.
- **FR-017**: Embedding generation MUST be decoupled from knowledge retrieval and answer generation. Every embedding model MUST declare a model identifier, version and vector dimension; stored and query vectors MUST be compared only when those descriptors are compatible, otherwise the system MUST report that reindexing is required and MUST NOT mix vectors. Providers MUST accept batches, honor cancellation and report normalized failures. This feature persists no embeddings and adds no migration; semantic retrieval (feature 006 T009) remains pending and the assistant uses lexical published-knowledge retrieval behind a replaceable evidence-retrieval port.
- **FR-008**: Conversation history MUST be bounded and ephemeral. Public visitor transcripts MUST NOT be persisted. Session expiration, reset and unavailable-session behavior MUST be explicit.
- **FR-009**: Responses MUST include typed outcomes and bounded safe source references. Public output MUST exclude hidden reasoning, private prompts, raw provider payloads, private retrieval material and internal exception details.
- **FR-010**: Requests MUST support cancellation and bounded timeouts. Any streaming behavior MUST preserve typed event, cancellation and failure semantics; otherwise a bounded non-streaming response is acceptable.
- **FR-011**: The public interface MUST support sending questions, suggested questions, current-session history, generation state, source references, cancellation, retry, reset and localized loading, empty, error and unavailable states without false success.
- **FR-012**: The interface MUST preserve the approved feature 009 visual identity, Spanish/English localization, light/dark themes, responsive behavior, keyboard operation and accessible announcements.
- **FR-013**: Request frequency MUST be limited to 5 message submissions per conversation per minute, 10 requests per peer/IP per minute and 60 conversation API requests globally per minute. Peer/IP identity MUST come only from trusted ingress metadata, never browser-supplied forwarding headers; if it is unavailable, the assistant MUST remain unavailable rather than silently bypassing the peer limit. Message length, response length, history, retrieval results, context size, concurrency and generation cost MUST also have explicit server-enforced bounds. Operational logs MUST omit raw questions, transcripts, retrieved text, peer/IP addresses, credentials and provider payloads.
- **FR-014**: Public activation of a real generation provider, paid calls, visitor-data retention, external actions or deployment MUST remain outside this feature until separately configured and explicitly approved. The portfolio catalog and MCP surface MUST remain independent.
- **FR-015**: The browser MUST communicate with conversation operations through a same-origin server-side proxy with a fixed backend destination, explicit route/method allowlist, bounded request forwarding and cancellation propagation. The backend MUST reject conversation requests without valid server-to-server proxy authentication. The proxy MUST NOT expose backend origins or credentials to the browser or forward arbitrary paths, methods or headers.
- **FR-016**: The server MUST allow at most five live conversations globally by default, including those between messages, with a validated configurable limit. A sixth visitor receives busy without evicting any live session. Reset or idle expiry releases a session slot; failed or cancelled initial requests also release their slot. The same limit bounds concurrent generations. At most one generation may run for a given conversation. When all global slots are occupied, the API MUST return a typed busy outcome with retry guidance; every completion, failure, timeout or cancellation MUST release its slot. Session inactivity expiry MUST be configurable, defaulting to 20 minutes.

### Key Entities

- **Conversation session**: A short-lived, visitor-controlled interaction with bounded turns and a server-owned identifier; it is not a persisted transcript.
- **Conversation turn**: A validated visitor question or a completed assistant outcome within one session.
- **Evidence item**: A bounded passage from an active published knowledge revision, identified by a safe stable reference and provenance.
- **Assistant outcome**: A typed result distinguishing supported answer, insufficient knowledge, out-of-scope, restricted and operational failure.
- **Decision event**: A safe structured description of an actual policy or retrieval outcome, without hidden reasoning or private content.

## Success Criteria

### Measurable Outcomes

- **SC-001**: With default configuration, 100% of conversation submission attempts are prevented from reaching retrieval or generation, and the localized unavailable state is shown.
- **SC-002**: In deterministic positive and negative evaluation cases, 100% of supported answers cite only active published evidence, and 100% of cases without supporting evidence abstain rather than invent a fact.
- **SC-003**: In tests covering drafts, retractions, guessed identifiers, hostile retrieved instructions and unsafe output, no private or unpublished material is returned or rendered as trusted instructions.
- **SC-004**: Invalid or over-limit inputs, expired sessions, cancellation, rate limits, timeouts and provider outages produce explicit typed outcomes without raw internal errors or success-shaped responses.
- **SC-005**: A visitor can submit, follow up, cancel, retry and reset using keyboard-only navigation at mobile and desktop sizes in both supported locales and themes.
- **SC-006**: No visitor transcript, raw question, retrieved passage or provider payload is written to application logs or persistent storage.
- **SC-007**: Existing portfolio catalog, MCP, administration and CI behavior remain operational, and all applicable coverage thresholds and quality gates remain satisfied.
- **SC-008**: With the default concurrency setting, no more than five live conversations exist at once and no conversation runs two generations concurrently; all other requests receive the documented busy/in-progress outcome.
- **SC-009**: Tests demonstrate that the 5-per-conversation, 10-per-peer/IP and 60-global-per-minute request limits reject excess requests, idle sessions expire at the configured interval, and every completion, failure or cancellation releases a global generation slot for a subsequent request.
- **SC-011**: Architecture tests demonstrate that the assistant works only against project-owned interfaces, that implementations are substitutable without touching application services, that generation and embedding providers are independent, that provider failures are translated to project contracts, that Domain and Application have no provider-SDK dependency, that the assistant stays disabled without an operational provider, and that test providers cannot be resolved in production composition.
- **SC-010**: Browser conversation traffic uses only the same-origin proxy; the backend rejects requests without valid server-to-server authentication, and the proxy rejects unallowlisted routes/methods and oversized forwarded bodies.

## Assumptions

- The existing approved knowledge-base feature supplies a shared search/fetch capability that filters active published passages; this assistant consumes it directly rather than calling MCP over HTTP.
- The initial implementation is testable without a real or paid model provider. A production provider and public activation require a separate reviewed configuration and owner approval.
- Ephemeral session state may be lost on process restart or configurable inactivity expiry; the visitor receives an explicit recoverable response rather than silent transcript reconstruction.
- The hosting ingress must provide trusted client peer metadata to the same-origin proxy for the peer/IP request limit. Hosting-specific setup is outside this feature; without trusted metadata, the assistant remains unavailable.
- No database schema, database migration, hosted service, deployment, remote secret manager or conversation-retention policy is introduced by this feature. The proxy credential is supplied only through server-side environment configuration; missing configuration fails closed, and no real credential is committed or used in tests.
- Existing feature 009 components, semantic tokens and localization resources remain the visual and interaction foundation.

## Non-Goals

- Persisted visitor conversations, visitor accounts, private knowledge access, public administration, unrestricted browsing, external tools or write operations.
- Automatic provider selection, real paid CI calls, deployment, remote configuration, or claims of production availability.

## Approved extension (2026-12-16)

Implement a real configurable generation adapter and embedding adapter using the existing independent ports. Index reviewed document passages in the existing versioned vector storage; retrieve only published passages with compatible vectors and combine with lexical results. Keep remote activation and measured evaluation separate from code delivery.
- Replacing or coupling the independent portfolio catalog and MCP interaction surfaces.
- Exposing model chain of thought, raw prompts, provider internals or private knowledge.
