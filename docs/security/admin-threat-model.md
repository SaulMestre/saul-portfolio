# Administrator Threat Model

## Status and scope

Feature 007 provides a single-owner document-management surface for local
development and CI. Administration is disabled by default. This model does not
approve a hosted deployment, OAuth configuration, database migration or
production release. Hosted activation remains blocked until the owner approves
an authentication-assurance control that proves a fresh second-factor
challenge.

The protected surface includes GitHub sign-in, the private Next.js routes,
`/api/admin` endpoints, PostgreSQL administrator/session/audit data, and
document revisions. Public portfolio routes and MCP tools are separate and
must never expose administrative sessions, drafts, content or audit events.

## Assets and trust boundaries

| Asset | Security requirement |
|---|---|
| Owner identity and session | Authorize by configured numeric GitHub ID; revoke and expire server-side |
| OAuth access token | Use only for profile verification, then revoke; never persist or log |
| Draft and published revisions | Return only to the authenticated owner; list summaries exclude content |
| Idempotency and audit records | Store minimized identifiers and stable outcomes, never request bodies or secrets |
| Public portfolio data | Keep public APIs and MCP read-only and independent of administration |

Trust boundaries:

1. The browser communicates with the Next.js application and the API. Browser
   state is untrusted; the server authorizes every protected request.
2. The API accepts GitHub's OAuth callback and validates state, PKCE, granted
   scope, configured owner ID and the explicit 2FA status before creating a
   session.
3. The API accesses PostgreSQL through the operator role. The public reader
   role cannot read the administration schema or private revision data.
4. Public HTTP and MCP consumers use published-only contracts and never receive
   administrator list, review or audit capabilities.

## Threats and controls

| Threat | Controls |
|---|---|
| Anonymous or non-owner access | Server-side owner policy on every endpoint; immutable numeric owner ID; protected Next.js routes are presentation guards only |
| OAuth state, callback or identity substitution | Authorization-code flow with PKCE S256 and state/correlation validation; exact callback; only `read:user`; explicit 2FA `true`; fail closed on missing/additional scope or malformed profile |
| OAuth token theft or retention | Token used only for profile verification and revoked before session creation; no token in session, database, logs or browser |
| Session theft or replay | Opaque HttpOnly host-only cookie backed by a server-side ticket; 30-minute idle and 8-hour absolute bounds; logout revocation; SameSite and HTTPS for hosted use |
| Cross-site mutation or duplicate effects | Antiforgery token, exact configured Origin, bounded request envelope, high-entropy idempotency key and persisted command outcome |
| Document/content disclosure | Owner authorization; content-free bounded summaries; review endpoint returns only the selected revision; no-store/noindex admin responses; no admin tools in public MCP |
| Uploaded markup or script execution | Strict UTF-8/size/extension validation; review content rendered as inert text; no Markdown or HTML interpretation |
| Resource exhaustion or probing | Separate sign-in/owner rate limits; page size capped at 50; request limits; stable not-found and unavailable responses without raw exception details |
| Database compromise or privilege expansion | Dedicated administration schema, server-side secrets, operator/public-reader role separation, redacted append-only audit events and no startup migrations |
| Persistence/provider outage | Safe `503 admin_unavailable`; errors are not presented as an empty list; public portfolio availability remains independent |

## Residual risk and release gate

GitHub's `two_factor_authentication` field confirms that 2FA is enabled on the
account. GitHub OAuth does not attest that the current authorization freshly
challenged a second factor. Therefore, the current mechanism is not sufficient
evidence for the constitution's hosted authentication-assurance requirement.
Do not enable administration on an internet-reachable hosted environment
without a separately reviewed provider assertion or step-up control, TLS,
proxy/Origin handling, least-privilege database grants, rate limits, backup and
recovery review, and production-like security tests.

Never put OAuth credentials, database connection strings, private documents,
visitor conversations or unpublished owner information in this repository.
Local credentials belong in process environment or .NET Secret Manager. The
test-only E2E API uses synthetic identities and content; it is not an
authentication implementation or production service.

## Verification expectations

- Keep identity, authorization, CSRF, Origin, rate-limit, session-revocation,
  idempotency, privacy and database-role tests in the backend suite.
- Run PostgreSQL tests only with the disposable local harness from
  `specs/007-admin-knowledge-manager/quickstart.md`; never point it at a hosted
  database.
- Run the browser journey against its loopback synthetic API, then verify the
  real API and PostgreSQL behavior separately with their dedicated tests.
- Revisit this model before any new administrator, role, provider, public
  retrieval capability or hosted activation is approved.
