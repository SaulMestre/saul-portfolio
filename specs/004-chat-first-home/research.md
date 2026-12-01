# Research: Chat-first Home

## Decision 1 — Reuse the current Next.js shell

- Decision: replace the content of PortfolioShell; preserve locale layout,
  theme bootstrap, navigation, noindex metadata and backend health.
- Rationale: existing route and tests already establish these contracts.
- Alternatives: a separate home application or global layout redesign would
  duplicate the verified foundation and exceed scope.

## Decision 2 — Honest unavailable question area

- Decision: display a labeled, disabled textarea and a visible localized
  availability explanation associated with it. No form, submit button,
  client handler or request mechanism in this increment.
- Rationale: communicates the intended interaction without collecting data
  or suggesting an AI engine exists. Native disabled semantics prevent input.
- Alternatives: a working-looking chat or a fake response is rejected;
  an enabled input with no service would collect questions unnecessarily.

## Decision 3 — Host-neutral project presentation

- Decision: a typed, stateless React card and featured section accepting
  approved display data; use an empty collection in the current route.
  A valid destination is supplied by the approved-content caller, not
  fabricated or inferred by the component.
- Rationale: testable with synthetic records; potential future reuse in web,
  internal chat and MCP Apps without coupling to a provider or routing hooks.
- Alternatives: duplicate hardcoded inventories or introduce a package/DB now;
  both are premature. Backend authority and runtime URL validation will be
  specified in the subsequent public-content feature.

## Decision 4 — Keep verified metadata and visual system

- Decision: add separate localized home copy while preserving metadata and
  footer development text. Use semantic tokens and existing responsive layout;
  no animation, custom palette or runtime dependency.
- Rationale: source inspection confirms shared messages, Card and layout
  already exist, and localized route tests currently assert placeholder copy.
- Alternatives: new design system or changing metadata as a side effect.

## Decision 5 — Defer external connection UI

- Decision: do not show inactive ChatGPT/Claude connection buttons.
- Rationale: constitution XV requires verified interoperability and truthful
  compatibility claims; current feature is explicitly home-only.
- Alternatives: a placeholder connection CTA would imply unavailable capability.

Evidence: repository source, approved specification, existing visual-foundation
plan and tests, merged PR #15 and its successful engineering/security workflows.
No external SDK choice or new compatibility assertion is needed in this feature.
