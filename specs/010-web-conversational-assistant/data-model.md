# Data Model: Web Conversational Assistant

No persistent data model or database schema is introduced. These are transient application concepts only.

## Conversation Session

- **Purpose**: Server-owned context for one visitor's short-lived chat.
- **Fields**:
  - `ConversationId`: cryptographically random opaque identifier.
  - `CreatedAt`: server timestamp.
  - `LastActivityAt`: server timestamp used for idle expiry.
  - `Turns`: bounded ordered visitor/assistant turns.
  - `LastRequestId`: request identifier used to make a repeated in-session request idempotent.
  - `LastOutcome`: bounded latest response needed to return the same result for a retry.
- **Rules**:
  - Maximum six prior turns are available to generation.
  - Idle expiry is configurable, with a default of 20 minutes.
  - Process-local store holds at most the configured number of live sessions (default five). When full, new sessions are rejected without eviction; expired sessions are removed before admission.
  - Reset and expired identifiers return the same recoverable expired-session outcome.
  - Reset removes all session state. No data is written to a database, file, cookie or browser persistent storage.
  - A per-session gate permits at most one generation at a time and prevents concurrent turns from reordering or mutating state simultaneously.

## Conversation Turn

- **Purpose**: Validated visitor message or completed assistant outcome.
- **Fields**:
  - `TurnNumber`: server-assigned order within the session.
  - `Role`: `visitor` or `assistant`.
  - `Text`: visitor text or assistant answer.
  - `Outcome`: typed assistant outcome for completed assistant turns.
  - `SourceIds`: safe published passage IDs actually used.
- **Rules**:
  - `Text` is at most 1,000 characters for visitor turns and 4,000 characters for assistant turns.
  - Only validated completed outcomes enter the session history.
  - Raw turns are never logged or persisted.

## Published Evidence Item

- **Purpose**: A source passage supplied by the shared published-knowledge search capability.
- **Fields**:
  - `Id`: stable published passage ID.
  - `Title`: reviewed title.
  - `Locale`: `es` or `en`.
  - `Text`: published passage text.
- **Rules**:
  - Retrieval returns active published content only.
  - `Id` values are limited to the ten highest-ranked results; five are requested by default.
  - Aggregate `Text` is limited to 16,000 characters per request; an individual passage follows the existing knowledge chunk bound.
  - Original source references, private URLs, draft metadata and internal revision identifiers are not returned to the visitor.
  - A generated answer may cite only evidence IDs provided for the current request.

## Assistant Outcome

- **Field**: `Value`, one of `supported`, `insufficient_knowledge`, `out_of_scope`, `restricted`, `busy`, `request_in_progress`, `unavailable`, `expired_session`, `rate_limited`, or `invalid_request`.
- **Rules**:
  - `Value=supported` requires at least one active evidence reference and a validated answer of at most 4,000 characters.
  - No evidence or invalid provider output cannot be converted into a supported answer.
  - Public errors omit stack traces, provider messages and retrieval internals.

## Conversation Runtime Options

- **`MaximumConcurrentConversations`**: Validated limit from 1 to 20 for live sessions and concurrent generations across the entire assistant; default 5. Sessions waiting for the next message still occupy a slot.
- **`RequestTimeout`**: Validated duration from 1 to 60 seconds; default 20 seconds.
- **`SessionIdleTimeout`**: Validated idle duration from 1 minute to 24 hours after which a session is removed; default 20 minutes.
- **Rules**:
  - Each conversation may have only one generation in progress.
  - If the global generation limit is reached, new requests receive `AssistantOutcome.Value=busy` with retry guidance.
  - A busy admission slot is released on completion, failure, timeout or cancellation.
  - A same-session concurrent request receives `AssistantOutcome.Value=request_in_progress`.

## State Transitions

```text
New request -> validated -> session created or loaded -> policy/retrieval
  -> supported | insufficient_knowledge | out_of_scope | restricted
  -> completed turn stored in ephemeral session

New request -> global generation slots full -> busy + retry guidance
Live session -> generation already running -> request_in_progress

Any request -> invalid | rate_limited | unavailable | expired_session
  -> safe typed response; no successful turn is fabricated

Any live request -> cancelled/timeout
  -> operation stops where supported; no partial answer is committed as complete

Live session -> reset/idle expiry/process restart
  -> state removed or unavailable; a new conversation is required
```

## AI Provider Contracts (transient, provider-neutral)

- **`LanguageModelRequest`**: separately typed `Instructions`, `Locale`, bounded prior `Turns`, current `Question` and untrusted `Evidence` (`Id`, `Title`, `Text`). No tools.
- **`LanguageModelResult`**: either `Succeeded` with `Outcome` (`supported`, `insufficient_knowledge` or `out_of_scope`), `Answer`, `SourceIds` and `AiUsage`, or a failure with `AiProviderFailure.Kind`.
- **`AiUsage`**: non-negative `InputTokens` and `OutputTokens`.
- **`LanguageModelOptions`**: `Provider`, `Model`, `Endpoint`, `TimeoutSeconds` (1-120) and `Parameters`; all supplied by configuration.
- **`EmbeddingModelDescriptor`**: `ModelId`, `ModelVersion` and `Dimensions` (1-8192); two descriptors are compatible only when all three match exactly.
- **`EmbeddingRequest` / `EmbeddingResult`**: batch of 1-`MaximumBatchSize` non-empty inputs with `EmbeddingPurpose` (`document` or `query`); result carries the descriptor, one finite vector per input of exactly `Dimensions` values and `AiUsage`, or an `AiProviderFailure`.
- **`EmbeddingOptions`**: `Provider`, `Model`, `ModelVersion`, `Dimensions`, `Endpoint`, `TimeoutSeconds`, `MaximumBatchSize` and `Parameters`; independent of `LanguageModelOptions`.
- **Rules**: nothing here is persisted; incompatible descriptors yield `reindex_required` and are never compared.
