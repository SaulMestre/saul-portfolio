# Quickstart (implementation handoff)

1. Review and approve spec, plan, contracts, evaluation and tasks. No implementation has started. Checkout `012-conversational-intelligence` in the local repository. Set the local ignored Spec Kit feature pointer (PowerShell):
   ```powershell
   git fetch origin
   git switch --track origin/012-conversational-intelligence
   Set-Content .specify/feature.json '{"feature_directory":"specs/012-conversational-intelligence"}'
   python .specify/scripts/python/check_prerequisites.py --json --require-spec --require-tasks --include-tasks
   ```
   If branch already exists locally, use `git switch 012-conversational-intelligence`. Keep local feature pointer out of Git.
2. Run `/speckit.analyze` if local workflow requires it, review results and confirm owner approval; then run `/speckit.implement` in VS Code. Execute tests first for each task group; don't mark tasks complete until verified.
3. Follow existing development instructions and workflows; run backend restore/build/test and coverage, frontend locked dependencies, format/lint/typecheck/test/build and Playwright where configured, and the Spec Kit verifier. Use existing repo commands rather than adding packages or secrets. No provider/remote setup required for deterministic tests.
4. Validate stories: synthetic project -> follow-up -> explicit switch -> more than six turns -> reference older topic -> reset; inspect source groups; desktop inline and panel + narrow keyboard flow; invalid view text fallback; MCP read-only search/fetch, unchanged catalog and no-App fallback; fake 429/503/config/timeout, cancellation and duplicate retry; old/new JSON and optional stream parity.
5. Record baseline/candidate benchmark, coverage metrics, actual test commands and failures in PR. For real host/provider/ingress smoke, obtain separate owner approval; use synthetic public material only. Never log or commit actual visitor messages, API keys, DB URLs, raw provider payloads or private prompts. No merge or deploy automatically.

## MCP verification status

- Protocol-level tests cover the four read-only tools, invalid arguments, withdrawal, missing or failing knowledge and operation without a language model.
- `search_knowledge` and `fetch_knowledge` return the same facts as text and structured content. They have no application view, so a host without MCP Apps loses nothing.
- **Not verified**: calls to the new tools from a real ChatGPT or Claude client. This needs separate owner permission (T052). Compatibility must not be claimed until host, version and date are recorded here.
- When semantic search is configured, each `search_knowledge` call uses one embedding request from the same provider quota as the website. If embeddings fail, both channels fall back to lexical search.

## Local verification record (2026-12-29, Windows)

| Command | Result |
|---|---|
| `npm run lint`, `npm run typecheck`, `npm run build`, `npm run build:mcp` | Passed |
| `npm run test:coverage` | Passed, 485 tests; every metric above the 85% floor |
| `npx playwright test` | Passed, 63 tests, including the detail panel at 1440 and 320 px with accessibility scans |
| Playwright performance and development configurations | Passed, 1 and 2 tests |
| `dotnet build backend/Portfolio.slnx --configuration Release` | Passed without warnings |
| `dotnet test backend/Portfolio.slnx` | 419 passed; 28 failed because they need the isolated PostgreSQL database |
| Event stream through a production Next.js server and a synthetic backend | Stages arrived one by one; a disconnect closed the backend request |

Pending in CI: the PostgreSQL suite, the backend coverage floor (78% locally without those 28 tests) and the reference MCP host check.

### Before enabling streaming

1. Deploy with `Conversation:StreamingEnabled` unset. The chat uses JSON.
2. With owner permission, enable it on a preview and send a synthetic question.
3. Confirm that the three progress events arrive at different times. If they arrive together, the ingress buffers them: disable the setting and record it here.
