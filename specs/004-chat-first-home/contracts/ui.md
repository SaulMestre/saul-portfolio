# UI Contract: Chat-first Home

## Localized home

- /es: one primary heading "Pregúntame".
- /en: one primary heading "Ask me".
- Order: primary heading, unavailable question area, featured-project heading,
  empty state or approved cards.
- The question area has a visible label and explanation, a disabled native
  textarea associated with the explanation, and no submission mechanism.
- The page remains a server-rendered composition with no new client boundary.
- The existing layout owns the only main landmark, skip target, theme and
  language controls. Metadata remains noindex/nofollow.
- Featured cards render title and description as text. An anchor is rendered
  only when the trusted approved-content caller provides an existing safe URL.
  Tests use synthetic internal paths; no public links are added in this phase.
- All interface copy comes from localized messages. Native semantics,
  keyboard behavior, text reflow and existing contrast tokens are preserved.
- No simulated responses, model calls, external assistant controls or storage.

No new HTTP API, MCP tool or resource contract is introduced here.
