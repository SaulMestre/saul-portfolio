# Quickstart: Protected Administrator Access and Knowledge Document Manager

This guide covers local-only setup and deterministic CI verification. It does
not authorize a hosted deployment, production migration or release.

## Prerequisites

- Node.js 24, .NET SDK 11.0.100 and .NET 11 runtime.
- Docker for isolated PostgreSQL 18 + pgvector integration tests.
- A disposable local PostgreSQL database using the repository's existing
  knowledge verification script; never use production or the shared hosted DB.
- A local GitHub OAuth app configured for the callback
  `http://127.0.0.1:5080/signin-github`, with wildcard callback matching
  disabled. Its client secret is supplied only through the local process
  environment or .NET Secret Manager; never put it in a repository file.
- The owner's numeric GitHub user ID. Do not use login name/email as the
  authorization key.

## Start the isolated database and verify migrations

From the repository root:

```sh
dotnet restore backend/Portfolio.slnx --locked-mode
dotnet tool restore
bash scripts/verify_knowledge_database.sh
bash scripts/verify_knowledge_database.sh -- dotnet test backend/Portfolio.slnx --no-restore
```

The test database is disposable and isolated. Confirm the new migration applies
cleanly and re-applies without data loss. Never run `EnsureCreated` or point
these commands at a hosted connection.

## Configure a local login

Set server-only environment values in the terminal that launches the API:

```text
Admin__Enabled=true
Admin__GitHub__ClientId=<local OAuth app client ID>
Admin__GitHub__ClientSecret=<local OAuth app client secret>
Admin__GitHub__OwnerUserId=<numeric GitHub user ID>
Admin__GitHub__CallbackUrl=http://127.0.0.1:5080/signin-github
Admin__FrontendOrigin=http://127.0.0.1:3000
Admin__DatabaseConnection=<disposable local database connection>
PORTFOLIO_API_URL=http://127.0.0.1:5080
```

Do not commit these values or print the client secret. Configure the GitHub
OAuth app to the exact callback above and allow only `read:user`. Do not enable
repository permissions or device flow. In the actual GitHub login response,
verify the granted scope is exactly `read:user` and the authenticated user
response explicitly has `two_factor_authentication: true`; missing/false
values must deny login.

Use the same loopback hostname (`127.0.0.1`) for API and frontend so the
host-only cookie is sent only to the intended loopback host. Local HTTP is only
for development; any hosted environment requires HTTPS and a separate
owner-approved authentication-assurance review.

## Current implementation checkpoint

Tasks T001–T032 provide the default-disabled configuration, administration
schema, GitHub OAuth sign-in, bounded server-side sessions, session inspection,
logout, localized private shell, document import/review, protected lifecycle
operations, the paginated document list, threat model and synthetic browser
journeys. The exact final verification results and unavailable PostgreSQL/
OAuth checks are recorded in
[`verification.md`](./verification.md).

## Exercise the owner flow

1. Start the API bound to loopback and the frontend bound to
   `127.0.0.1:3000`.
2. Open `/es/admin/login` and sign in through GitHub. Verify that only the
   configured numeric owner ID with 2FA enabled reaches the manager.
3. Repeat with a second account, a disabled-2FA test response, a response
   missing `read:user` / `two_factor_authentication`, and one with an
   additional granted scope; all must be denied.
4. Import a synthetic `.md` or `.txt` file below 256 KiB. Confirm the returned
   revision opens for review and its content is displayed as inert text. An
   omitted source reference is recorded as `owner-upload`.
5. Publish a reviewed revision after confirming the action. Stage a reindex and
   verify that it remains a draft while the current publication stays active;
   publish the staged revision explicitly, then confirm document retraction.
6. Return to `/es/admin` or `/en/admin`; confirm document summaries show the
   active publication and latest revision separately, do not include content,
   and navigate forward/back with the cursor reflected in the URL.
7. Repeat the same idempotency key and payload; confirm no second document,
   revision or lifecycle effect is created. Reuse it with changed content;
   confirm conflict.
8. Sign out, replay the prior cookie, test idle/absolute expiration and submit
   a mutation without antiforgery or from a disallowed Origin; all must fail.
9. Confirm the public project API and MCP continue to work and do not reveal
   admin records, drafts, content or audit data.

## Automated checks

Run the locked frontend commands from `frontend`:

```sh
npm ci
npm run format:check
npm run lint
npm run typecheck
npm run test:coverage
npm run build
npm run test:e2e
```

Run the backend and database integration tests with the repository script
above. Verify existing API, MCP and knowledge lifecycle tests remain green;
the constitution's 85% per-frontend-metric and backend executable-line floors
remain binding. Do not use real OAuth credentials in CI: use test
authentication and HTTP handler substitutes.

## Expected result

The eventual feature target is for the local owner to complete the documented
lifecycle with strong backend authorization, revocable bounded server-side
sessions, CSRF and replay protection, redacted audit events, Spanish/English
accessible UI and no change to public MCP or project behavior. The local implementation includes owner authentication, the private shell and
the document lifecycle. The admin feature remains disabled by default; a successful local check is not
evidence that hosted authentication meets the constitution's MFA assurance
gate.
