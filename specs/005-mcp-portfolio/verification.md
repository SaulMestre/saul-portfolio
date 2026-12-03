# Verification: Public Portfolio and First MCP App

## Approved baseline

PR #18 merged at 1b3b0535a3c4f98f5c9a99e909848169e1e56e36.
PR #19 approved the scope, plan, tasks and first bilingual project record;
merge 41c3fbfd6d393f2795e60ec8e44d75815baa9de6, engineering run
46702124795 and secret scanning 46702124365 succeeded.

## Verified implementation checkpoint

PR #20 head f7c1e47d4c9a93344f33fb4f449c29ae2874d412 passed
engineering run 46866941757 and secret scanning 46866941780 on 2026-12-02.
Backend job 143410693796 and frontend job 143410694106 logs establish:

- Locked npm and NuGet restore, Release build and all 29 backend tests passed.
  Backend line coverage 90.85% (298/328).
- 20 frontend test files, 92 tests passed. All four coverage metrics 100%.
  Formatter, lint, typecheck, production build and npm audit passed; zero
  known npm vulnerabilities reported.
- 37 production browser tests, one performance test and two development
  browser tests passed. Spec Kit and deliberate negative-fixture checks passed.
- The build generated an HTML resource of 444.66 kB (125.54 kB gzip).
  MCP client tests verified both tools, HTTP/MCP result parity, metadata,
  resource discovery/read, MIME type and useful text fallback.
- The web fetch adapter validates server results, uses a two-second timeout
  and separates a missing/unreachable service from an empty catalog.
  Unit tests cover the successful API response; normal browser CI uses the
  unavailable configuration. No duplicated production catalog.

## Reference host and publication candidate

The next checkpoint adds a real browser proof against the official basic-host
source pinned to ext-apps v2.0.4 commit
7af9a75da720b8a81be0f9aff47b25f75e9530ad. The test starts the Release
publish output, retrieves the actual resource through MCP and asserts a
real detail-tool request from the rendered sandbox. It covers both locales,
keyboard activation, host theme changes, narrow widths and axe checks.
Allowlisted browser origins alone can use the MCP CORS policy; no wildcard
origin or credentials are enabled. Default configuration is still closed
to cross-origin browsers.

These additional tests and the clean publish are pending CI; their results
are not asserted by the previous green checkpoint. Public OpenAPI publication,
strict rejection of extra MCP arguments and verification of MCP execution
timeouts require further evidence/implementation. No deployed environment,
real ChatGPT or Claude compatibility, directory listing or manual visual
acceptance is claimed. The integrated assistant remains disabled.

## Reference host checkpoint and follow-up

Head 4c72d2639e5c398d65b30d02619ef816d11eaa3f passed engineering run
46874928549 and secret scanning 46874928611. The Release publish and real
basic-host sandbox interaction passed in English and Spanish. Backend:
30 tests, 91.15% line coverage. Frontend: 92 tests, 100% in all four metrics,
40 browser/performance/showcase tests; portfolio npm audit reported zero
known vulnerabilities. The upstream monorepo install reported 19 npm audit
findings (including one critical); those packages were not shipped, but the
CI exposure is not acceptable as a permanent workflow dependency.

The follow-up builds the unchanged pinned official host and sandbox source
using only the existing portfolio lock and Vite toolchain. A loopback-only
Python standard-library fixture serves fixed routes on separate origins and
applies a restrictive CSP to the sandbox. It never interprets arbitrary paths
or requested CSP values. No upstream monorepo npm install or lifecycle scripts
are executed. The existing real-browser assertions remain required. Added
strict MCP tool-call argument validation and a cooperative five-second SDK
execution deadline with protocol and cancellation tests. These changes require
fresh CI evidence. OpenAPI generation remains outstanding; no claim of real
ChatGPT or Claude compatibility or deployment.

## Audited reference host and request validation checkpoint

Head 2134aa2a3e48c97046890d3120516a2ef150416c passed engineering run
46898027447 and secret scanning 46898027431. Backend job 143519621450:
40 passed, 91.51% line coverage (345/377). The portfolio npm audit before
reference-host compilation reported zero vulnerabilities, and both language
cases passed the real sandbox interaction, tool invocation, keyboard,
themes, responsive layout and accessibility assertions. No upstream monorepo
install is performed. Frontend job 143519622039: 92 tests passed, 100% in
all four coverage metrics, 37 production browser tests, one performance test,
two development tests and zero known npm vulnerabilities. The strict input
and cooperative deadline tests passed. Release publish succeeded.

The final HTTP contract increment publishes OpenAPI 3.1 as an embedded
versioned document at /api/portfolio/openapi.json, with tests for both locales,
actual DTO shape and error status, and the public host restrictions. No new
package is needed. Its final CI evidence is pending. This is a verified-contract
approach, not an automatic OpenAPI generator. Real ChatGPT/Claude smoke tests,
manual visual acceptance and deployment are separate outstanding gates.

## Merged implementation

PR #20 merged as e73028b8355771a827c8e8b27ba5db72c3927be1 after owner
approval. Head 6c67352c8121827bb12a67f9e19a303b50b0ef58 passed engineering
run 46904058826 and secret scanning 46904058821. Backend job 143541250286:
43 tests passed, 91.62% line coverage (350/382); frontend job 143541250862:
92 tests passed, 100% in all four coverage metrics, 40 browser/performance/
showcase checks. Both official reference-host cases passed. npm audit
reported zero known vulnerabilities. OpenAPI response-shape tests passed.
The real ChatGPT and Claude tests and manual visual acceptance remain
outstanding. See docs/mcp-preview-deployment.md for the proposed preview.

## HTTPS preview and ChatGPT acceptance (2026-12-03)

PR #22 merged as d5c2ee5a3fa9111501626ea6cc8ba62f67ca3c32. Engineering
run 46932279238 and secret scanning 46932279374 passed; backend job
143643965132 verified the actual non-root container, health, MCP discovery,
call, HTTP parity, embedded resource and OpenAPI. Owner approved a free
Render service in My Workspace. Service saul-portfolio-mcp-preview is live
on that commit (deploy dep-dc8lcreq1p3s738fmjeg).
Endpoint: https://saul-portfolio-mcp-preview.onrender.com/mcp.
Owner confirmed health and HTTP catalog responses in the browser, connected
Saul Portfolio in ChatGPT and reported that the preview works perfectly.
Direct ChatGPT calls to list_projects (es) and get_project_details
(es, professional-portfolio) returned the approved public project and its
four technologies. This independently confirms tool discovery and execution.
The owner's interactive UI acceptance is reported, not an independently
captured screenshot or full visual/accessibility audit of ChatGPT. Reference
host CI remains the automated UI evidence. Claude testing is explicitly
deferred by owner; no Claude compatibility claim. No public directory
submission, paid plan or final website deployment. Render HTTP health-check
path still requires dashboard configuration; the /health endpoint responds.
