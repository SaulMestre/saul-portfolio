# Implementation Plan: Illustrated Timeline

**Spec**: [spec.md](spec.md) | **Status**: Proposed

## Approach

| Concern | Decision |
| --- | --- |
| Location | `frontend/src/features/story/`, composed by the home shell in place of the static introduction |
| Content | Typed `story-milestones.ts` with localized text; `isExampleStory` controls the example label |
| State | Pure transitions in `journey.ts`: last milestone reached, current leg, selected milestone |
| Motion | CSS transforms. Container units let the camera follow the character without measuring the page |
| Artwork | Inline SVG components; no image requests |
| Accessibility | The scene is decorative. The live milestone card, controls and disclosure list carry the content |
| Security and data | Static content; no network, storage or configuration |

Milestones stay in the frontend while they are synthetic and static. If they become managed content, the backend becomes their owner under constitution IV.7.

## Verification and delivery

Formatter, lint, typecheck, unit coverage, production build, browser suite and performance budget. Review both themes at mobile and desktop widths. Rollback is reverting the change; there are no migrations.
