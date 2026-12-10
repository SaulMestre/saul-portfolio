# Data Model: Protected Administrator Access and Knowledge Document Manager

## Scope and ownership

Knowledge documents and immutable revisions continue to be owned by feature
006 and `Portfolio.Application.Knowledge`. Feature 007 adds only the
administration support records and read-only summary contract needed to
operate that workflow. Provider tokens, full GitHub profiles, passwords,
visitor sessions and document copies are not new entities.

## Entities

### Administrator session

An authenticated, revocable server-side session for the single configured
owner.

| Field | Constraints |
|---|---|
| `SessionKeyHash` | Primary key; SHA-256 of a cryptographically random opaque cookie key |
| `ProtectedTicket` | Required binary payload; minimal owner claim and auth properties only |
| `IssuedAt` | UTC, required |
| `LastActivityAt` | UTC, required and advanced on valid activity |
| `IdleExpiresAt` | UTC, required; no more than 30 minutes after activity |
| `AbsoluteExpiresAt` | UTC, required; no more than 8 hours after issue |

Never persist the GitHub access token, OAuth state, full profile, email, IP
address, browser fingerprint or document content. Expired sessions are
rejected on read and pruned opportunistically. Logout removes the row. The
client cookie carries only the opaque session identifier and is HttpOnly.

### Idempotency record

Coordinates duplicate submissions for administrative mutations.

| Field | Constraints |
|---|---|
| `RecordId` | Primary key |
| `OwnerGitHubId` | Required stable numeric identity |
| `RequestKey` | Required random UUID; unique with owner ID |
| `Operation` | Stable English operation identifier |
| `TargetDocumentId` / `TargetRevisionId` | Optional IDs; validated against the operation |
| `RequestFingerprint` | Hash of canonical bounded metadata and content bytes; never content itself |
| `State` | `in_progress`, `completed`, or `failed` |
| `ResultCode` | Stable safe result identifier; nullable until terminal |
| `ResultDocumentId` / `ResultRevisionId` | Optional IDs; no source content |
| `CreatedAt` / `UpdatedAt` / `ExpiresAt` | UTC; expiry bounded to 24 hours |

Same owner/key/fingerprint returns the recorded outcome without a second
effect. Same key with a different operation or fingerprint returns conflict.
An in-progress duplicate cannot execute a second mutation. A stale in-progress
record is reconciled against persisted workflow state before retry, never
blindly re-executed. Expired terminal rows are removed by bounded cleanup;
expired in-progress rows remain reserved until reconciled and are never
reclaimed as a fresh operation.

### Audit event

Minimized append-only record of a security-relevant or document lifecycle
operation.

| Field | Constraints |
|---|---|
| `EventId` | Primary key |
| `OccurredAt` | UTC, required |
| `ActorGitHubId` | Required for authenticated actions; null only for anonymous sign-in attempts |
| `Operation` | Stable English operation identifier |
| `Outcome` | Stable English result identifier |
| `RequestId` | Optional correlation/idempotency UUID |
| `DocumentId` / `RevisionId` | Optional identifiers, not content |

Do not store tokens, OAuth callback payloads, content, source URLs, filenames,
email, IP, user agent, raw exceptions or full profile responses. Retain audit
events for 90 days by default; cleanup must be bounded and auditable. Events
are used to distinguish an explicit retraction from a document that has never
been published.

### Knowledge document summary

An Application response projection over existing documents/revisions, not a
new persistence entity.

| Field | Constraints |
|---|---|
| `DocumentId` | Stable ID from feature 006 |
| `Title` | From latest revision; bounded and plain text |
| `Locale` | `es` or `en` |
| `ActiveRevisionId` / `ActiveRevisionNumber` | Null if no active publication |
| `LatestRevisionId` / `LatestRevisionNumber` | Required when a document has revisions |
| `LatestRevisionState` | Derived from approval/index timestamps and active pointer |
| `PublicationStatus` | `published`, `retracted`, or `not_published`, derived from active pointer and latest lifecycle audit event |
| `CreatedAt` / `ApprovedAt` / `IndexedAt` | UTC where present |

Content is excluded from list responses and only returned by an authorized
revision-review response. Pagination is bounded; ordering is deterministic
(document created time descending, then ID descending) and uses a keyset cursor.
The opaque URL-safe cursor contains the document creation time, document ID and
traversal direction; it is a position marker, not an authorization token.
Responses provide `nextCursor` and `previousCursor` where another page exists.
Backward queries use the inverse keyset comparison and reverse their results
before returning them in the standard descending order.

### Knowledge revision review

An authorized projection of the existing immutable revision, including
`DocumentId`, `RevisionId`, `RevisionNumber`, `Title`, `Locale`,
`SourceReference`, `ContentHash`, `CreatedAt`, `ApprovedAt`, `IndexedAt`,
`IsPublished` and `Content`.
The UI renders content as plain text. It does not interpret Markdown or HTML.

## State and invariants

- Administrator session states are valid, idle-expired, absolute-expired and
  revoked. Expired/revoked states deny every protected request.
- Idempotency transitions `in_progress` to exactly one terminal result. A
  request key cannot be reused with a different canonical request.
- Audit events are immutable; allowed outcomes are stable, redacted codes.
- Knowledge lifecycle transitions remain those defined in feature 006:
  draft → approved → indexed → published; staging reindex creates a new draft;
  retraction clears active publication and preserves history.
- A retracted label is derived only when there is no active publication and
  the latest document lifecycle event is retract. Never infer retraction just
  from an absent publication pointer.
- No entity or projection may expose a private revision through public HTTP or
  MCP. Public reads continue to use feature 006 published-only views.

## Validation and indexes

- Numeric GitHub user ID is positive and matches the single configured owner.
- GitHub 2FA status and required scope must be explicitly present/true before
  creating a session.
- Request IDs are unique per owner; operation and canonical request hash must
  match on replay.
- Upload content follows the existing strict UTF-8, non-empty, 256 KiB limit,
  accepted `.md` / `.txt` extensions and metadata limits from feature 006.
- Lists have a default page size of 20 and a hard maximum of 50.
- List queries accept page sizes from 1 through 50 and never return document
  content, source references or chunk passages.
- Index session rows by idle/absolute expiry; idempotency by unique owner/key
  and expiry; audit by occurred time and document ID + occurred time for bounded
  history/status reads.

## Migration and access control

Add the `administration` schema and tables through a new additive migration in
the existing `PortfolioDbContext` migration sequence. Use synthetic
PostgreSQL 18/pgvector integration tests for clean apply, reapply, expiry,
uniqueness, concurrent duplicate commands, audit retention and role isolation.
No app-startup migration. Public reader credentials must have no access to the
administration schema; the operator API receives only required table
permissions. Hosted migration/release is not part of this feature.
