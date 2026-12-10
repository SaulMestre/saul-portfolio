# Feature 007 Verification Record

**Recorded**: 2026-12-10
**Scope**: Current local worktree; administration remains local/CI-only.

## Frontend

Commands were run from `frontend/`.

| Command | Result |
|---|---|
| `npm run format:check` | **Failed**: Prettier reports 61 files in the frontend tree. The changed admin browser test, test API and Playwright config were not among the reported files; unrelated files were not reformatted. |
| `npm exec -- prettier --check playwright.config.ts e2e/admin.spec.ts e2e/admin-test-api.mjs` | **Passed**: all changed frontend test files use the locked Prettier style. |
| `npm run lint` | **Passed**: ESLint completed with zero warnings. |
| `npm run typecheck` | **Passed**: Next.js route type generation and `tsc --noEmit` completed. |
| `npm run test:coverage` | **Passed**: 205 tests; statements 94.06%, branches 90.21%, functions 97.39%, lines 97.18%. All frontend metrics exceed the 85% floor. |
| `npm run build` | **Passed**: production Next.js build completed. |
| `npm run test:e2e` | **Passed**: all 41 browser tests, including the Spanish and English admin journeys, passed in Chromium. |

## Backend

Command run from the repository root:

```text
dotnet test backend/Portfolio.slnx --no-restore --filter "FullyQualifiedName!~AdminKnowledgeListTests&FullyQualifiedName!~AdminKnowledgeLifecycleIntegrationTests&FullyQualifiedName!~AdminPersistenceTests&FullyQualifiedName!~KnowledgePersistenceTests"
```

**Result**: Passed, 119 tests. The filter excludes the database-dependent
knowledge persistence and administration integration test classes.

The documented isolated PostgreSQL command was **not run**:

```text
bash scripts/verify_knowledge_database.sh -- dotnet test backend/Portfolio.slnx --no-restore
```

This Windows environment has no `bash` or `docker` command and no
`KNOWLEDGE_TEST_OPERATOR` / `KNOWLEDGE_TEST_READER` connection variables. No
hosted or shared database was used. PostgreSQL migration, role-isolation and
query integration results remain unverified locally.

## Authentication and release boundaries

- The browser suite uses the loopback synthetic API and deterministic test
  cookie. It does not call GitHub or verify a live OAuth exchange. No local
  OAuth credentials were supplied, so interactive provider authentication
  was not tested.
- No hosted configuration, migration, deployment or release was run.
- Hosted activation remains blocked on the separate authentication-assurance
  review documented in the administrator threat model.

## Additional repository check

`python scripts/verify_spec_kit.py` was run after updating the feature task
record. **Failed** with 30 test failures: the feature-workflow check failed
and managed-file hash checks reported mismatches. No managed Spec Kit
integration files were changed for this feature. The manifest/integration
baseline needs separate investigation; managed files were not rewritten.

## Follow-up verification (Linux)

The follow-up review found that the successful OAuth callback redirected to
the API origin rather than the configured frontend, and that the expired or
denied sign-in state prevented retrying. Both are corrected; the callback
regression covers both supported locales, and the frontend regressions cover
retry after denial/expiry and the explicitly unavailable state.

| Command | Result |
|---|---|
| `npm ci` | Passed with locked dependencies. |
| `npm run format:check` | Passed before and after the fixes; no unrelated formatting changes were needed. |
| `npm run lint` | Passed. |
| `npm run typecheck` | Passed. |
| `npm run test:coverage` | Passed: 208 tests; statements 94.06%, branches 90.21%, functions 97.39%, lines 97.18%. |
| `npm run build` | Passed. |
| `npm run test:e2e` | Passed: 41 Chromium tests with the synthetic API. |
| `npm run build:mcp` | Passed. |
| `python scripts/verify_spec_kit.py` | Passed: both workflow and managed-file checks, without changing the integration baseline. |

The .NET SDK 11.0.100 was installed, but local locked restore was blocked by the
execution environment's security review. Docker is not installed. Backend
compilation, the new OAuth callback regression, PostgreSQL integration and
backend coverage were subsequently verified by the isolated CI workflow below.
The earlier Windows backend results are historical, not verification of the
follow-up commit. No live OAuth credentials or hosted database were used.

### Isolated GitHub Actions verification

The first CI run (48585096428) exposed five PostgreSQL integration failures.
The keyset query lacked whitespace before its cursor predicate, and lifecycle
integration tests were rebuilding a data source from a potentially redacted
connection string. The follow-up fixes preserve the validated disposable
connection and make summary status reflect only confirmed lifecycle outcomes.
A regression covers rejected publication after successful retraction.

CI run 48585739287 on `29b75726e1f9509926b50ee6c0fbdeb6fc148fb5` passed all
engineering checks with the original quality gates intact:

| Check | Result |
|---|---|
| `dotnet restore backend/Portfolio.slnx --locked-mode` | Passed. |
| `dotnet build backend/Portfolio.slnx --no-restore --configuration Release` | Passed. |
| `bash scripts/verify_knowledge_database.sh -- dotnet test backend/Portfolio.slnx --no-build --configuration Release --collect "Code Coverage;Format=Cobertura" --settings backend/coverage.runsettings --results-directory <runner-temp>/backend-coverage` | Passed: 138 tests, no failures or skips; isolated PostgreSQL migrations, role checks and integration tests passed. |
| Backend executable line coverage | 89.31% (4129/4623); exceeds 85%. |
| Full frontend CI | Passed, including locked formatter, lint, typecheck, coverage, production build, Chromium, visual/performance verification, fixture rejection and dependency audit. |
| MCP reference host, preview Docker image smoke check and backend negative gate probe | Passed. |
| Spec Kit and secret scanning | Passed (secret scanning run 48585739533). |

No hosted database, OAuth secret, migration or deployment was used. This is
local/CI implementation evidence only.

### Outstanding design limitation

The administration migration enforces append-only audit events, while the
plan specifies bounded 90-day audit retention. No retention operation exists;
blindly deleting audit events would also lose the source for retraction status.
A reviewed retention mechanism and durable publication-history decision are
needed before hosted activation. No audit privileges or data were weakened.
