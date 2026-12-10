# Contract changes (proposed)

| Endpoint / UI | Behavior |
|---|---|
| Existing GitHub start/callback | Existing owner and token checks; creates only pending challenge on success, redirects to localized MFA route. |
| `GET /api/admin/auth/mfa/challenge` | Pending-only, no-store; returns expiry and antiforgery token (no owner authorization or secret). |
| `POST /api/admin/auth/mfa/verify` | Pending + antiforgery + exact origin; accepts only a six-digit string. On success consumes challenge and code, issues full server-side owner cookie; deterministic 400/401/403/429/503 failures without revealing credentials. |
| `/[locale]/admin/mfa` | ES/EN accessible code entry, numeric input mode, preserve leading zeros, no auto-submit surprise; bounded retries, expiry and recovery guidance. |
| Existing admin API and session | Require verified MFA marker/current credential version; pending/old sessions denied. Preserve all document request/response shapes. |
| Hosted proxy | Allow only fixed admin paths/methods and callback to configured backend. Do not forward arbitrary destination, spoofable forwarding headers or caller-provided proxy authentication. Public MCP unchanged. |

No enrollment or reset API, no admin functionality over MCP, no secret displayed in UI. Document summary status enum unchanged; its source becomes durable business state.
