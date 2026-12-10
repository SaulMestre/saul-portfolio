# Implementation Plan: Protected Administrator Access and Knowledge Document Manager

**Branch**: `007-admin-knowledge-manager` | **Date**: 2026-12-07 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification at [spec.md](spec.md)

## Summary

Add a local/CI-verifiable, single-owner administration surface to the existing
ASP.NET Core and Next.js application. GitHub OAuth is the sole sign-in path:
the backend verifies the configured immutable GitHub user ID and the explicit
`two_factor_authentication` boolean from `GET /user` using only the `read:user`
scope. It immediately discards/revokes the provider token, then creates a
bounded server-side session. Protected, localized pages delegate document
import, review, publication, reindexing and retraction to the existing
Application workflow. No hosted environment is enabled by this feature.

The GitHub API exposes whether the account has 2FA enabled, but OAuth does not
provide an assurance claim that the current session freshly challenged a second
factor. Local-only exposure avoids claiming stronger hosted authentication;
hosted activation remains a separate owner-approved security decision.

## Technical Context

**Language/Version**: C# 15 / .NET 11 using SDK 11.0.100; TypeScript 5.9,
React 19, Next.js 16

**Primary Dependencies**: Existing ASP.NET Core OAuth, cookie authentication,
antiforgery, rate limiting, EF Core 11, Npgsql 11.0.0, PostgreSQL provider and
existing frontend dependencies. No new runtime or frontend dependency is
planned.

**Storage**: Existing PostgreSQL 18 database with pgvector 0.8.7. Add a
dedicated `administration` schema for server-side sessions, idempotency and
redacted audit events. Existing knowledge documents, revisions and chunks
remain authoritative.

**Testing**: xUnit API/application/integration tests against isolated
PostgreSQL 18 + pgvector; Vitest/Testing Library and Playwright for localized
web flows and accessibility. GitHub OAuth is replaced by a deterministic test
handler in CI; routine CI uses no provider credentials or paid calls.

**Target Platform**: Existing ASP.NET Core API and localized Next.js app.
Feature is disabled by default and is exercised on loopback locally and in CI.
No hosted deployment or provider configuration is part of this feature.

**Project Type**: Existing monorepo web application plus API.

**Performance Goals**: Paged document lists and bounded review/import requests;
no remote provider calls after successful sign-in. Keep the public site's
existing request limits and response behavior unchanged.

**Constraints**:
- One configured owner; authorize by immutable numeric GitHub user ID, never
  login name or email.
- Require the GitHub `read:user` scope only and an explicit 2FA boolean; fail
  closed if additional/missing scopes, a missing/false/malformed field or a
  different numeric user ID is returned.
- Never persist/log OAuth access tokens, source document content, IP addresses
  or provider response bodies. Persist only minimized session, idempotency and
  audit metadata.
- Store auth tickets server-side; use HttpOnly, SameSite cookies, anti-CSRF,
  strict origin allow-listing, bounded sessions and rate limits.
- No unauthenticated admin endpoint, public MCP exposure, secret in Git, or
  automatic migration on application startup.
- The current API sets a 64 KiB Kestrel request-body limit. The bounded 256 KiB
  source upload requires a narrowly reviewed body-limit change that preserves
  the 64 KiB cap for existing public-read routes.

**Scale/Scope**: One administrator; bounded, paginated document/revision views;
one API host and one frontend; no multi-tenant identity, visitor accounts,
search explorer, embeddings, retrieval or chat generation.

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle | Gate result | Plan consequence |
|---|---|---|
| I. Public by design, private by default | PASS | No secrets, real documents, visitor transcripts or private content in the repository. Credentials are environment-only. |
| II. English engineering language | PASS | Specs/contracts/code in English; all user-facing manager strings in Spanish and English resource entries. |
| III. Specification-driven scope | PASS | Approved feature spec precedes implementation; tasks follow plan and owner approval. Hosted enablement is explicitly excluded. |
| IV. Boundaries and single source of truth | PASS | Frontend calls API; API authenticates and maps outcomes; Application composes lifecycle; Infrastructure owns PostgreSQL. MCP/public readers remain read-only. |
| V. Secure, typed, explicit failure | PASS | Strict C#/TypeScript, request validation, cancellation, typed results and safe Problem Details; no fake success or swallowed failures. |
| VI. Feature-oriented frontend | PASS | Admin UI is isolated under `frontend/src/features/admin` and localized routes, with server data owned by the backend. |
| VII. API/data security | PASS | Versioned additive migration, least-privilege queries, CSRF/origin checks, request limits, no-store responses, exact CORS origins, rate limits. |
| VIII. Grounded AI | PASS | No assistant, provider generation, private retrieval or knowledge exposure is added. |
| IX. Identity, privacy and security | CONDITIONAL PASS | GitHub user profile explicitly reports enabled 2FA; OAuth does not attest a fresh MFA challenge. Feature remains local/CI-only. Hosted access is blocked pending a separate assurance review. |
| X. Accessibility and responsive UI | PASS | WCAG 2.2 AA checks, keyboard/focus behavior, status announcements and narrow-mobile layout are tested. |
| XI. Localization and SEO | PASS | Spanish/English UI resources; private pages noindex/no-store; content language remains metadata. |
| XII. Tests and quality gates | PASS | Critical auth, publication, cancellation, CSRF, concurrency and DB behavior tested; existing 85% coverage floors remain. |
| XIII. Performance and operations | PASS | Bounded payloads and pagination; public service remains operational when administration is disabled or misconfigured. |
| XIV. Git governance | PASS | Feature branch and reviewable PR; no push, merge, or deploy by this plan. |
| XV. MCP interoperability | PASS | No MCP management tools; public read-only MCP behavior remains unchanged. |

**Gate decision**: Proceed for local/CI implementation. Do not enable the
administrator surface on a network-reachable hosted environment under this
plan. GitHub 2FA status is verified, but a fresh second-factor authentication
assurance signal is not provided to this OAuth client. This is a documented
release gate, not a claim that the hosted MFA requirement has been met.

## Project Structure

### Documentation (this feature)

```text
specs/007-admin-knowledge-manager/
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   ├── admin-api.md
│   └── admin-ui.md
├── checklists/
│   └── requirements.md
└── tasks.md              # Phase 2, generated after plan approval
```

### Source Code (repository root)

```text
backend/src/Portfolio.Api/
├── Administration/
│   ├── AdminAuthentication.cs
│   ├── AdminEndpoints.cs
│   ├── AdminKnowledgeImportEndpoints.cs
│   ├── AdminKnowledgeLifecycleEndpoints.cs
│   ├── AdminKnowledgeListEndpoints.cs
│   ├── AdminOptions.cs
│   └── AdminRequestSecurity.cs
└── Program.cs

backend/src/Portfolio.Application/Administration/
├── IAdminIdempotencyStore.cs
└── AdminCommandCoordinator.cs

backend/src/Portfolio.Application/Knowledge/
├── KnowledgeDocumentWorkflow.cs
├── IKnowledgeDocumentStore.cs
└── operator query/import request/result contracts

backend/src/Portfolio.Infrastructure/Knowledge/
├── PostgresKnowledgeDocumentStore.cs
├── KnowledgeServiceRegistration.cs
└── Persistence/
    ├── PortfolioDbContext.cs
    └── Migrations/

backend/src/Portfolio.Infrastructure/Administration/
├── PostgresAdminTicketStore.cs
├── PostgresAdminAuditStore.cs
├── PostgresAdminIdempotencyStore.cs
└── Persistence/                 # administration schema rows and mapping

backend/tests/Portfolio.Tests/
├── AdminAuthenticationTests.cs
├── AdminEndpointTests.cs
├── AdminPersistenceTests.cs
└── KnowledgeAdminWorkflowTests.cs

frontend/src/app/[locale]/admin/
├── page.tsx
├── login/page.tsx
└── documents/[documentId]/revisions/[revisionId]/page.tsx

frontend/src/features/admin/
├── api/
├── components/
└── *.test.tsx

frontend/src/localization/messages.ts
```

**Structure Decision**: Keep the existing modular monolith and composition
root. The API owns GitHub OAuth, authorization, CSRF, rate limiting and
protected `/api/admin` endpoints. Application owns document list/import/review
and lifecycle orchestration. Infrastructure implements store and session/
audit persistence using the existing database and EF migration stream.
Frontend owns localized presentation and calls only the API. No new project,
service, provider SDK or direct browser database/provider access.

The Infrastructure `PostgresAdminTicketStore` implements the application
session-store port and remains independent of ASP.NET Core. The API's
`AdminTicketStoreAdapter` implements ASP.NET Core `ITicketStore` and bridges
cookie authentication to that port; the composition root wires this adapter
as `CookieAuthenticationOptions.SessionStore`.

## Phase 0: Research Findings

Completed in [research.md](research.md). GitHub’s authenticated-user endpoint
returns the required 2FA flag under `read:user`; the backend must check that
the only requested/granted scope is `read:user` and verify the exact field value. The OAuth token is used only
to validate the profile and is never part of the admin session. The ASP.NET
Core OAuth handler supports PKCE; cookie authentication supports a server-side
ticket store; antiforgery plus SameSite and exact origin checks protect
cookie-authenticated mutations.

## Phase 1: Design

- [Data model](data-model.md): admin sessions, idempotent commands, redacted
  audit events and bounded document summaries.
- [API contract](contracts/admin-api.md): private auth and document endpoints,
  typed errors, scopes, limits and security headers.
- [UI contract](contracts/admin-ui.md): localized routes, user states and
  accessibility/interaction behavior.
- [Quickstart](quickstart.md): local GitHub OAuth setup with placeholders and
  deterministic CI validation.

## Security, Resilience and Deployment

1. **Identity**: Use ASP.NET Core’s generic OAuth handler against GitHub’s
   authorization/token endpoints with PKCE S256, state/correlation validation,
   an exact loopback callback and `allow_signup=false`. Request only
   `read:user` and no other scope. Parse only numeric `id`, `login` and
   `two_factor_authentication`; discard all other profile data. Verify the
   configured owner ID, explicit `true` 2FA field, and exact granted scope. Any
   missing/invalid result fails closed. On every callback outcome after token
   issuance, revoke the single OAuth token; issue no session if revocation
   fails. Never revoke the whole app grant.
2. **Session**: Issue a separate authentication cookie only after all checks.
   The cookie contains a random opaque session key, not the GitHub token or
   private profile. A PostgreSQL-backed `ITicketStore` stores protected tickets
   in the administration schema, allowing immediate server-side logout and
   revocation. Idle lifetime is 30 minutes and absolute lifetime 8 hours;
   sliding renewal never extends the absolute limit. The authentication cookie
   is HttpOnly and SameSite=Lax; OAuth correlation cookies retain the handler's
   protocol-compatible settings. Cookies are Secure on HTTPS. Development
   loopback may use HTTP; hosted use requires HTTPS.
3. **Transport**: Map admin operations under a separate `/api/admin` route
   group. Require authorization at every endpoint; GET does not change state.
   Add antiforgery tokens to every mutation and validate the exact configured
   frontend Origin. If browser and API origins differ, allow only that origin
   with credentials; no wildcard. Set `Cache-Control: no-store` and
   `X-Robots-Tag: noindex, nofollow`. Public MCP and project endpoints never
   use admin contracts or return private document content.
4. **Feature activation**: `Admin:Enabled` defaults false. If disabled or
   incomplete, admin routes fail with a stable unavailable response and a
   sanitized operational log; public health, project pages, API and MCP remain
   available. The feature adds local configuration guidance only. Do not set
   hosted variables, create a hosted OAuth app, run a hosted migration, or
   request a deploy.
5. **Persistence**: Add `administration` schema tables through a versioned
   additive EF migration in the existing `PortfolioDbContext` history. Store
   opaque ticket sessions, idempotency keys and redacted audit events only.
   Keep document bodies and provider tokens out of these tables. Migration
   tests use the isolated PostgreSQL 18/pgvector harness; no startup migration.
6. **Workflow**: Add bounded list and revision operations to the existing
   `IKnowledgeDocumentStore` and lifecycle Application contracts. API handlers
   map typed outcomes and do not duplicate approval/index/publication rules.
   Import uses the existing 256 KiB UTF-8 importer; when source reference is
   absent, record a fixed neutral owner-upload provenance value. Display
   source Markdown as plain text, never executable HTML.
7. **Duplicates and races**: Require a high-entropy request idempotency key on
   every mutation. Persist actor, operation, request fingerprint and final
   result with a unique key; same-key/same-request replays return the original
   result, while same-key/different-request conflicts. In-progress concurrent
   duplicates cannot execute a second workflow. Use database state/row
   constraints for cross-tab conflicts and test concurrent operations against
   PostgreSQL.
8. **Audit and privacy**: Persist redacted events for sign-in success/failure,
   denied access, logout and document mutations. Fields: UTC time, stable
   numeric owner ID, operation/outcome, request ID, and optional document/
   revision ID. Never store username except if needed as a transient display
   claim; never store IP, OAuth token, callback payload, request body, filename
   or document content. Set a 90-day retention default; prune expired audit
   rows during bounded maintenance/administrative requests. Provider and
   database exception details remain server-side.
9. **Limits**: Preserve 64 KiB on current public read endpoints. The API’s
   current global Kestrel request limit cannot accept a 256 KiB upload. Raise
   the host ceiling only to the bounded admin envelope (256 KiB file plus
   multipart framing) and enforce 64 KiB independently on existing public
   routes and a strict total-size cap on upload, including chunked requests.
   Reject non-UTF-8, empty, unsupported-extension, oversized and overlong
   metadata before persistence.
10. **Verification**: Cover owner/non-owner/missing scope/false or missing 2FA,
    tampered OAuth state, PKCE, expired/revoked sessions, idle/absolute timeout,
    CSRF, wrong Origin, rate limits, disabled/misconfigured feature, duplicate
    and concurrent mutations, all expected lifecycle failures, audit
    minimization, DB role isolation, migration reapplication, public MCP/API
    regression, UI locales and accessibility. No live paid calls or real
    credentials in CI.

### Operational Release Gate

The owner's choice verifies that GitHub has 2FA enabled, but does not prove
GitHub challenged a second factor during every OAuth authorization. Hosted
activation is therefore outside feature 007. Before any internet-reachable
admin release, obtain owner approval for an authentication-assurance control
that meets constitution IX (for example a provider that asserts MFA in a
validated claim or a reviewed step-up mechanism), verify deployment TLS,
secrets, proxy/origin handling, database grants, rate limits, backup and
recovery, and run production-like security tests. This plan does not claim
hosted-MFA compliance.

## Constitution Check (Post-Design)

All gates remain **PASS for local/CI implementation**. Principle IX is
**CONDITIONAL PASS**: network-reachable activation is blocked because GitHub
OAuth does not provide a fresh-MFA assurance claim. No exception or waiver is
requested. The public API/MCP remain unchanged; no credentials, private
knowledge or personal visitor data enter the repository. Tests, localization,
accessibility, API boundaries, migration verification and 85% coverage floors
remain mandatory. No complexity violation or new dependency is proposed.

## Complexity Tracking

No constitution violations or unnecessary projects/services are proposed.
The additive administration schema is required for server-side revocation,
idempotency and auditable protected mutations; an in-memory or client-held
ticket would not meet FR-004. No standalone search explorer, embeddings,
retrieval or hosted deployment is included.
