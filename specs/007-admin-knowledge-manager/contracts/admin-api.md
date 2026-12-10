# Private Administration API Contract

**Status**: Feature 007 contract. Authentication, document import/review,
protected lifecycle routes and the paginated document list are active for
local/CI use.

All endpoints are under `/api/admin`, distinct from `/api/portfolio` and
`/mcp`. Every endpoint is disabled by default and server-authorized.
Administration responses use `Cache-Control: no-store` and
`X-Robots-Tag: noindex, nofollow`. No endpoint is added to public MCP tools or
the public OpenAPI contract.

## Authentication

| Method and path | Access | Behavior |
|---|---|---|
| `GET /api/admin/auth/github` | Anonymous; feature enabled | Starts GitHub OAuth authorization-code flow with PKCE S256, `state`, only `read:user`, exact loopback callback and `allow_signup=false`; validates a fixed locale/return path |
| `GET /signin-github` | OAuth callback only | Validates state/correlation/PKCE, that the only granted scope is `read:user`, configured numeric owner ID and `two_factor_authentication=true`; creates only the owner session; redirects to the configured localized admin page |
| `GET /api/admin/auth/session` | Owner session | Returns only `{ authenticated, displayName }` and an antiforgery request token |
| `POST /api/admin/auth/logout` | Owner session + antiforgery token | Revokes the server-side ticket and returns `204` |

No email, GitHub token, full profile, claims dump, provider error or callback
payload is returned to the browser. OAuth failures redirect to one localized
generic failure state with a safe correlation ID; details are logged
redacted.

## Knowledge operations

| Method and path | Access | Request and result |
|---|---|---|
| `GET /api/admin/knowledge/documents?cursor=&limit=` | Owner session | Bounded page (default 20, maximum 50) of document summaries; no content |
| `POST /api/admin/knowledge/documents` | Owner + antiforgery + idempotency key | Bounded multipart import, max 256 KiB file plus framing; returns created document/revision IDs and status |
| `GET /api/admin/knowledge/documents/{documentId}/revisions/{revisionId}` | Owner session | Review metadata and raw content as a JSON string; frontend must render inert text |
| `POST /api/admin/knowledge/documents/{documentId}/revisions/{revisionId}/publish` | Owner + antiforgery + idempotency key | Runs existing review/approve/index/publish lifecycle; returns distinct confirmed outcome |
| `POST /api/admin/knowledge/documents/{documentId}/revisions/{revisionId}/reindex` | Owner + antiforgery + idempotency key | Stages a new draft revision; does not change current public publication |
| `POST /api/admin/knowledge/documents/{documentId}/retract` | Owner + antiforgery + idempotency key | Clears active publication through existing lifecycle; preserves revision history |

The import, revision-review, publish, reindex and retract endpoints are
implemented. The import route returns a confirmed document/revision identifier
pair and records the neutral `owner-upload` source reference when omitted.
The list route returns `{ items, nextCursor, previousCursor }`. Each item
contains `documentId`, `title`, `locale`, nullable `activeRevisionId` and
`activeRevisionNumber`, `latestRevisionId` and `latestRevisionNumber`,
`latestRevisionState` (`draft`, `approved`, `indexed` or `published`),
`publicationStatus` (`published`, `retracted` or `not_published`), `createdAt`,
`approvedAt` and `indexedAt`. It never returns document content or source
references. Retraction is reported only when there is no active revision and
the latest publish/retract audit event is a confirmed retraction.

`limit` is optional (20 by default) and accepts integers from 1 through 50.
`cursor` is an opaque URL-safe keyset position. The server validates its shape
and uses document creation time plus ID for deterministic forward/backward
navigation. Invalid or repeated query parameters return `400 invalid_request`;
a persistence failure returns `503 admin_unavailable`.

The frontend must confirm before publish and retract. A request key is generated
once per user submission and reused on retry. Completed same-key/same-payload
requests return the stored result; changed-payload reuse returns conflict;
concurrent in-progress duplicates never execute a second effect.

## Security and limits

- Authentication cookie is HttpOnly, host-only, bounded and contains only an
  opaque server-side session key.
- Every mutation sends an antiforgery token in a request header and passes
  exact `Origin` validation. `GET` endpoints do not mutate.
- CORS, when required for the local frontend/API origin pair, allows exactly
  the configured origin with credentials; no wildcard or arbitrary origin.
- Admin upload is capped at 256 KiB file content and a bounded total request
  envelope. Existing public-read requests retain their 64 KiB request cap.
- Sign-in and admin routes have separate rate-limit policies; unauthenticated
  login attempts are partitioned by peer, authenticated operations by owner.
- An unknown document/revision ID yields the same not-found response regardless
  of publication state.

## Error contract

Use Problem Details with a stable English `code` value and no raw exception,
provider body, stack trace or document text. The UI maps codes to localized
copy.

| HTTP | `code` examples | Meaning |
|---|---|---|
| 400 | `invalid_request`, `invalid_document` | Invalid metadata, encoding or format |
| 401 | `authentication_required`, `session_expired` | No valid owner session |
| 403 | `owner_only`, `csrf_rejected`, `origin_rejected` | Identity or request policy denied |
| 404 | `document_not_found`, `revision_not_found` | Unknown/unauthorized resource, indistinguishable |
| 409 | `operation_conflict`, `idempotency_conflict`, `operation_in_progress` | Stale state, conflicting revision, or duplicate mutation in progress |
| 413 | `request_too_large` | Request or file exceeds configured bound |
| 429 | `rate_limited` | Sign-in or operation rate limit reached |
| 503 | `admin_unavailable` | Feature disabled, incomplete local config, provider/db unavailable |

Lifecycle outcomes retain distinct codes for approval rejected, indexing
rejected, publication rejected and successful publication. A success response
is returned only after the backend confirms the corresponding state.
