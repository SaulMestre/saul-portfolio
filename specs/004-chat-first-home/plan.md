# Implementation Plan: Chat-first Home

**Branch**: `004-chat-first-home-plan` | **Spec**: [spec.md](spec.md)
**Status**: Proposed; owner approval required before application implementation.

## Summary

Replace the existing localized placeholder home with a minimal chat-first
presentation and a featured-project section. The question area is explicitly
unavailable, not a simulated assistant. No external connection control appears
until the MCP feature is verified. Preserve the existing visual foundation and
prepare a small, host-neutral presentation boundary for project cards.

## Technical Context

- **Language/version**: TypeScript 5.9.3, strict mode; React 19.2.9, Next.js 16.4.6;
  Node 24.x, existing pinned dependencies and lockfile.
- **Primary dependencies**: existing React, Tailwind and UI primitives only.
- **Storage**: none; approved project collection is empty until published content
  exists. No question collection, storage, network calls or analytics.
- **Testing**: Vitest, Testing Library, Playwright Chromium, existing axe-core
  and performance suite. Keep 100% frontend coverage in all four metrics.
- **Target**: existing localized Next.js App Router, 320/768/1440 CSS pixels,
  both themes and both locales; existing ASP.NET Core API remains untouched.
- **Performance**: existing lab median LCP <= 2500 ms and CLS <= 0.1, with
  comparable screenshots and recorded measurements.
- **Constraints**: no new packages, runtime, database, model calls, MCP endpoint,
  new navigation routes, unapproved content or deployment.

## Constitution Check

| Gate | Before design | After design |
| --- | --- | --- |
| Approved scope | Pass: specification merged in PR #15 | Plan/tasks approval required before implementation |
| Single source and architecture | Pass | Stateless presentation only; no new content repository or server rules |
| AI-native interoperability | Pass | Host-neutral project card accepts approved data; no Next.js or MCP host API in that card; no speculative cross-host package |
| Public safety and privacy | Pass | Empty production collection; no form, submission handler, storage or provider request |
| Accessibility and localization | Pass | Semantic headings and sections, localized disabled state, native link semantics, existing tokens |
| Quality and performance | Pass | Tests-first locally where possible, coherent candidate for CI, unchanged quality gates and dependencies |
| English engineering | Pass | Source and technical artifacts English, visitor copy ES/EN |

No exception is requested. These checks are design conclusions, not executed tests.

## Project Structure

```text
specs/004-chat-first-home/
  spec.md
  plan.md
  research.md
  data-model.md
  contracts/ui.md
  quickstart.md
  tasks.md
  verification.md (during implementation)
frontend/
  src/
    app/[locale]/page.tsx
    app/[locale]/localized-routes.test.tsx
    features/shell/portfolio-shell.tsx
    features/shell/portfolio-shell.test.tsx
    features/shell/question-entry.tsx
    features/shell/question-entry.test.tsx
    features/projects/featured-projects.tsx
    features/projects/featured-projects.test.tsx
    features/projects/project-card.tsx
    features/projects/project-card.test.tsx
    localization/messages.ts
  e2e/chat-first-home.spec.ts
```

Reuse existing Card, shared layout and tokens. The existing PortfolioShell is
the composition point; keep the localized route and metadata architecture.
Do not add a generic component library, shared workspace or MCP bundler yet.
The project card uses a native anchor only for an approved live destination;
routing and host-specific interactions remain outside the presentational core.
No real project records are added.

## Delivery

One documentation PR for review, then one coherent application PR with tests,
implementation and verification. Retain the existing four required checks.
If local toolchain execution is unavailable, use a draft application PR for
CI and report what was actually tested; do not mark it ready while checks fail.
Manual zoom, touch and visual acceptance remain distinct from automated checks.
The next feature is the shared public application contracts and first MCP App;
this increment must not make unsupported compatibility claims.
