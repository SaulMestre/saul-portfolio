# Feature Specification: Illustrated Timeline

**Feature Branch**: `011-illustrated-timeline`
**Status**: Proposed. The owner requested the feature; merging this specification with its implementation is the owner's approval. Biography and artwork still require separate approval.
**Input**: "A lifeline where a little character advances milestone by milestone", as outlined in the [product brief](../../docs/product-brief.md) and constitution section X.

## User stories

### US1 — Travel through the story (P1)

A visitor moves the character between milestones and watches it grow.

1. **Given** the home page, **when** the visitor selects the next milestone, **then** its text appears immediately and the character travels to it.
2. **Given** a milestone with another life stage, **when** the character arrives, **then** it changes to that stage: crawling baby, child, student or developer.
3. **Given** a distant milestone, **when** it is selected, **then** the character passes through every milestone in between.
4. **Given** a journey under way, **when** another milestone is selected, **then** the current leg finishes before the character continues or turns back.

### US2 — Equivalent access (P1)

1. Buttons, milestone dots, arrow, Home and End keys, and swipes on the scene all move the same selection.
2. With reduced motion preferred, the character arrives without animation.
3. A native disclosure lists every milestone and works without JavaScript.

### US3 — Honest content (P1)

1. While milestones are synthetic, a visible label says so in both languages.
2. The owner replaces one data file to publish the approved biography.

## Requirements

- **FR-001** Provide ordered milestones with a period, title, description, life stage and scenery in Spanish and English; group consecutive milestones that share a period.
- **FR-002** Support forward, backward and direct navigation. Selection is the source of truth; animation is presentation only.
- **FR-003** Use original local vector artwork in side profile, with four life stages and no asserted likeness.
- **FR-004** Meet WCAG 2.2 AA with keyboard operation, visible focus, polite announcements and controls that keep focus at both ends.
- **FR-005** Honor reduced motion. Do not autoplay or loop motion while the character is idle.
- **FR-006** Keep the character visible from 320 px upward without page overflow, in light and dark themes.
- **FR-007** Label synthetic content and publish no unapproved personal facts.
- **FR-008** Require no backend, credentials, environment configuration or new dependency.

## Edge cases

- Selecting the current milestone does nothing. Moving past either end does nothing.
- Short swipes and cancelled touches are ignored. Modified key combinations keep their browser meaning.

## Success criteria

- **SC-001** Unit and browser tests cover each scenario above, and the 85% coverage floors hold.
- **SC-002** Automated accessibility scans report no violations in both locales and themes.
- **SC-003** Existing performance budgets hold: median LCP at most 2500 ms and CLS at most 0.1.

## Non-goals

Real biography, administration of milestones, backend persistence, MCP exposure, sound and deployment.
