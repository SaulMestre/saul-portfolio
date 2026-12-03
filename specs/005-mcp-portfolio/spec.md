# Feature Specification: Public Portfolio and First MCP App

**Feature branch**: `005-mcp-portfolio` (implementation branch to be selected after approval)
**Created**: 2026-12-01
**Status**: Proposed; owner review required.

## Goal

Demonstrate the portfolio as an AI-native application: a visitor can discover
the same approved project through the website or an external AI assistant,
and inspect details using an interactive React view inside an MCP Apps host.
The website's own assistant remains a separate future feature.

## User Scenarios & Testing

### US1 — Discover the same public content (P1)

As a visitor, I want factual project summaries and details regardless of my
entry point.

- Given approved localized records, when the HTTP API or MCP list/detail
  capability is invoked, then both return equivalent identifiers and content
  for the requested locale.
- Given an unknown, unpublished or invalid identifier, then no private record
  is disclosed; the caller receives a documented safe failure.
- Given the web home, then the existing featured cards display the approved
  summaries, or distinguish an empty catalog from a temporarily unavailable
  service. Existing navigation, theme and localization remain independent.

### US2 — Connect an external AI assistant (P1)

As a visitor, I want to ask a compatible assistant about the owner's projects
without signing into the portfolio.

- Given the remote MCP endpoint is enabled and reachable, a compatible client
  discovers the read-only list and detail tools, validates their schemas, and
  obtains model-readable results without an interactive UI requirement.
- Given invalid arguments, unknown tools, excessive requests or unsupported
  origins/hosts, the server rejects them safely without exposing internals.
- Given a host without MCP Apps support, ordinary structured and text results
  remain useful.

### US3 — Explore a project inside the conversation (P1)

As a visitor, I want to inspect a project without leaving the assistant.

- Given a compatible MCP Apps host, when the list tool returns a project,
  the host can read the declared HTML resource and show the React project
  list using shared card presentation and design tokens.
- Selecting a project's details invokes the detail tool through the host,
  renders its returned details, and supports returning to the list.
- Loading, empty, unsupported, invalid-result and error states are truthful.
  Keyboard navigation, host light/dark appearance and constrained widths
  remain usable. No external data or conversation is stored by the widget.

## Functional requirements

- FR-001: One backend-owned, explicitly approved bilingual catalog supplies
  both transports. No duplicate project inventory or provider-dependent facts.
- FR-002: Only published records and approved fields are accessible. Public
  list/detail reads are bounded and strictly validated; no mutations, account,
  administrative access or arbitrary queries.
- FR-003: Implement a remote MCP endpoint with maintained SDK, standard
  discovery, typed tools and read-only/non-destructive annotations.
- FR-004: The list tool associates a standard MCP Apps resource; the view
  receives and validates host messages and calls the detail tool via the bridge.
- FR-005: Reuse the web project card and tokens where practical; maintain
  separation between host-specific wrappers and shared presentation.
- FR-006: Provide equivalent text and structured data with or without UI.
- FR-007: Provide explicit availability, empty, error, loading and retry states
  where applicable; retain Spanish/English, accessibility and performance gates.
- FR-008: Enforce request/body/time limits, origin/host checks, safe resource
  policies and redacted logs. No private prompts, credentials, transcripts or
  third-party client information in the catalog or resources.
- FR-009: Keep all required CI checks and coverage floors. Verify real wire
  behavior, HTTP/MCP parity, UI interaction, fallback and negative cases.
- FR-010: Verify real ChatGPT and Claude connections on an approved HTTPS test
  endpoint before claiming either host is supported. Directory submission,
  production exposure and public connection CTA are separate decisions.

## Initial content proposed for owner approval

Only the portfolio itself is proposed as the first real project. No claim
about a finished AI integration or production launch is made.

| Field | English | Spanish |
| --- | --- | --- |
| Title | Professional portfolio | Portfolio profesional |
| Summary | A software engineering portfolio built with React, TypeScript and ASP.NET Core. | Un portfolio de ingeniería de software desarrollado con React, TypeScript y ASP.NET Core. |
| Detail | The current implementation includes a bilingual web foundation, theme preferences, a shared visual system and automated quality checks. | La implementación actual incluye una base web bilingüe, preferencias de tema, un sistema visual compartido y controles de calidad automatizados. |

Stable ID: `professional-portfolio`. Technologies: React, TypeScript,
Next.js, ASP.NET Core. No external link or personal/contact details in this
increment. Approval of this specification explicitly approves these exact
public facts; other projects remain unpublished.

## Success criteria

- SC-001: HTTP and MCP return matching approved content in ES/EN and reject
  malformed input/unknown IDs; unpublished fixtures never appear.
- SC-002: A protocol client discovers and calls both tools and reads the valid
  UI resource; text fallback contains all essential information.
- SC-003: A reference host renders the real bundled React view, and selecting
  details causes a real tool call, not a local hardcoded response.
- SC-004: Automated tests pass, current coverage floors hold, and responsive,
  keyboard, accessibility and performance evidence is recorded.
- SC-005: Real ChatGPT and Claude smoke tests are individually recorded,
  including connection, list rendering, details, fallback and limitations.
  No public compatibility claim if either test is unavailable or fails.

## Non-goals

No integrated model provider, AI chat engine, visitor accounts, admin CMS,
database, CV, timeline, public directory submission or additional project
publication. No paid infrastructure or production deployment without
separate owner approval. Do not copy private code or data from other projects.

## Owner-approved preview scope amendment (2026-12-03)

The owner accepted the ChatGPT preview and explicitly deferred Claude testing.
For this increment, FR-010 and SC-005 require ChatGPT preview evidence only.
This does not waive independent verification before a future Claude support
claim or public rollout. See verification.md for observed evidence and limits.
