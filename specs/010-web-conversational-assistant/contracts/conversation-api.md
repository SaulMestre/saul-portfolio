# Conversation HTTP Contract

This contract is proposed for owner review. The feature remains disabled by default and does not persist visitor conversations.

## `GET /api/conversations/status`

Return only whether the assistant can accept a conversation. Availability requires the enabled flag, a valid proxy token, trusted peer metadata and a language-model provider that resolves from configuration:

```json
{
  "available": false
}
```

Incomplete provider/proxy-auth configuration, disabled configuration, unavailable dependencies or missing trusted peer metadata return `available: false`; no provider, secret, database or internal error details are exposed. The browser requests this status through the same-origin Next.js proxy and does not enable message submission unless it receives `available: true`.

## `POST /api/conversations/messages`

Submit one visitor message or a follow-up.

### Request

```json
{
  "requestId": "f4d859ed-1ee5-4f85-9e95-7e6a63710c90",
  "conversationId": null,
  "locale": "en",
  "message": "What projects use PostgreSQL?"
}
```

| Field | Requirement |
|---|---|
| `requestId` | Required UUID; repeated ID in the same live session returns the same completed response without regenerating. |
| `conversationId` | Optional server-issued UUID; absent creates an ephemeral session. |
| `locale` | Required `en` or `es`. |
| `message` | Required, non-whitespace, at most 1,000 characters. |

### Supported response

```json
{
  "conversationId": "c1fd117d-1c96-4224-9f31-b552541ab0e8",
  "requestId": "f4d859ed-1ee5-4f85-9e95-7e6a63710c90",
  "outcome": "supported",
  "answer": "The published portfolio information describes ...",
  "sources": [
    {
      "id": "41bfbb03-0d0a-4a56-a0cf-31a66b08f04b",
      "title": "Synthetic approved project overview",
      "locale": "en",
      "url": null
    }
  ],
  "events": [
    {
      "type": "knowledge",
      "status": "supported"
    }
  ]
}
```

`answer` is at most 4,000 characters. `sources` contains no more than ten passages and the combined passage context used for generation is at most 16,000 characters.

`outcome` is one of `supported`, `insufficient_knowledge`, `out_of_scope`, `restricted`, or `unavailable`. Non-answer outcomes have a null `answer` (the frontend renders localized copy for the outcome) and an empty source list unless evidence was actually used. `url` is null until a safe canonical published-item route is implemented; never construct a link from private source references.

Event objects expose only approved public decisions such as scope, outcome and knowledge availability. They never contain rationale, chain of thought, raw prompts or document text.

### Error responses

Use the repository's Problem Details conventions with stable safe `type`/`code` values:

| Status | Error code | Meaning |
|---|---|---|
| 401 | `conversation.proxy_unauthorized` | The request is missing valid server-to-server proxy authentication. The browser-facing proxy maps this to a safe unavailable response. |
| 400 | `conversation.invalid_request` | Invalid locale, missing fields or invalid request ID. |
| 413 | `conversation.message_too_large` | Message exceeds the limit. |
| 404 | `conversation.session_expired` | Session is unknown, expired or reset. |
| 409 | `conversation.request_in_progress` | Another request is already changing this session. |
| 429 | `conversation.rate_limited` | Peer, conversation or global request-frequency limit reached. |
| 503 | `conversation.busy` | All configured live-session or generation slots are occupied; include `Retry-After: 5`. |
| 503 | `conversation.unavailable` | Feature disabled, provider missing or retrieval/generation unavailable. |
| 504 | `conversation.timeout` | Request exceeded its server timeout. |

Responses MUST NOT disclose provider errors, session-store details, internal prompts or whether a source ID exists privately. Honor HTTP request cancellation. Do not automatically retry generation.

## `DELETE /api/conversations/{conversationId}`

Reset the caller's ephemeral conversation state. Return `204 No Content` when removed. Unknown, expired and already-reset sessions return the same no-content result; no transcript or session existence is disclosed.

## Transport constraints

- Browser calls target the same-origin Next.js paths `GET /api/conversations/status`, `POST /api/conversations/messages` and `DELETE /api/conversations/{conversationId}`. Fixed Next.js route handlers forward only these methods/paths to the backend's matching conversation routes using the server-only configured API origin.
- The proxy validates the incoming browser origin/host, body size and path parameters; obtains peer identity only from trusted hosting-platform ingress metadata; strips browser-supplied forwarding headers; overwrites browser-supplied authorization with a bearer token from server-only `CONVERSATION_PROXY_TOKEN`; and sends the normalized peer address only with that authenticated request. It forwards only approved content/request headers and the `Retry-After` response header, never accepts a caller-selected backend URL, and propagates aborts. Missing proxy-token or trusted peer configuration fails closed (`available: false` for status and a safe unavailable response for operations). The browser never learns the backend origin or credentials.
- Backend conversation routes require the matching `ConversationProxy:SharedToken` setting and reject missing or invalid bearer credentials with 401. No cross-origin browser credentials are enabled.
- Enforce configurable defaults of 5 message submissions per conversation per minute, 10 conversation API requests per peer/IP per minute and 60 conversation API requests globally per minute. The API accepts peer identity only from the authenticated proxy after it has been obtained from trusted ingress metadata; it ignores caller-supplied or otherwise unvalidated forwarded-address headers. Peer addresses and limiter keys are not logged or persisted.
- No cookies, credentials, client-side persistent history or cross-origin credentials are introduced.
- Requests are bounded, non-streaming JSON in the initial version.
