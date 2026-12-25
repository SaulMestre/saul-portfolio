# Conversational Assistant Threat Model

Scope: feature 010 (`/api/conversations/*`). The assistant is disabled by default and unavailable in production until a real provider adapter and a published-knowledge reader are registered.

## Trust boundaries

| Boundary | Control |
|---|---|
| Browser → Next.js | Same-origin route handlers only; origin/host, body size and path validation; no backend URL or credential reaches the browser. |
| Next.js → API | Server-only bearer token (`ConversationProxy:SharedToken`, at least 32 characters, compared in constant time). The normalized peer address travels only in `X-Portfolio-Conversation-Peer` on an authenticated request. |
| Application → provider | Only the project-owned `ILanguageModelProvider` / `IEmbeddingProvider` ports. Provider exceptions are translated to `AiProviderFailure`; messages are never surfaced. |
| Application → knowledge | Published, active passages only through `IEvidenceRetriever`. |

## Abuse cases and mitigations

| Abuse | Mitigation | Residual risk |
|---|---|---|
| Missing or forged proxy credentials | 401 before any other processing; missing token configuration fails closed. | Token compromise requires rotation. |
| Spoofed forwarded/peer headers | Peer is trusted only after bearer authentication; `X-Forwarded-For` is ignored; invalid peer values fail closed. | The default `cf-connecting-ip` is trustworthy only behind the Render/Cloudflare edge; verify it at deployment and configure the header for any other ingress. |
| Flooding | 5 messages per conversation, 10 requests per peer and 60 global per minute (in-process, bounded key set); 5 global generation slots; one generation per conversation; request timeout. | Limits are per instance; multi-instance deployments need a shared limiter. |
| Prompt injection in questions | Restricted-marker policy answers `restricted` without calling the provider and without recording the turn. | Heuristic policy; the provider contract still receives only bounded evidence. |
| Prompt injection inside published evidence | Evidence is passed as data; provider source ids must belong to the supplied evidence or the answer downgrades to insufficient knowledge. | Depends on provider adherence. |
| Secret or provider-detail leakage | Stable Problem Details codes; redacted metrics (outcome, locale, duration only); no content, session id, peer or token in logs. | None known. |
| Session enumeration | Unknown, expired, evicted and reset sessions are indistinguishable (404; reset always 204). | None known. |
| Memory exhaustion | Capacity of 1,000 sessions with idle expiry and LRU eviction, 6 stored turns, bounded message and answer sizes. | Busy rejection when every session is generating. |
| Fabricated answers in production | No provider factory is registered in production; deterministic providers exist only in the test assembly (architecture test). | None known. |
| Embedding mix-ups | `EmbeddingCompatibility` rejects vectors from different model id, version or dimensions. | Reindexing is a manual future step. |
