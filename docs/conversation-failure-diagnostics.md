# Conversation failure diagnostics

The public API deliberately keeps `conversation.unavailable` generic. An HTTP
200 from the authenticated status route only means it returned a configuration
availability flag, not that PostgreSQL or either AI provider is healthy.
The request path performs the actual dependency calls.

## Investigate a failed request

In the backend application logs, search for `Conversation failure.` or
`Conversation unavailable before execution.` after a synthetic question.
The diagnostic contains only an internal stage and a bounded reason. It never
contains the request/session identifier, peer, question, evidence, answer,
provider payload, SQL, connection string, exception message or stack trace.
Do not enable sensitive EF logging or log raw provider responses.

| Stage | Meaning / next check |
| --- | --- |
| Before execution | Inspect the server-side enable flag, proxy token configuration, trusted peer configuration, model registration or read connection registration according to the reason. |
| LexicalSearch | Check the dedicated published read connection and the published chunks view. |
| SemanticSearch | Check the published embeddings view, pgvector operator/type, compatible embedding generation and dimensions. |
| Embedding | Check the configured embedding model, credentials, API access and response dimensions. A typed embedding failure retains the existing lexical fallback; it need not cause a 503. |
| LanguageModel | Check the configured generation model and provider access, quota, timeout or structured response according to the normalized failure kind. |
| ResponseValidation | The returned answer violated the server's response contract. |
| Request | The overall bounded request timed out. |

Database reasons distinguish permission, authentication, incompatible schema,
invalid data, query failure, transport failure and retrieval timeout where a
recognized exception is available. An unknown exception is recorded only as
`retrieval_failed`. Provider failures use the existing typed failure kinds.
No public response status, contract, fallback, permission or timeout changes.

For PostgreSQL, test with the actual restricted reader login against the
portfolio database, not the administrator or a different database on the
same instance. A successful CONNECT grant alone is not proof of view SELECT
permissions or working retrieval. For the embedding configuration, verify
the model identifier, version and dimensions match the published generation;
do not reindex, grant broader access, or change secrets without evidence.

After the owner approves a deployment, reproduce with a synthetic question,
check logs and confirm that a grounded response or appropriate abstention is
returned. Never copy raw secrets or visitor conversations into an issue.
