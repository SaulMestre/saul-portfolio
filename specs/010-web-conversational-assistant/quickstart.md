# Quickstart: Web Conversational Assistant

This guide is for the proposed implementation. It uses synthetic data and deterministic test adapters only.

## Prerequisites

- Node.js 24 and npm dependencies from the committed lockfile.
- .NET SDK 11 and restored solution dependencies.
- No database, migration, paid provider, credentials or remote service is required for conversation tests.

## Validation scenarios

1. **Disabled by default**: start the API and frontend without an approved assistant/provider configuration. The home shows the localized unavailable message; submitting a question is impossible and creates no conversation API request.
2. **Grounded answer**: run the API contract tests with synthetic published evidence and a deterministic generator. A supported response includes only supplied evidence IDs.
3. **Abstention and hostile evidence**: use empty results, unpublished-content exclusion and synthetic prompt-injection text. The application returns insufficient knowledge or a safe outcome and never follows document instructions.
4. **Session controls**: verify contextual follow-up, request idempotency, same-session concurrency rejection, cancellation, reset and expiry.
5. **Admission and recovery**: verify the default five live-session slots and generation slots, a configured override, busy/retry behavior, one generation per conversation, 5-per-conversation/10-per-peer/60-global request-frequency limits, configurable idle expiry and slot recovery after completion, failure and cancellation.
6. **Same-origin proxy and backend authentication**: verify status, message and reset through the frontend proxy; browser-supplied authorization/forwarding headers are stripped, missing proxy-token or trusted-peer configuration fails closed, and direct backend requests without the server-to-server bearer token are rejected. Also verify cross-origin requests, arbitrary paths/methods, oversized bodies and unapproved headers are rejected.
7. **UI access**: run frontend unit tests and the focused browser flow in Spanish/English, light/dark themes, keyboard-only operation and mobile/desktop viewports.
8. **Outage and abuse**: verify disabled/misconfigured provider, retrieval failure, timeouts, oversized input and rate limits return the documented safe outcome.

## Optional server-only configuration

`Knowledge:PublishedReadConnection` (environment variable `Knowledge__PublishedReadConnection`) selects the dedicated published-view reader. Supply only a least-privilege read-only database role; do not reuse the administrator connection. No connection is opened by the registration tests. Rate limit defaults are configurable through `Conversation:ConversationMessagesPerMinute`, `Conversation:PeerRequestsPerMinute`, and `Conversation:GlobalRequestsPerMinute`. Real configuration and activation remain deferred.

## Commands

From repository root, after the implementation has been approved and completed:

```powershell
dotnet test backend/Portfolio.slnx --no-restore --filter "FullyQualifiedName~Conversation"
cd frontend
npm run format:check
npm run lint
npm run typecheck
npm test
npm run test:e2e
```

Run the locked frontend formatter on changed files before pushing, as described in `docs/development.md`. The exact formatter archive procedure applies if npm registry access is unavailable.

Do not run database migration helpers or hosted database commands for this feature. The integration contract uses test doubles for retrieval and generation, so chat tests are independent of PostgreSQL.
