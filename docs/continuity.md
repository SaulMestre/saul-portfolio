# Development Continuity

**Updated**: 2026-12-16

## Completed

- Owner approved feature 006 on 2026-12-16.
- Implemented the shared bounded lexical published-knowledge search/fetch Application capability in T008:
  - Normalizes Unicode and whitespace; validates Spanish/English locale, query length and result limits.
  - Searches and ranks only the restricted `knowledge.published_chunks` view.
  - Enforces result/context bounds, cancellation and safe item projections without internal document/revision IDs or source references.
  - Added unit coverage and a PostgreSQL publication/ranking/isolation integration test.
- Kept semantic retrieval disabled; no embedding model/provider or public retrieval transport is configured.
- Prepared the proposed integrated web assistant feature 010 spec, plan, tasks, contracts, data model, research and quickstart. It includes the owner-directed same-origin Next.js proxy, five default global generation slots, configurable idle expiry, one generation per conversation, retry guidance, 5/10/60 conversation/peer/global request limits, server-to-server proxy authentication and trusted-peer fail-closed behavior. Assistant implementation remains blocked until the proposal is approved.
- Reconciled feature 010's rate-limit and direct-backend-auth decisions across the spec, plan, tasks, research, HTTP contract and quickstart; the 39 tasks are sequential and checklist-format valid. The specification remains proposed and awaits joint owner review.

## Partially Complete / Pending

- T009 remains pending. It requires an owner-reviewed bilingual evaluation dataset and thresholds before comparison, and T007's embedding provider/model approval. No provider, cost, private knowledge or test threshold has been invented.
- T011–T012 remain pending: no public MCP search/fetch transport, canonical item URLs, deployment or host verification was added.
- T014 is specified in feature 010 and awaits the owner's joint review of its spec, plan and tasks.
- T013 search explorer and T015 project-catalog projection remain separate follow-up work.

## Decisions and Constraints

- Do not access Render, hosted databases or remote configuration. Do not create or execute migrations, deploy, enable administration, configure real OAuth/provider credentials or make paid calls.
- Use only synthetic fixtures. Public retrieval and the integrated assistant remain disabled.
- Feature 010 proposes a server-only shared proxy token from environment configuration and trusted hosting-ingress peer metadata; neither is configured here. Missing proxy auth or peer metadata keeps the assistant unavailable.
- Lexical search uses PostgreSQL full-text ranking against the existing security-barrier published view. Semantic retrieval requires measured benefit and separate owner approval.
- Conversation state, provider choice, generation, spending and persistence are covered in proposed feature 010; no assistant code was implemented in this work.

## Relevant Files

- `backend/src/Portfolio.Application/Knowledge/IPublishedKnowledgeReader.cs`
- `backend/src/Portfolio.Application/Knowledge/PublishedKnowledgeQueries.cs`
- `backend/src/Portfolio.Infrastructure/Knowledge/PostgresPublishedKnowledgeReader.cs`
- `backend/src/Portfolio.Infrastructure/Knowledge/KnowledgeServiceRegistration.cs`
- `backend/tests/Portfolio.Tests/PublishedKnowledgeQueriesTests.cs`
- `backend/tests/Portfolio.Tests/KnowledgePersistenceTests.cs`
- `specs/006-knowledge-base/`
- `specs/010-web-conversational-assistant/`
- `docs/architecture.md`
- `README.md`

## Branch, Commit and PR

- Branch: `feature/knowledge-retrieval`
- Commits: none yet.
- Pull requests: none.
- No merge or deployment was performed.

## Verification

- `dotnet test backend/Portfolio.slnx --no-restore --filter "FullyQualifiedName~PublishedKnowledgeQueriesTests"` — passed, 8 tests.
- `dotnet format backend/Portfolio.slnx --no-restore --include backend\src\Portfolio.Application\Knowledge\IPublishedKnowledgeReader.cs backend\src\Portfolio.Application\Knowledge\PublishedKnowledgeQueries.cs backend\src\Portfolio.Infrastructure\Knowledge\PostgresPublishedKnowledgeReader.cs backend\src\Portfolio.Infrastructure\Knowledge\KnowledgeServiceRegistration.cs backend\tests\Portfolio.Tests\PublishedKnowledgeQueriesTests.cs backend\tests\Portfolio.Tests\KnowledgePersistenceTests.cs` — completed successfully.
- `dotnet format backend/Portfolio.slnx --verify-no-changes --no-restore --include backend\src\Portfolio.Application\Knowledge\IPublishedKnowledgeReader.cs backend\src\Portfolio.Application\Knowledge\PublishedKnowledgeQueries.cs backend\src\Portfolio.Infrastructure\Knowledge\PostgresPublishedKnowledgeReader.cs backend\src\Portfolio.Infrastructure\Knowledge\KnowledgeServiceRegistration.cs backend\tests\Portfolio.Tests\PublishedKnowledgeQueriesTests.cs backend\tests\Portfolio.Tests\KnowledgePersistenceTests.cs` — passed after formatting.
- `git diff --check` — passed; Git emitted only line-ending conversion warnings for four tracked C# files.
- `python .specify\scripts\python\check_prerequisites.py --json --require-spec --require-tasks --include-tasks` with `SPECIFY_FEATURE_DIRECTORY=specs\010-web-conversational-assistant` — passed; spec, plan and tasks are present.
- Task checklist validation — 39 tasks, sequential IDs, all formatted with paths.
- `python scripts\verify_spec_kit.py` — failed 30 assertions: one synthetic feature-workflow path assertion and 29 managed-file hash mismatches. Managed Spec Kit files were not edited.
- PostgreSQL integration test not run: the required local harness applies database migrations, which the owner prohibited for this work.
- Frontend tests, complete backend suite, coverage, CI and browser tests were not run; no frontend implementation was made.

## Recommended Next Steps

1. Review and approve the feature 010 spec, plan and tasks together before implementing the assistant.
2. Approve an embedding provider/model and the evaluation dataset/thresholds before T007/T009; then compare against the lexical baseline and keep semantic activation gated on recorded benefit.
3. Review the Spec Kit verifier failures separately; do not alter managed manifests or run migration-backed integration tests without explicit authorization.
4. After feature 010 approval, implementation and the required quality gates, prepare a coherent PR. Do not merge on the owner's behalf.

## Feature 010 Implementation Update

- Spec Kit verifier failures were Windows-only (CRLF working tree, short temp paths, local eature.json); fixed in commit 9f92c79 without weakening checks.
- Implemented provider-agnostic ILanguageModelProvider/IEmbeddingProvider ports, selector, conversation service, in-memory sessions, admission limits, API endpoints (bearer auth, trusted peer, rate limits, redacted metrics) and the frontend proxy/UI. Tests: see specs/010-web-conversational-assistant/verification.md.
- Production remains unavailable: no provider adapter or published-knowledge reader is registered. Semantic retrieval (006 T009) and real adapters stay pending.
- Open items: production reader wiring, ingress peer-header mechanism, shared limiter for multi-instance, PostgreSQL CI run.
- No merge, deployment, migration or real credential was used.

## Follow-up review candidate

The owner has approved feature 010 with provider-neutral boundaries and an actual five-live-conversation default. Session admission now rejects extra visitors without eviction; generation and session admission are distinct. The optional published-only reader has a dedicated connection setting and keyed data source isolated from administration. Rate limits are configurable. The assistant stays disabled without a real approved adapter. Full CI is pending; no hosted access, migrations or paid calls were performed. Remaining review items include first-message accounting, verified ingress trust, grounding across publication withdrawal, cost controls before paid activation and full browser/format verification.

## Provider extension (2026-12-16)

Owner requested real adapters and semantic retrieval. Gemini is the initial adapter candidate; both provider selections remain independent. Existing vector schema reused. New publication indexes reviewed passages when semantic mode is enabled. Existing content requires reindexing/republication. CI, bilingual evaluation, hosted grants and runtime activation are pending. No hosted changes or paid calls.
