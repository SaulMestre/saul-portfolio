# Quickstart and implementation verification

## Implementation status

The owner-approved Feature 012 implementation was merged in PR #52 on 2026-12-29. Required CI passed on both the PR head (`f64ccb9d8af820508d1b6444b00134e94a67121f`) and merge commit `b2f9546adb6e7b76949a773d7a9af8a80bc8cb86`. This records code and CI status, not a deployment.

## Project-frontmatter amendment

The owner approved implementation on 2026-12-30. The following scenarios are implemented and must still be run against isolated PostgreSQL before a hosted rollout.

Use a synthetic Markdown fixture matching [project-frontmatter.md](contracts/project-frontmatter.md):

1. Import a valid fixture and verify it creates only a draft; project list/detail HTTP, MCP and conversation presentation must not expose it yet.
2. Publish the draft and verify the same localized card is returned by HTTP, MCP and conversation presentation without changing application code or rebuilding.
3. Retract it and verify list, detail and presentation no longer expose it. The previous/current static fallback behavior must remain as specified.
4. Import ordinary Markdown and `.txt` documents without a project block; verify they remain importable knowledge documents and do not create cards.
5. Import malformed or invalid project metadata; verify `invalid_project_metadata` is returned and no draft is persisted. Attempt to publish a second active document with the same project ID and verify publication is rejected without disturbing the current card.
6. Run migration, read-role permission, parser-boundary, publication atomicity, retraction, HTTP/MCP and conversation integration tests against the isolated PostgreSQL fixture before any hosted migration.

## Validation scenarios

Use synthetic published projects to validate: initial project question -> contextual follow-up -> explicit topic switch -> reference to a topic older than six turns -> reset; inspect source groups; desktop inline view and detail panel plus narrow keyboard flow; invalid view text fallback; MCP read-only search/fetch and no-App fallback; fake 429/503/configuration/timeout, cancellation and duplicate retry; old/new JSON and optional stream parity.

## MCP verification status

- CI protocol tests cover the four read-only tools, invalid arguments, withdrawal, missing or failing knowledge and operation without a language model.
- The pinned MCP Apps reference host rendered the project App successfully in CI. The preview-container smoke also verified tool discovery, `list_projects`, matching HTTP/structured output and resource loading.
- **Not verified**: calling the new knowledge tools from a real ChatGPT or Claude client, using a real model, or streaming through the deployed ingress. T052 remains open; streaming stays disabled by default and no external-host compatibility claim is made.
- When semantic search is configured, each `search_knowledge` call uses one embedding request from the same provider quota as the website. If embeddings fail, both channels fall back to lexical search.

## Local verification record (2026-12-29, Windows)

| Command | Result |
|---|---|
| `npm run lint`, `npm run typecheck`, `npm run build`, `npm run build:mcp` | Passed |
| `npm run test:coverage` | Passed, 485 tests; every metric above the 85% floor |
| `npx playwright test` | Passed, 63 tests, including the detail panel at 1440 and 320 px with accessibility scans |
| Playwright performance and development configurations | Passed, 1 and 2 tests |
| `dotnet build backend/Portfolio.slnx --configuration Release` | Passed without warnings |
| `dotnet test backend/Portfolio.slnx` | 419 passed; 28 require the isolated PostgreSQL database and were unavailable locally |
| Event stream through a production Next.js server and a synthetic backend | Stages arrived one by one; a disconnect closed the backend request |

## Required CI verification

All jobs passed on PR #52 and again on merge commit `b2f9546adb6e7b76949a773d7a9af8a80bc8cb86` (Engineering checks run 187, plus secret scanning).

| Command/check | Result |
|---|---|
| `npm run format:check` | Passed with the locked formatter |
| `npm run lint` | Passed |
| `npm run typecheck` | Passed |
| `npm run test:coverage` | Passed; frontend coverage thresholds met |
| `npm run build` and `npm run build:mcp` | Passed |
| `npm run test:e2e` | Passed |
| `npx playwright test --config playwright.performance.config.ts` and `npx playwright test --config playwright.dev.config.ts` | Passed |
| `dotnet restore backend/Portfolio.slnx --locked-mode` | Passed |
| `dotnet build backend/Portfolio.slnx --no-restore --configuration Release` | Passed |
| `bash scripts/verify_knowledge_database.sh -- dotnet test backend/Portfolio.slnx --no-build --configuration Release --collect "Code Coverage;Format=Cobertura" --settings backend/coverage.runsettings --results-directory "${{ runner.temp }}/backend-coverage"` | Passed; complete PostgreSQL-backed suite and backend coverage gate met |
| `dotnet publish backend/src/Portfolio.Api/Portfolio.Api.csproj --no-restore --configuration Release --output "$RUNNER_TEMP/portfolio-publish"` | Passed |
| Pinned MCP Apps reference-host verification and preview-container MCP smoke | Passed |
| Spec Kit verification, dependency audits, secret scanning and quality-gate checks | Passed |

The local PostgreSQL-dependent tests and coverage limitation were resolved by the isolated database in CI; the local result above is retained for transparency.

### Before enabling streaming

1. Deploy with `Conversation:StreamingEnabled` unset. The chat uses JSON.
2. With separate owner permission, enable it on a preview and send a synthetic question.
3. Confirm that the three progress events arrive at different times. If they arrive together, the ingress buffers them: disable the setting and record it here.

## Amendment local verification record (2026-12-30, Windows)

| Command/check | Result |
|---|---|
| `dotnet build backend/Portfolio.slnx --configuration Release --no-restore` | Passed without warnings |
| `dotnet test backend/Portfolio.slnx --no-build --no-restore --configuration Release` with the four PostgreSQL-backed classes excluded | Passed; 441 tests |
| `npm --prefix frontend run lint` and `npm --prefix frontend run typecheck` | Passed |
| `npm --prefix frontend run test:coverage` | Passed; 487 tests; all four aggregate frontend metrics remain above 85% |
| `npm --prefix frontend run build` and `npm --prefix frontend run build:mcp` | Passed |
| Changed-file Prettier and .NET format verification | Passed |
| `python scripts/verify_spec_kit.py` and `git diff --check` | Passed |
| `scripts/verify_knowledge_database.sh -- ...` | Not run: Docker is unavailable on this machine; PostgreSQL migration, permission and lifecycle tests remain required in CI or an isolated Docker-capable environment |

The repository-wide frontend `format:check` also reports 51 pre-existing files
outside this amendment. Every changed frontend file passes the locked Prettier
version.
