# Development

This is an application bootstrap, not a production portfolio. Toolchains:
Node.js 24.22.3 and .NET SDK 11.0.100 (.NET 11). The initial public shell uses
Spanish and English routes and is deliberately noindex. The current server
deployment mode allows locale redirection; static export remains a future
deployment decision. No database, paid API or secret is required.

## Local commands

```sh
cd frontend
npm ci
npm run dev
npm run format
npm run lint
npm run typecheck
npm test
npm run test:coverage
npm run format:check
npm run build
npx playwright install chromium
npm run test:e2e
```

Build the MCP UI before compiling the API, because the single HTML file is an embedded resource. Generated McpAssets is ignored; never commit the bundle.

```sh
cd frontend
npm ci
npm run build:mcp
```

From the repository root:
```sh
dotnet restore backend/Portfolio.slnx --locked-mode
bash scripts/verify_knowledge_database.sh -- dotnet test backend/Portfolio.slnx --no-restore
dotnet run --project backend/src/Portfolio.Api --no-restore -- --urls http://localhost:5080
```

GET http://localhost:5080/health reports the health of the running API only.

Set the server-only PORTFOLIO_API_URL to http://localhost:5080 when starting the web app to load the real catalog. Without this setting, the home shows an unavailable state. MCP endpoint: http://localhost:5080/mcp. OpenAPI contract: http://localhost:5080/api/portfolio/openapi.json. Update Projects/openapi.json with any project route or DTO change and run ProjectOpenApiTests; the contract is embedded in the API, not served from an external directory. For the official reference host, allow only its actual local origin using PublicPortfolio__AllowedOrigins__0=http://localhost:8080. Production host names/origins must be explicitly configured and reviewed; do not use a wildcard.

## Administrator document manager

Features 007 and 008 provide owner-only administration, disabled by default.
Feature 008 adds a pending GitHub OAuth session, portfolio-specific TOTP and
a fixed same-origin proxy for hosted readiness. Follow the
[feature 008 quickstart](../specs/008-admin-release-hardening/quickstart.md)
and [administrator threat model](security/admin-threat-model.md).
The feature 007 loopback setup remains applicable only with the additional MFA
configuration below. Never enable hosted administration until the independent
release gate passes.

Local API environment (in addition to the feature 007 variables):

```text
Admin__HostedMode=false
Admin__Mfa__Secret=<unique synthetic Base32 seed for local testing>
Admin__Mfa__CredentialVersion=1
Admin__AuditRetentionEnabled=false
```

Keep the authenticator seed and all OAuth/database credentials outside Git,
logs and chat. Configure the local authenticator out of band. The browser
must complete both GitHub OAuth and the fresh six-digit TOTP challenge before
document operations are authorized.

For a separately approved hosted release, provision these server-only
settings; keep `Admin__Enabled=false` until migration, grants, real OAuth/TLS,
security checks and owner sign-off are complete:

| API environment | Required setting |
| --- | --- |
| `Admin__HostedMode` | `true` |
| `Admin__FrontendOrigin` | Exact public HTTPS origin, no trailing slash |
| `Admin__GitHub__CallbackUrl` | Same public HTTPS origin plus `/signin-github` |
| `Admin__ProxySharedSecret` | Unique high-entropy secret, at least 32 characters |
| `Admin__Mfa__Secret` | Unique per-environment Base32 authenticator seed |
| `Admin__Mfa__CredentialVersion` | Positive monotonic credential version |
| `Admin__DatabaseConnection` | Dedicated operator role, encrypted transport |

| Frontend server environment | Required setting |
| --- | --- |
| `PORTFOLIO_ADMIN_ORIGIN` | Exact public frontend HTTPS origin |
| `PORTFOLIO_ADMIN_BACKEND_URL` | Fixed trusted backend origin, HTTPS or protected private network |
| `PORTFOLIO_ADMIN_PROXY_SECRET` | Same secret as the API proxy setting |

Keep public `PORTFOLIO_API_URL` independent. No admin credential may be
published through a client environment variable. Review durable ASP.NET
Data Protection key storage before deployment; it is not provisioned by this
feature. Test cookie handling and the real callback through the frontend,
direct API denial and public availability before activation.

`npm run test:e2e` starts a loopback-only synthetic admin API for browser tests.
It uses a deterministic test cookie and synthetic documents; it does not call
GitHub, exercise real authentication or validate PostgreSQL. Run the isolated
database tests separately with
`bash scripts/verify_knowledge_database.sh -- dotnet test backend/Portfolio.slnx --no-restore`.

Feature 005 adds a Release publish smoke test with the official basic-host pinned to ext-apps v2.0.4 commit 7af9a75da720b8a81be0f9aff47b25f75e9530ad. Build its unchanged host and sandbox source using the audited portfolio frontend dependencies and scripts/mcp_reference_host.vite.mts. Do not install the upstream monorepo dependencies. The test-only scripts/serve_mcp_reference_host.py serves fixed HTML and server-list routes on loopback ports 8080 and 8081 with a restrictive sandbox CSP. The script scripts/verify_mcp_reference_host.cjs requires the published API at localhost:5080, basic-host at localhost:8080 and its sandbox on port 8081, installed frontend Chromium and a MCP_REFERENCE_EVIDENCE output directory. It exercises the real embedded view. CI retains screenshots and service logs. This is not a real ChatGPT or Claude test.

## Bootstrap dependency locks

The initial lockfiles were generated by the bootstrap CI run 45638425898.
The regular CI workflow restores exclusively in locked mode. Update lockfiles
only through deliberate dependency changes, review their diffs, and rerun CI.
CI runs on Ubuntu 24.04 to support the pinned Playwright browser tooling.

## Spec Kit

Official Specify CLI v1.4.4, pinned to upstream commit
`c8133f463a586879e3af6dfd2864beb8995a8764`, generated the Copilot integration
with Python scripts in CI run 45655298305. The original archive SHA-256 is
`37c9977643f99ecc7c67f595e24d116c7dbe535f6f2e63223aa54de11ce878bb`.
The managed files are committed with their manifests and upstream MIT license.
The approved constitution is preserved. Project-specific template overrides
live under `.specify/templates/overrides/` rather than modifying managed files.
Tests are mandatory under the constitution.

To install the CLI locally (Python 3.11+ and uv required):

```sh
uv tool install specify-cli --from git+https://github.com/github/spec-kit.git@c8133f463a586879e3af6dfd2864beb8995a8764
specify version
python scripts/verify_spec_kit.py
```

Use Copilot's native skills: specify, clarify, plan, tasks, analyze, implement
and converge. Review the spec, plan and tasks before implementation. The owner
permits automatic skills and reviewed official extensions, with hook execution
announced; optional hooks require the normal choice, and sensitive operations
remain subject to authorization. No additional extension is installed here.
Do not install third-party extensions without review. The constitution and
repository instructions take precedence over generic templates. Do not
reinitialize the repository in place or overwrite the approved constitution.

The isolated Python workflow passed against the original generated archive.
CI now validates the committed manifests and exercises feature creation, plan
setup, task template resolution and missing-document failure behavior in a
temporary directory. Interactive Copilot invocation and actual extension hooks
have not been exercised in this environment. The committed integration passed the dedicated Spec Kit CI job in run 45802488317.

## Verification

Bootstrap PR #3 was merged after successful CI run 45653173663 and secret
scan 45653173649. Frontend and backend builds, locked dependency restores,
unit and integration tests, browser smoke tests and static checks passed.
The npm audit reported zero vulnerabilities. Local developer commands have
not been independently executed on the owner's machine. Branch protection is
owner-confirmed. Spec Kit integration passed CI run 45802488317. Do not deploy
this shell as the final portfolio.

## Final foundation verification

Coverage is measured over application source, excluding test assemblies and
test files. The initial frontend measurement was 23.52% lines, 18.18%
statements, 11.11% functions and 25% branches (run 45807068825). The backend
measured 100% lines (7/7, run 45807068727).

PR #7 merged after successful engineering checks (45827560827) and secret
scanning (45827560440). The verified baseline is now 100% of frontend lines,
statements, functions and branches, and 100% of backend executable lines (7/7).
These measurements describe the small bootstrap only. CI also confirmed that
TypeScript rejects TS2322 and both frontend and backend test runners reject
deliberately failing fixtures. The npm audit reported zero known vulnerabilities.

The original bootstrap floors were 100% for all four frontend metrics and
backend lines. The proposed owner-reviewed coverage policy supersedes those
floors with 85% per frontend metric and 85% backend executable lines. This is
a minimum, not a target for reducing coverage. Preserve critical-path and
non-regression tests, review material regressions and never exclude relevant
source simply to pass CI. Further floor changes require an approved governance
amendment and separate PR. Historical verification records remain unchanged. Coverage is not proof of
correctness. Frontend coverage uses the locked Vitest V8 provider; backend
coverage uses the locked Microsoft.CodeCoverage collector. Negative fixtures
are created only in CI and removed after the expected failure.

### Required repository rules (owner configuration)

Maintain the active branch ruleset targeting `main` in repository Settings > Rules > Rulesets. Require a pull request before merging, require the four GitHub Actions check contexts `frontend`, `backend`, `spec-kit`, and `secrets`, require up-to-date branches, block force pushes and deletion, and do not add routine bypass actors. The owner retains review responsibility; do not require an independent approval until a separate reviewer is available, because GitHub does not permit authors to approve their own PRs. The owner confirmed creation of the active ruleset on 2026-11-26 after reviewing the four GitHub Actions check contexts and configuration. This connector cannot independently read rulesets.

### Interactive Copilot verification (owner environment)

Open the repository in VS Code with GitHub Copilot enabled. Open agent chat and confirm the nine Spec Kit skills are available. For the first real feature, invoke `/speckit-specify` on its development branch, review the resulting specification, then invoke plan and tasks at the approved review gates. Confirm the project constitution is respected and tests are included before implementation. Do not publish generated personal data or bypass permission prompts. On 2026-11-26 the owner installed Specify 1.4.4 and confirmed skill discovery after opening the repository root in VS Code. Actual interactive invocation remains pending the first real feature; no live Copilot execution is claimed.

## Practical frontend validation

Keep the existing toolchain and required checks. Prettier owns formatting,
ESLint code analysis, TypeScript typechecking, Vitest behavioral tests and
Playwright browser verification. Run the existing formatter locally before
committing whenever execution is available. Keep tests-first work on the
feature branch and submit a coherent implementation with tests; a missing
module is not useful evidence that a behavioral regression test works.

For connector-only development without a local executable checkout, CI is
the verification environment. Open a draft for the complete candidate and
check the exact head's results before marking it ready or asking the owner
to review. Never claim a pending run passed. Formatting runs immediately after the locked dependency restore and formatter
archive preparation, before lint, build and browser tests. It still fails the
required frontend job on violations. Its exact generated patch is retained on
failure. The frontend job retains the exact locked Prettier npm tarball as the
`locked-frontend-formatter` artifact for seven days, after verifying SHA-512
against package-lock.json. No repository credentials or source files are
included in that archive.

For connector-only development, download the archive from a successful trusted
CI run and compare its SHA-512 with the current lockfile entry for
`node_modules/prettier` before extraction. Extract into a temporary directory
outside the checkout. Use `node <temporary-directory>/package/bin/prettier.cjs`
with `--config frontend/.prettierrc.json --write` followed by `--check` on the
changed frontend files, using their original paths and the repository ignore
configuration. Do not execute an unverified archive or commit the formatter.
If the archive expires, retrieve it from a newer successful run. This isolated
formatter does not replace npm ci, typechecking, builds or test execution. No check, coverage floor,
dependency lock or branch-protection requirement is relaxed.

The development-only component reference is available at /es/design-system
and /en/design-system with npm run dev. Use the existing theme selector to
review both appearances. Run the development browser suite with
npx playwright test --config playwright.dev.config.ts. Run the production
performance suite with npx playwright test --config playwright.performance.config.ts
after npm run build. Axe-core is an exact development dependency for browser
accessibility checks; the automated scan is not certification.

## Conversational assistant configuration

Backend keys: `Conversation:Enabled`, `ConversationProxy:SharedToken` (at least 32 characters), `Conversation:LanguageModel:{Provider,Model,Endpoint,TimeoutSeconds,Parameters}`, `Conversation:Embeddings:{Provider,Model,ModelVersion,Dimensions,Endpoint,TimeoutSeconds,MaximumBatchSize,Parameters}`, `Conversation:MaximumConcurrentConversations` (default 5), `Conversation:SessionIdleTimeoutMinutes` (default 20) and `Conversation:RequestTimeoutSeconds` (default 20). Frontend server-only variables: `PORTFOLIO_API_URL`, `CONVERSATION_PROXY_TOKEN` and, optionally, `CONVERSATION_TRUSTED_PEER_HEADER`. The last one defaults to `cf-connecting-ip`, which the Cloudflare edge in front of Render sets; configure it for any other ingress. An empty value or a missing peer keeps the assistant unavailable. Without a registered provider adapter the assistant stays unavailable. Test providers live only in `backend/tests`.

`Conversation:StreamingEnabled` (default `false`) advertises the version 2 event stream. Enable it only after confirming that the deployed ingress delivers progress events one by one instead of buffering them; the chat works without it. Categorized failures are logged with their stage, reason and numeric upstream status, never with provider text.

The MCP tools `search_knowledge` and `fetch_knowledge` need the published reader (`Knowledge:PublishedReadConnection`). They do not need `Conversation:Enabled` or a language model. With `Knowledge:SemanticEnabled` and an embedding provider, each MCP search uses one embedding request from the same quota as the website.
