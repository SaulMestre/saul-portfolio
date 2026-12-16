# Verification: publication history and audit retention

This implementation slice covers US2 and US3 (T001–T005); US1 (fresh MFA) and
US4 (hosted transport) remain separate implementation work. The approved
release gate remains in effect; hosted admin stays disabled.

Checks authored: real PostgreSQL upgrade/reapply/clean migration, backfill from
successful evidence, failed publication, concurrent retraction and pruning,
exact age/batch limits, public-reader isolation and operator mutation denial.
The worker is opt-in and uses bounded retries on the next scheduled cycle.

Local verification: `git diff --check`, `bash -n scripts/verify_knowledge_database.sh`
and Spec Kit verifier. Full .NET/EF execution and disposable PostgreSQL require
the pinned dependencies and Docker; CI is required to verify this candidate.
No hosted operation or schema change was performed.


## Publication/retention CI and merge

PR #33 was merged on 2026-12-14. Its engineering and secret-scanning runs
48591049131 and 48591049058 passed on
`d38acfad25d997b3dacdc443e7f8af730c36b032`: 144 backend tests, 91.17%
backend line coverage, disposable PostgreSQL role/migration checks, 41
browser tests and MCP/Docker checks. This evidence covers T001–T005 only.

## MFA and transport candidate (2026-12-16)

Local verification of the follow-up candidate: locked installed frontend
dependencies, Prettier, ESLint, TypeScript, 218 Vitest tests and production
build passed. Statements 87.80%, branches 85.95%, functions 92.14%,
lines 91.23%. Spec Kit (2 tests), shell syntax and diff whitespace passed.
The 43-test browser suite could not launch Chromium in this environment
(the pinned Playwright executable is unavailable; the system Chromium
launcher has no browser binary). Run the locked browser suite in CI.

.NET SDK and Docker are unavailable locally. The authored MFA, replay,
transaction, role, migration, proxy and authorization tests are not yet
verified against the backend candidate. Locked restore, vulnerability/license
review, PostgreSQL integration, backend coverage, MCP and Docker smoke
checks remain pending CI.

Review blockers before marking T006–T013 complete: the persisted failure
counter currently implements a fixed window rather than the specified
rolling 15-minute window; verify credential version invalidation against
persisted state after configuration rollback, including full sessions.
Do not enable hosted administration until these gaps are resolved and the
owner accepts the independently verified release gate. No hosted resources,
credentials, grants or migrations were changed.

## MFA rolling-window and credential-version follow-up

Copilot's backend restore/startup fix is preserved. Its engineering and
secret-scanning runs 49781291551 and 49781291534 succeeded on
`929b71d1cb7101eb33807337ba7269eebf021442`; that evidence predates this follow-up.
The unactivated MFA migration now stores a bounded array of individual failure
timestamps, pruning by the exact rolling boundary rather than a fixed counter.
Replayed codes count as failures; successful MFA does not erase recent failures.
Full owner cookies now synchronize with and validate against the monotonic
database credential version before authorization. Challenge issuance shares
the same version operation, and pending verification checks the persisted version.
New regression tests cover restart, boundaries, concurrency, rotating without
a new challenge, and stale full sessions. No hosted database changes.
The .NET SDK and Docker are unavailable locally; the new tests and migration
model must be verified by locked CI before this draft is marked ready.

Dependency review: Otp.NET 1.4.1 is pinned; upstream package project declares
LICENSE.txt (MIT) and includes it in the package:
https://github.com/kspearrin/Otp.NET/blob/master/LICENSE.txt
https://github.com/kspearrin/Otp.NET/blob/master/src/Otp.NET/Otp.NET.csproj
The repository already enables NuGetAudit in all mode and treats warnings as
errors; locked restore on the new head is required for vulnerability evidence.
