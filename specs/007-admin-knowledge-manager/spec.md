# Feature Specification: Protected Administrator Access and Knowledge Document Manager

**Feature Branch**: `007-admin-knowledge-manager`

**Created**: 2026-12-07

**Status**: Draft; owner review required.

**Input**: User description: "Administrator authentication and a minimal private
panel to manage knowledge documents (feature 006 task T013), delivered as one
feature. Embeddings, search exploration, MCP retrieval and the web assistant
follow in later features."

## Context

Feature 006 delivered persistence, bounded import and deterministic chunking,
and an internal lifecycle workflow (review, explicit publication with lexical
indexing, staged reindex and retraction). That workflow has no transport: today
the owner cannot use it without changing code. This feature gives the single
owner a protected web entry point to that workflow, and nothing more. It is the
first privileged surface of the portfolio, so identity, authorization and abuse
controls are the primary requirements.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Owner signs in and only the owner gets in (Priority: P1)

The owner opens the private administration area, signs in with a strong
authentication mechanism that includes a second factor or a reviewed
equivalent, and reaches the document manager. Any other person, including one
who successfully authenticates with a different identity, is denied. The owner
can sign out, and an idle or expired session stops granting access.

**Why this priority**: No document operation may be exposed before identity and
authorization exist (constitution IX; feature 006 FR-007). It is a viable
increment by itself: a protected, empty administration area.

**Independent Test**: With no document features enabled, verify that
anonymous visitors, a non-owner identity and an expired session are all denied,
and that the owner can sign in and out.

**Acceptance Scenarios**:

1. **Given** an anonymous visitor, **When** they request any administration
   page or operation, **Then** pages redirect to sign-in and operations are
   rejected as unauthenticated without revealing any document data.
2. **Given** a person who authenticates with an identity other than the
   configured owner, **When** they reach the administration area, **Then**
   access is denied as forbidden and the attempt is audited with redacted
   metadata.
3. **Given** the signed-in owner, **When** they sign out, **Then** the session
   is invalidated on the server and reusing it is rejected.
4. **Given** a session that exceeded its idle or absolute lifetime, **When** the
   owner performs any action, **Then** they must authenticate again and no
   operation is executed.
5. **Given** repeated failed or abusive sign-in or operation attempts, **When**
   a configured threshold is exceeded, **Then** further attempts are throttled
   and the public portfolio remains unaffected.

---

### User Story 2 - Owner imports and reviews a document (Priority: P1)

The signed-in owner uploads a Markdown or plain-text document (new document or
new revision of an existing one), sees the stored revision with its title,
language, source reference, revision number, content and status, and decides
whether to publish it.

**Why this priority**: Importing and reviewing are the prerequisites for any
publication and deliver the "knowledge without code releases" goal of 006.

**Independent Test**: Sign in, import a synthetic document, open its revision
and confirm all review metadata and content are shown, while public retrieval
still returns nothing for it.

**Acceptance Scenarios**:

1. **Given** the signed-in owner, **When** they upload a valid UTF-8 Markdown or
   text file within the size limit with a title and language, **Then** a new
   draft revision is created and shown for review.
2. **Given** an existing document, **When** the owner uploads a new revision,
   **Then** the currently published revision stays published and unchanged.
3. **Given** an invalid file (wrong type, invalid encoding, empty or above the
   limit), **When** the owner submits it, **Then** nothing is stored and a
   localized, specific validation message is shown with the safe input kept.
4. **Given** a draft revision, **When** the owner reviews it, **Then** the
   content is displayed as inert text; embedded markup, scripts or links in the
   document are never executed or followed.

---

### User Story 3 - Owner publishes, reindexes and retracts (Priority: P1)

From the review screen, the owner explicitly publishes a revision, stages a
reindex of an approved revision, or retracts a published document. Each
operation shows a distinct confirmed outcome.

**Why this priority**: Completes the operational lifecycle (006 SC-001) through
a real, protected transport.

**Independent Test**: Publish a synthetic revision and confirm it becomes the
active publication; retract it and confirm public retrieval stops returning it;
force an indexing failure and confirm the previous publication is preserved.

**Acceptance Scenarios**:

1. **Given** a reviewed draft, **When** the owner confirms "publish", **Then**
   the revision is approved, indexed and published atomically and the manager
   shows it as the active publication.
2. **Given** a publication attempt that fails approval, indexing or
   publication, **When** the outcome returns, **Then** the manager shows that
   specific rejected outcome and the previous publication remains active.
3. **Given** a published document, **When** the owner confirms "retract",
   **Then** it disappears from public search and fetch immediately and its
   revision history is preserved.
4. **Given** an approved revision, **When** the owner stages a reindex, **Then**
   a new draft revision is created and nothing changes publicly until it is
   explicitly published.
5. **Given** a mutation submitted twice (double click, retry or a replayed
   request), **When** both arrive, **Then** at most one effect is applied and
   the owner sees a single consistent result.
6. **Given** a publicly visible action (publish, retract), **When** the owner
   triggers it, **Then** an explicit confirmation is required first.

---

### User Story 4 - Owner sees document and revision status (Priority: P2)

The owner sees a paginated list of documents with title, language, active
published revision (if any), latest revision and its lifecycle state (draft,
approved, indexed or published), plus the document publication status
(published, retracted or not published), and can open any revision.

**Why this priority**: Needed for efficient operation once there are several
documents, but import-review-publish works without it for a single document.

**Independent Test**: Seed several synthetic documents in different states and
verify the list, ordering, pagination, empty state and status labels.

**Acceptance Scenarios**:

1. **Given** no documents, **When** the owner opens the manager, **Then** an
   empty state invites them to import the first document.
2. **Given** more documents than one page holds, **When** the owner navigates,
   **Then** pages are bounded and the selected page is reflected in the URL.
3. **Given** a temporarily unavailable database, **When** the owner opens the
   manager, **Then** a recoverable unavailable state is shown, never an empty
   list or raw error text.

### Edge Cases

- Two browser tabs operate on the same document concurrently: the later
  conflicting operation is rejected as a conflict and the owner is told to
  refresh; state is never corrupted.
- A session expires between loading the review page and confirming publish:
  the operation is not executed and the owner re-authenticates.
- A cross-site page tries to trigger a mutation using the owner's session: the
  request is rejected.
- A revision or document identifier is guessed or altered: unknown identifiers
  return not found; the response never reveals whether another document exists.
- The knowledge database is not configured in an environment: the
  administration area reports the capability as unavailable and the public
  site, API and MCP keep working.
- The identity provider is unavailable: sign-in fails safely with a localized
  message; no weaker fallback login path appears.
- The owner switches the interface language: all manager copy is localized;
  document content is shown in its own language.
- Administration pages are requested by crawlers: they are excluded from
  indexing and never cached publicly; this is not treated as access control.

## Requirements *(mandatory)*

### Functional Requirements

**Identity and access**

- **FR-001**: The system MUST authenticate the administrator through a
  maintained identity solution; it MUST NOT implement custom password storage,
  hashing or cryptography.
- **FR-002**: The administrator MUST sign in by delegating to the owner's
  GitHub account ("Sign in with GitHub"), requesting only the `read:user`
  permission needed to verify the account's two-factor status. The server MUST
  verify the stable numeric GitHub user ID against the configured owner and
  require that `read:user` is the only granted scope and that GitHub explicitly
  reports `two_factor_authentication: true`; a missing field, missing
  permission, additional scope or false value MUST deny sign-in. The portfolio
  stores no passwords or GitHub access tokens and MUST NOT request repository
  access. No other sign-in path (local password, magic link, fallback) may
  exist.
- **FR-003**: Authorization MUST be decided on the server for every
  administration page load and every operation, against a single configured
  owner identity (least privilege). Hiding controls is not access control.
- **FR-004**: Sessions MUST have a bounded idle and absolute lifetime, server-
  side invalidation on sign-out, and MUST NOT store reusable credentials in
  browser-accessible storage.
- **FR-005**: State-changing operations MUST be protected against cross-site
  request forgery and replay; read operations MUST NOT change state.
- **FR-006**: Sign-in and administrative operations MUST be rate limited and
  bounded in request size; unauthorized or invalid requests MUST fail closed
  and distinguish unauthenticated, forbidden, not found, validation, conflict,
  rate-limited and unavailable outcomes with stable error identifiers.
- **FR-007**: Security-relevant events (sign-in success/failure, denied access,
  sign-out, import, publish, reindex, retract) MUST be audited with redacted
  metadata: no tokens, document content, or personal data beyond what is
  strictly needed to identify the actor and operation.
- **FR-008**: Administration and public surfaces MUST stay separated: no
  administration operation is reachable through the public API surface, MCP or
  the integrated assistant, and administration responses MUST NOT be publicly
  cached or indexed.

**Document management**

- **FR-009**: The owner MUST be able to import a new document or a new revision
  of an existing one from a UTF-8 Markdown or plain-text file, providing title,
  language (Spanish or English) and an optional source reference, within the
  limits and validation already defined by feature 006. If the owner omits the
  source reference, the system MUST record a neutral owner-upload provenance
  value rather than an empty or fabricated external source.
- **FR-010**: The owner MUST be able to review any revision: metadata, revision
  number, created/approved/indexed timestamps, publication state and content
  rendered as inert, sanitized text.
- **FR-011**: The owner MUST be able to publish, stage a reindex and retract
  using the existing lifecycle rules; each outcome (including not found,
  approval rejected, indexing rejected, publication rejected and conflict) MUST
  be shown distinctly, and success MUST be shown only after server confirmation.
- **FR-012**: Publish and retract MUST require explicit confirmation; duplicate
  submissions MUST NOT apply an effect twice.
- **FR-013**: The owner MUST be able to list documents with pagination, showing
  title, language, active publication and latest revision state, with loading,
  empty, success, recoverable error, unavailable and unauthorized states.
- **FR-014**: All business rules MUST remain in the existing lifecycle
  workflow; the administration transport only authenticates, authorizes,
  validates input, delegates and maps outcomes.

**Quality**

- **FR-015**: All manager UI copy MUST be available in Spanish and English via
  localization resources.
- **FR-016**: The manager MUST meet WCAG 2.2 AA expectations for keyboard use,
  focus management in confirmations, form labels, status announcements and
  contrast, and remain usable from narrow mobile to desktop widths.
- **FR-017**: The public portfolio, project API and MCP MUST keep working
  unchanged when administration is disabled, misconfigured or unavailable.

### Key Entities

- **Administrator identity**: the single owner allowed to administer; defined
  by configuration, not by a user database or self-registration.
- **Administrator session**: an authenticated, time-bounded server-recognized
  session; revocable on sign-out or expiry.
- **Audit event**: redacted record of a security or administrative operation:
  timestamp, operation, outcome, actor reference and target identifiers.
- **Knowledge document / revision**: existing feature 006 entities; this
  feature adds no new knowledge business rules.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: In automated tests, 100% of administration pages and operations
  reject anonymous, non-owner, expired-session and cross-site requests without
  executing any effect or leaking document data.
- **SC-002**: In a local environment, the owner can import, review and publish
  a synthetic document, and later retract it, entirely through the web manager
  in under 5 minutes and without any code change.
- **SC-003**: After retraction, the document is absent from public reads on
  the next request; after a failed publication attempt, the previous active
  publication remains available in 100% of tested failure scenarios.
- **SC-004**: Duplicate or concurrent submissions of the same mutation produce
  at most one effect in 100% of tested cases.
- **SC-005**: Automated accessibility checks report no violations on manager
  pages in both languages, and manual keyboard and mobile review is recorded.
- **SC-006**: Existing public pages, project API and MCP tests pass unchanged;
  required CI and coverage floors pass.

## Non-goals

- Embedding generation, semantic or hybrid retrieval, and the search explorer
  (separate features after T007–T008).
- Public MCP search/fetch tools and the integrated web assistant.
- Multiple administrators, roles, self-registration, password reset flows or
  visitor accounts.
- Editing document content in the browser (rich editor); a new revision is an
  upload.
- PDF, OCR, remote URL import or repository crawling.
- Analytics dashboards or visitor transcript review.
- Enabling the administration area in the hosted preview or production; that
  is a separate owner-approved release step.

## Assumptions

- There is exactly one administrator, the owner; access is granted by
  configuration and no account management UI is needed.
- The manager is part of the existing localized web application, served under
  a private path, and talks only to the existing backend, which owns
  authentication, authorization and the knowledge workflow (no business
  backend in the frontend).
- File limits, accepted formats, chunking and publication semantics are those
  of feature 006 (UTF-8 Markdown/plain text, up to 256 KiB).
- Listing documents requires a new read operation over existing data; any
  schema need for sessions or audit is decided in the plan.
- Idle session lifetime of 30 minutes and absolute lifetime of 8 hours are
  reasonable defaults, adjustable in the plan.
- This feature is verified locally and in CI only. The administration area
  stays disabled in every hosted environment until a separate, owner-approved
  release step configures the identity provider and database access there.
- The owner's GitHub account has two-factor authentication enabled.
- The identity provider's two-factor-status field confirms that 2FA is enabled;
  it does not assert that every OAuth session freshly challenged the second
  factor. Hosted activation remains blocked until authentication assurance is
  reviewed separately.
- Only synthetic documents are used in tests and fixtures.
