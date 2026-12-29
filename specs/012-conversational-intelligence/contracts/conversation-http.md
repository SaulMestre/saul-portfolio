# Conversation HTTP Contract (proposed)

Extends [Feature 010 conversation API](../../010-web-conversational-assistant/contracts/conversation-api.md) and [events](../../010-web-conversational-assistant/contracts/conversation-events.md). Existing routes, request DTO, status, errors, reset, proxy authentication and limits remain authoritative.

## Negotiation

- Existing POST /api/conversations/messages with no `X-Portfolio-Conversation-Version` continues to use exact v1 response fields/events. Existing status route remains v1-compatible without new header.
- Opt-in header `X-Portfolio-Conversation-Version: 2` on status returns existing status plus `contractVersion: 2` and `streamingAvailable: boolean`; unknown version rejected with safe 400. A v2 client encountering legacy status without version uses v1. On POST, version 2 with Accept application/json returns v2 JSON; Accept text/event-stream selects SSE only when advertised. Unsupported requested stream is rejected before admission (406), allowing explicit JSON submission; never silently resend a request that may already be admitted. Proxy allows only these fixed version/Accept values and never trusts browser forwarded credentials/peer.
- v2 retains all v1 result fields, adding optional `sourceGroups`, `presentations` and `clarification` from presentation contract, only on negotiated v2. Absent optional fields render legacy sources/text. A malformed optional extension is discarded independently of validated core; unsupported discriminants never executed. For ambiguous subjects, preserve the v1 `insufficient_knowledge` outcome; v2 may add `clarification: "subject"` to request a localized UI prompt to identify the project (no generated clarification text). Older clients safely abstain. Keep strict validation of core and allowlisted extension DTOs. Error responses retain stable existing keys/status; v2 may add a safe `failureCategory` and bounded `retryAfterSeconds` (see below). Do not expose provider names/configuration details.
- Reset and status retain existing auth, ingress, request/response bounds and cancellation.

## SSE

Use UTF-8 text/event-stream over same-origin authenticated proxy POST (fetch readable stream, not EventSource GET). Cache-Control no-store; no buffering where supported. Same request body/ID and existing admission/timeout policy. Before admission, errors remain normal HTTP Problem Details. After headers, use bounded frames:

```text
event: progress
data: {"sequence":1,"stage":"retrieving"}

event: progress
data: {"sequence":2,"stage":"generating"}

event: result
data: {"sequence":3,"response":{"conversationId":"c1fd117d-1c96-4224-9f31-b552541ab0e8","requestId":"f4d859ed-1ee5-4f85-9e95-7e6a63710c90","outcome":"insufficient_knowledge","answer":null,"sources":[],"events":[]}}
```

The result contains the complete validated v2 JSON object. Stage enum retrieving, generating, validating; emit a stage only when actually started, at most once in monotonic order; skip unused stages. Existing trusted terminal decision events stay in response. Error after admission emits exactly one `failure` frame with sequence and safe Problem Details fields, category and optional retry hint. EOF without result/failure is interrupted; no partial answer; disconnect cancels downstream. Bound each frame by response limits; overall stream max three progress frames and one terminal frame, no raw model tokens/think traces. Duplicates or reset preserve existing session invariants. No second request automatically on stream failure.

## Safe failure policy

| Category | Meaning | Visitor behavior |
|---|---|---|
| rateLimited | Actual upstream or local rate limit | Localized wait/manual retry, safe hint if known |
| unavailable | Temporary upstream/service failure, including unclassified 503 | Retry manually if recoverable, no quota claim |
| timeout | Deadline exceeded | Manual retry; no partial commit |
| configuration | Authentication/configuration failure | Safe unavailable, no retry loop, operator diagnostic |
| invalidRequest | Deterministic validation/provider request contract error | Correct input if applicable, no blind retry |
| interrupted | Client disconnect or missing terminal frame | Explicit safe retry; same request ID semantics |

Existing local limiter response/status remains unchanged. Upstream categories map to existing public error status unless v2 contract explicitly distinguishes; no provider payload, exact secret, model prompt or raw exception. Retry hints only from trusted policy or validated numeric Retry-After, clamped to 1–300 seconds; absent if unknown. Manual retry uses existing request ID semantics, no automatic generation retry; max one generation per accepted attempt. Aggregated safe status/stage/timing/token counts only.
