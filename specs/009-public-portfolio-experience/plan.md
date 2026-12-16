# Implementation Plan: Public Portfolio Experience

**Branch**: `009-public-portfolio-experience` | **Spec**: [spec.md](spec.md)  
**Status**: Proposed; owner approval required before application implementation.

## Approach

Translate the approved interactive mockup into production-quality Next.js presentation, keeping the existing React feature boundaries rather than embedding its HTML/CSS/JavaScript wholesale. The approved concept defines layout, color direction and visual character; prototype project records and simulated responses are not production functionality.

- Keep localized App Router pages and server-side bounded catalog loading. Extend the existing shell with a feature-local hero and original illustration, question entry, visual featured projects, truthful MCP section and compact journey introduction.
- Reuse shared semantic light/dark design tokens, container, Card, ActionLink and theme preference. Scope new creative hero styles to public home. Keep private admin layouts and the development showcase unchanged in behavior. Improve navigation with meaningful section anchors only, preserving locale switching and accessible focus.
- Keep shared `ProjectCard` host-neutral; visual treatment must not introduce Next routing, browser/host-specific MCP APIs or change the shared project contract. Prefer web-only presentation at FeaturedProjects boundary if needed to avoid changing MCP widget. Preserve approved destinations and null/empty handling.
- Store new localized copy in existing translation resources; confirm all factual claims and asset provenance before publication. Use original small local artwork, with explicit dimensions and reduced-motion behavior; no new dependencies or remote runtime assets.
- No new storage, API routes, provider, session or backend mutations. No public assistant form/submission handler. Do not enable private administration, SEO or publishing.

## Technical context and checks

| Concern | Decision |
| --- | --- |
| Stack | Existing locked Next.js, React, TypeScript, Tailwind, Vitest, Playwright and axe tooling |
| Content authority | Existing bounded public API; no duplicate project inventory |
| Interoperability | Native web, future internal chat and MCP remain independent |
| Accessibility | Semantic landmarks, heading hierarchy, native links, visible focus, contrast and reduced motion |
| Performance | Optimize illustration; preserve current median LCP <= 2500 ms and CLS <= 0.1 lab budgets |
| Security | No external network or secret handling added; preserve existing noindex and admin isolation |
| CI | No threshold, lockfile, security or workflow relaxation; all required checks green before ready |

## Affected areas

- `frontend/src/features/shell/`: composition, original hero illustration, question entry, MCP information and journey intro; colocated behavior tests.
- `frontend/src/features/projects/`: web grid/presentation, preserving the shared contract and approved destinations.
- `frontend/src/styles/`, `frontend/src/components/layout/`: existing tokens and shared layout only where needed; changes must not regress admin/showcase/MCP.
- `frontend/src/localization/messages.ts` and localized route tests.
- `frontend/e2e/`: responsive, accessibility, navigation, no-network assistant behavior, visual screenshot and performance checks.
- `docs/architecture.md`, `README.md`, verification and release follow-up documentation where the implementation changes current status.

## Verification & delivery

Test first for each behavioral change, run the exact locked formatter, lint, typecheck, unit coverage, production build and relevant Playwright checks locally where available. Review screenshots at desktop/mobile in both themes and locales; manual zoom and visual acceptance remain distinct from automated results. Full CI runs against the exact PR head, including backend, MCP and secret scanning. Keep a draft until green. Record actual verification evidence, any limitations and the difference between code readiness and hosted launch. No merge or deployment by the implementing agent.

The implementation PR follows approval of this specification and plan/tasks. Separate owner approval is required for public content and hosted launch configuration.
