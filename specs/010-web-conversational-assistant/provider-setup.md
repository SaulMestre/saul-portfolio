# Provider setup (candidate)

Set only server-side runtime configuration; never commit credentials. Generation and embeddings are independently selected. Gemini is the first adapter; another provider requires its own infrastructure factory, not changes to conversation or retrieval use cases.

| Setting | Value |
| --- | --- |
| Ai__Gemini__ApiKey | Credential in hosting secret configuration |
| Conversation__LanguageModel__Provider | gemini |
| Conversation__LanguageModel__Model | Currently available generation model ID |
| Conversation__Embeddings__Provider | gemini |
| Conversation__Embeddings__Model | Currently available retrieval embedding model ID |
| Conversation__Embeddings__ModelVersion | Operator-controlled model revision identifier |
| Conversation__Embeddings__Dimensions | Model-supported dimensionality |
| Knowledge__PublishedReadConnection | Dedicated published-view reader connection |
| Knowledge__SemanticEnabled | false until evaluation and permissions are verified |
| Conversation__Enabled | false until provider and proxy configuration is verified |

Use the existing same-origin proxy configuration. Apply only the required runtime role permissions on existing embedding tables through the approved database procedure (operator SELECT/INSERT and published reader SELECT on published views). No schema changes are introduced. Index existing approved documents by reindexing/republishing through the operator workflow; old generations remain isolated. When switching model, version or dimensions, reindex with the new generation before relying on semantic results. CI uses synthetic HTTP responses and an isolated PostgreSQL instance; real calls are not part of CI.

Before enabling semantic mode, review bilingual retrieval examples and record quality, no-answer behavior, latency and cost against the lexical baseline. Start with a small approved corpus and verify a single real conversation end-to-end before public exposure.
