# Data Model: Chat-first Home

These are presentation contracts, not persisted domain entities.

## QuestionEntry

| Field | Type / constraint |
| --- | --- |
| QuestionEntry.locale | Existing Locale: es or en |
| QuestionEntry.availability | Unavailable only in this increment; no dynamic model state |
| QuestionEntry.label | Nonempty localized accessible name |
| QuestionEntry.explanation | Nonempty visible localized availability text |

No question value, form submission, storage or session. Future assistant
states are explicitly outside this feature.

## FeaturedProject

| Field | Type / constraint |
| --- | --- |
| FeaturedProject.id | Stable nonempty identifier; unique in a supplied collection |
| FeaturedProject.title | Nonempty approved localized display title |
| FeaturedProject.description | Nonempty approved localized description |
| FeaturedProject.href | Optional approved, existing safe destination; omit when none |

The supplied collection is readonly and already publication-filtered.
No production records are approved by this specification. Synthetic test data
may exercise linked and unlinked variants. The display model does not assert
that arbitrary runtime data is safe; validation and publication ownership
belong to the next public-content application feature.

## FeaturedSection

| Field | Type / constraint |
| --- | --- |
| FeaturedSection.locale | Existing Locale |
| FeaturedSection.projects | Readonly collection of FeaturedProject; empty is valid |

Render a truthful localized empty state if there are no entries; otherwise
render the supplied entries. No persistence or network access.
