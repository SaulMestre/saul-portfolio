# AI Provider Contracts

Provider-neutral Application ports (`Portfolio.Application.Ai`). Domain and Application never reference provider SDKs, types or exceptions; adapters live in Infrastructure and are selected by configuration.

## `ILanguageModelProvider`

```text
Task<LanguageModelResult> GenerateAsync(LanguageModelRequest request, CancellationToken cancellationToken)
```

- `LanguageModelRequest`: `Instructions`, `Locale`, `Turns` (bounded prior visitor/assistant text), `Question`, `Evidence` (`Id`, `Title`, `Text`; untrusted). No tool definitions.
- `LanguageModelResult`: success (`Outcome`, `Answer`, `SourceIds`, `Usage`) or `AiProviderFailure`.
- Adapters return a failure or throw `AiProviderException`; any other exception is converted by `AiProviderGuard` to `unavailable` without its message.

## `IEmbeddingProvider`

```text
EmbeddingModelDescriptor Model { get; }
int MaximumBatchSize { get; }
Task<EmbeddingResult> EmbedAsync(EmbeddingRequest request, CancellationToken cancellationToken)
```

- `EmbeddingModelDescriptor`: `ModelId`, `ModelVersion`, `Dimensions`.
- `EmbeddingCompatibility.Evaluate(stored, query)` returns `Compatible` only when all three descriptor fields match; otherwise `ReindexRequired`. Callers MUST NOT compare vectors across incompatible descriptors.
- `EmbeddingGenerator` splits inputs into provider-sized batches, validates vector count, dimensions and finite values, and honors cancellation.
- Nothing is persisted and no migration exists; changing to an incompatible model requires reindexing in a later approved feature.

## Failure kinds (`AiProviderFailureKind`)

`unavailable`, `timeout`, `rate_limited`, `invalid_request`, `invalid_response`, `misconfigured`. Retryability is a property of the kind. Messages, status codes and payloads from providers are never propagated.

## Configuration

| Key | Meaning |
|---|---|
| `Conversation:Enabled` | Default `false`. |
| `Conversation:LanguageModel:Provider` / `Model` / `Endpoint` / `TimeoutSeconds` / `Parameters:*` | Generation provider selection and parameters. |
| `Conversation:Embeddings:Provider` / `Model` / `ModelVersion` / `Dimensions` / `Endpoint` / `TimeoutSeconds` / `MaximumBatchSize` / `Parameters:*` | Independent embedding provider selection. |
| `Conversation:MaximumConcurrentConversations` | 1-20, default 5. |
| `Conversation:SessionIdleTimeoutMinutes` | 1-1440, default 20. |
| `Conversation:RequestTimeoutSeconds` | 1-60, default 20. |
| `ConversationProxy:SharedToken` | Server-only bearer token (at least 32 characters). |

A provider is added by implementing its adapter plus an `ILanguageModelProviderFactory` or `IEmbeddingProviderFactory` and registering the factory in Infrastructure. No business service, endpoint, MCP tool or frontend file changes.
