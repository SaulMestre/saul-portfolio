# Implementation Plan: Public Portfolio and First MCP App

**Spec**: [spec.md](spec.md)
**Status**: Proposed; approve with the specification before implementation.

## Technical context and design

- Existing .NET 10 modular host and Next.js/React/TypeScript frontend.
  Domain owns publication/content invariants; Application owns list/detail
  use cases; Infrastructure loads one reviewed versioned bilingual catalog;
  Api composes HTTP and MCP adapters. No database or new runtime service.
- Use the official ModelContextProtocol.AspNetCore SDK over Streamable HTTP
  at /mcp. Candidate version 2.4.0 is listed as .NET 10 compatible; verify
  current package metadata, license, advisories and protocol compatibility
  before locking it. Use explicit supported SDK registration/metadata APIs.
  Prefer stateless requests; verify older host negotiation before release.
- Use the official @modelcontextprotocol/ext-apps React bridge in an isolated
  frontend entry. Verify package version, peer dependencies and license
  before lock generation. Build a self-contained HTML UI resource with
  local JS/CSS, no CDN. Prefer the already locked Vite toolchain if compatible
  (8.3.8 currently transitive); promote to an exact direct dev dependency
  only if needed. Prove bundling and artifact handoff before finalizing build
  commands. Do not hand-author a JSON-RPC server or postMessage protocol.
- Reuse ProjectCard and tokens; introduce a host-neutral list/detail view
  only for actual shared behavior. Web uses typed HTTP adapter, widget uses
  host bridge. Shared UI data has one source in the API.
- Web home reads summaries from the configured backend using server-side
  bounded fetch, avoiding browser CORS and exposing no internal endpoint.
  A missing/unreachable backend is a distinct localized unavailable state;
  an actual successful empty response is the empty state. Preserve noindex,
  theme and routing; verify build without a running backend. Do not embed
  a duplicated fallback catalog. Document any necessary request-time render.
- New package locks MUST be generated using the package managers, reviewed
  and audited. Verify exact Prettier before pushing frontend changes.
- Runtime deployment: one existing backend plus existing web frontend;
  bundle UI as a deterministic build artifact served from the MCP resource,
  never a separate Node server. Test a clean Release/publish with the
  resource included. No production deployment until owner approval.

## Constitution check

| Gate | Decision |
| --- | --- |
| Architecture and MCP-first | Shared application use cases; adapters only |
| Public by design | Reviewed single-project catalog, read-only operations |
| Privacy and security | No account, tokens, private sessions or external calls |
| Accessibility and localization | Shared tokens, ES/EN, native interaction |
| Quality and reproducibility | Locked dependencies, tests, current coverage and CI |
| Host interoperability | Standard UI resource and bridge, real-client release gate |
| Scope | No chat provider, database, extra service or deployment in code PR |

No exception is requested. Package resolution, build, host negotiation and
actual deployment are evidence gates, not claimed results.

## Planned source structure

```text
backend/src/Portfolio.Domain/Projects/
backend/src/Portfolio.Application/Projects/
backend/src/Portfolio.Infrastructure/Projects/
backend/src/Portfolio.Api/Projects/
backend/src/Portfolio.Api/Mcp/
backend/tests/Portfolio.Tests/
frontend/src/features/projects/
frontend/src/features/shell/
frontend/src/mcp/
frontend/e2e/
specs/005-mcp-portfolio/
```

Actual file paths and lock changes must be reconciled with existing source
before implementation. No empty future module directories.

## Delivery sequence

1. Approve this design and initial public content.
2. Resolve and verify exact SDK dependencies, lockfiles and packaging.
3. Implement and test shared catalog and HTTP/MCP transport in one coherent
   candidate; no fake protocol.
4. Implement React view and web adapter, build resource and test parity.
5. Verify the complete candidate in CI and reference host; review PR.
6. Obtain approval for test deployment and perform both real-host smoke
   tests. Public compatibility and distribution follow successful evidence.

See [contracts](contracts/interfaces.md), [research](research.md),
[data model](data-model.md), [quickstart](quickstart.md) and [tasks](tasks.md).

## Preview scope update

2026-12-03: owner accepted ChatGPT preview and deferred Claude. Step 6 is
limited to the accepted ChatGPT test for this increment. Any additional host
requires its own evidence before compatibility is claimed.
