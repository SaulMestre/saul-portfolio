# Research: Protected Administrator Access and Knowledge Document Manager

**Date**: 2026-12-07
**Scope**: Local/CI-only authentication, protected document workflow and UI

## Decisions

### GitHub identity and 2FA verification

**Decision**: Use GitHub OAuth authorization-code login through the existing
ASP.NET Core OAuth handler. Request only `read:user` and no other scope; call
`GET /user`; parse only the authenticated user's numeric `id`, `login` and explicit
`two_factor_authentication` boolean. Compare the numeric ID with a server-side
configured owner ID and require exactly that scope plus boolean `true`. Reject
a missing field, insufficient/additional scope, mismatched owner or `false`
value. Never authorize using mutable login or email.

**Rationale**: GitHub's official authenticated-user API documents that OAuth
tokens require `read:user` (or broader `user`) for the private user response,
which contains `two_factor_authentication`. The documented field is a required
boolean in the private response and absent from the public response. The
specific minimum `read:user` scope avoids broader `user`, repository access
and email access. GitHub recommends using its immutable user ID instead of
handles or email for durable identity.

The private response includes other profile/account information as a side
effect of the required scope. The service must parse and discard those fields;
it must not store or log the full response.

**Alternatives considered**:

- `user` scope: rejected because the official docs identify it as broader than
  the minimum `read:user`.
- GitHub login name or email: rejected because either can change and the email
  is unnecessary.
- Trust an environment value claiming 2FA is enabled: rejected because it
  would not verify current provider state.
- Password, magic-link or custom MFA: rejected by the owner's decision and
  constitution's prohibition on custom password/cryptographic schemes.

### OAuth flow and token handling

**Decision**: Use authorization-code flow with PKCE S256, unguessable OAuth
`state`, framework correlation-cookie validation, exact callback and
`allow_signup=false`. Use `read:user` only. Validate that the only granted
scope from GitHub's response is `read:user`, and fail closed. Keep
`SaveTokens=false`; on every
callback outcome after token issuance, revoke only the temporary access token
using `DELETE /applications/{client_id}/token`. Do not create a session if
revocation fails. Do not revoke the full app grant.

**Rationale**: GitHub calls OAuth `state` and PKCE strongly recommended against
CSRF/code interception and explicitly supports PKCE S256. ASP.NET Core's
OAuth handler supports `OAuthOptions.UsePkce`. GitHub's REST documentation
shows a separate endpoint to revoke a single token and warns that deleting a
grant revokes all app tokens and removes the app authorization. Thus single
token revocation is least disruptive.

**Alternatives considered**:

- Device flow: rejected; the application is a web app, not a constrained
  device.
- Persist a GitHub access/refresh token: rejected; the token is not needed
  after sign-in and must never become part of the admin session.
- Delete the app grant after every login: rejected; it also removes the
  authorization grant and would force re-consent each time.

### Authentication assurance and exposure boundary

**Decision**: Treat the GitHub 2FA boolean as evidence that the owner's
GitHub account has 2FA enabled, not as evidence that GitHub freshly challenged
the second factor for every OAuth session. The application remains disabled
by default and is verified only on loopback and in CI. Hosted activation is a
separate owner-approved release gate requiring a documented assurance review.

**Rationale**: The REST field attests account configuration. The OAuth
authorization and user profile response do not provide an `acr`, `amr`,
authentication-time or other fresh-MFA assurance claim. The owner selected
GitHub sign-in and requested local/CI-only validation; do not make a stronger
claim than the provider response proves.

**Alternatives considered**:

- Assume `two_factor_authentication=true` means a fresh MFA challenge occurred
  on this OAuth session: rejected; the field only says the account has 2FA
  enabled.
- Enable administration in Render in this slice: rejected by the owner's
  explicit local/CI-only decision and the outstanding constitution IX gate.
- Switch to another identity provider now: rejected because it changes the
  owner's selected authentication approach; revisit only if hosted release
  requires it.

### Session and CSRF protection

**Decision**: Use ASP.NET Core cookie authentication with a PostgreSQL-backed
`ITicketStore`. The browser receives only a random session identifier. Persist
only a protected authentication ticket with the minimal owner identity and
time bounds. Logout removes the server-side ticket. Enforce 30-minute idle and
8-hour absolute lifetimes. Use an HttpOnly, SameSite=Lax authentication cookie,
Secure on HTTPS, and antiforgery tokens plus exact Origin validation on
mutations. Leave OAuth correlation-cookie SameSite settings compatible with
the provider callback.

**Rationale**: Microsoft's ASP.NET Core cookie authentication docs support
authentication without ASP.NET Core Identity. `CookieAuthenticationOptions`
has a `SessionStore`/`ITicketStore` option that sends only a session identifier
to the client, enabling server-side invalidation. The official antiforgery
guidance says HTTPS alone does not prevent CSRF, GET requests must not change
state, and SameSite should be defense in depth with antiforgery validation.

**Alternatives considered**:

- Self-contained encrypted cookie only: rejected because server-side logout
  and immediate revocation are required.
- Browser localStorage token or GitHub access token: rejected; reusable
  credentials must not be browser-accessible.
- ASP.NET Core Identity/password accounts: rejected; single external owner
  identity does not require user registration or locally managed credentials.
- In-memory ticket store: rejected for the required durable server-side
  revocation and host restarts; use the existing PostgreSQL database.

### Persistence, audit and idempotency

**Decision**: Add an `administration` schema in the existing PostgreSQL
database for ticket sessions, idempotency records and minimized audit events,
using the existing EF Core migration context. No automatic startup migration.
Keep the public knowledge reader restricted to published views. Administrative
data is unavailable to public MCP and public endpoints.

**Rationale**: Durable session invalidation, duplicate suppression and
redacted audit history must survive API process restarts. PostgreSQL and the
project's migration/test harness already exist; a new cache, service or
database is unnecessary. Existing knowledge revisions remain the sole source
of truth for document content.

### Backend framework baseline

**Decision**: Target .NET 11 with SDK 11.0.100 and use the matching EF Core,
Npgsql provider and `dotnet-ef` major versions. Keep the existing pgvector
provider where it remains compatible with the supported EF APIs.

**Rationale**: The repository's implementation environment has the .NET 11
SDK available and cannot provision the previously pinned .NET 10 SDK. The
owner approved updating the backend target, runtime images and locked
dependencies together. The existing backend and focused administration tests
compile and run under the selected SDK; PostgreSQL integration remains
verified by the isolated database harness in CI.

**Alternatives considered**:

- Client-only session or in-memory ticket store: rejected for restart
  persistence and cross-process consistency.
- Separate Redis/service/database: rejected as unnecessary infrastructure.
- Add admin data to public knowledge views: rejected; it violates least
  privilege and public/private separation.
- Keep OAuth tokens or document payloads in the audit log: rejected; audit
  records contain operation, outcome, owner ID, request ID and optional target
  IDs only.

### Upload and transport limits

**Decision**: Keep existing document validation and 256 KiB content limit.
Add a tightly bounded request envelope for the protected upload route and
preserve the current 64 KiB cap on existing public routes, including chunked
requests. Paginate listings with a fixed maximum page size and use explicit
stable error IDs.

**Rationale**: The current API configures a global 64 KiB Kestrel request
limit; an upload cannot work until the limit is raised for its bounded envelope.
Changing only the global cap would expand public request sizes unintentionally.
The endpoint and tests must preserve the public bound.

**Alternatives considered**:

- Raise the global request limit without route-specific enforcement: rejected
  because it changes existing public behavior.
- Increase the 256 KiB document cap: rejected as outside 006's approved
  ingestion contract.

## Official References

1. GitHub, [REST API endpoints for users — Get the authenticated user](https://docs.github.com/en/rest/users/users?apiVersion=2022-11-28#get-the-authenticated-user): `read:user` is required for OAuth app tokens to receive the private user response; it includes `two_factor_authentication`.
2. GitHub, [Scopes for OAuth apps](https://docs.github.com/en/apps/oauth-apps/building-oauth-apps/scopes-for-oauth-apps): `read:user` is profile read access; `user` is broader.
3. GitHub, [Best practices for creating an OAuth app](https://docs.github.com/en/apps/oauth-apps/building-oauth-apps/best-practices-for-creating-an-oauth-app): minimal scopes and immutable numeric user IDs; secure server-side client secrets.
4. GitHub, [Authorizing OAuth apps](https://docs.github.com/en/apps/oauth-apps/building-oauth-apps/authorizing-oauth-apps): state, PKCE S256 and callback practices.
5. GitHub, [REST API endpoints for OAuth authorizations](https://docs.github.com/en/rest/apps/oauth-applications?apiVersion=2022-11-28): delete a single token; deleting a grant revokes all the app's user tokens.
6. Microsoft, [Using external login providers with ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/social/?view=aspnetcore-11.0): external login provider configuration and server-side secret storage.
7. Microsoft, [Cookie authentication without ASP.NET Core Identity](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/cookie?view=aspnetcore-11.0): ASP.NET Core cookie middleware and API status behavior.
8. Microsoft, [CookieAuthenticationOptions.SessionStore](https://learn.microsoft.com/en-us/dotnet/api/microsoft.aspnetcore.authentication.cookies.cookieauthenticationoptions.sessionstore?view=aspnetcore-11.0): server-side ticket store sends a session identifier to the client.
9. Microsoft, [Prevent CSRF attacks in ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/security/anti-request-forgery?view=aspnetcore-11.0): use antiforgery and SameSite defense in depth; never mutate via GET.
10. Microsoft, [OAuthOptions.UsePkce](https://learn.microsoft.com/en-us/dotnet/api/microsoft.aspnetcore.authentication.oauth.oauthoptions.usepkce?view=aspnetcore-11.0): PKCE support exists in ASP.NET Core 11.
