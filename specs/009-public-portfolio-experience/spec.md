# Feature Specification: Public Portfolio Experience

**Feature Branch**: `009-public-portfolio-experience`  
**Created**: 2026-12-16  
**Status**: Visual direction approved by owner; technical plan and tasks proposed for approval.  
**Input**: The owner approved the interactive home concept combining technology and creativity, emerald accents, an illustrated personal character, and the dual audience of technical recruiters and prospective clients.

## User Scenarios & Testing

### US1 — Discover the owner and portfolio (P1)

A visitor immediately understands what the portfolio is and can explore it without using AI.

1. The localized homepage presents a strong two-column introduction, original illustrated developer character, concise professional positioning, and clear actions to reach the conversational entry and projects.
2. The approved visual language is deep green/near-black and emerald with an equally considered light theme, restrained motion, generous spacing, clear hierarchy, and visually consistent surfaces.
3. On small screens the layout stacks naturally without horizontal overflow or hiding the primary actions. Existing language, theme, skip-link and navigation behavior remains available.

### US2 — Explore approved work (P1)

A visitor can browse useful project cards using the current backend catalog.

1. The section follows the conversational entry and uses a responsive visual grid. Only current approved API records appear; no prototype sample projects are promoted into production data.
2. An approved link is actionable; an unlinked project remains readable without a fake action. Empty and unavailable states are distinct and localized.
3. Visual treatments are decorative, original, and do not imply screenshots or technologies that have not been approved. The backend remains the content authority.

### US3 — Understand the AI experiences (P1)

A visitor understands the difference between the internal assistant and external MCP.

1. The prominently designed internal question area explicitly states that answering is not yet available; it cannot collect or transmit questions or display scripted answers as AI.
2. A separate external assistant section explains MCP and accurately distinguishes the verified ChatGPT preview from unverified Claude/public release. Only verified, approved live destinations may be actionable; no fake connection or success controls.
3. The site remains useful without either assistant.

### US4 — Discover the personal journey (P2)

A compact visual introduction signals the intended illustrated timeline. No fictional biographical events, dummy navigation or finished timeline claims. The full evolving character timeline and approved biography are a follow-up feature.

## Functional Requirements

- **FR-001** Implement the approved technology/creative visual hierarchy: identity/navigation, two-column hero and illustrated character, prominent question entry, visual projects, external AI integration and journey introduction.
- **FR-002** Preserve existing ES/EN and native light/dark/system preference, semantic tokens, shared primitives and keyboard focus.
- **FR-003** Preserve backend-backed catalog behavior (including approved links, empty and unavailable states), and host-neutral shared project views. Do not copy private project code or commit unapproved data.
- **FR-004** Internal chat remains explicitly unavailable and non-submittable. External MCP section makes only verified compatibility claims.
- **FR-005** Do not publish unapproved contact information, biographical facts or portfolio records. Show public contact actions only when a verified owner-approved destination exists; otherwise omit them.
- **FR-006** Use an original, local, optimized illustration inspired by the approved mockup; no third-party tracking or external runtime image request. The avatar represents a stylized character rather than an asserted likeness. Approve final artwork and copy in visual review.
- **FR-007** WCAG 2.2 AA, reduced-motion preference, readable contrast, responsive layout and functional keyboard navigation. Preserve existing layout and accessibility of private routes.
- **FR-008** Preserve noindex, private admin configuration, MCP resources, security boundaries, locked dependency versions and existing CI gates. No deployment, database migration, production credentials or activation.
- **FR-009** Every displayed control has a genuine destination or function. No fake project detail, chat answers, milestone facts or connection actions.

## Success Criteria

- **SC-001** Design substantially matches the approved visual concept, with a coherent hero, question surface and project section at 320, 768 and 1440 CSS pixels in both themes and locales; owner reviews screenshots.
- **SC-002** All project states and approved links render correctly; no assistant network request, input collection or fake success state.
- **SC-003** Existing navigation, theme persistence, noindex, admin and MCP checks pass; no overflow, keyboard traps or new automated axe violations.
- **SC-004** All existing required GitHub checks pass, frontend coverage remains at least 85% independently for each metric, and existing production lab performance budgets remain unchanged.
- **SC-005** A release checklist records remaining owner-approved content, real assistant work, timeline and HTTPS hosting prerequisites; no public launch claim before deployment.

## Non-goals

Real conversational engine, public knowledge retrieval, AI provider, visitor analytics, new backend API, full timeline animation or biography, unapproved case studies, Claude verification, SEO activation, hosted admin activation and public deployment. These remain separately approved increments.
