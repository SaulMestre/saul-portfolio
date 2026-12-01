# Data Model: Public Portfolio and First MCP App

## ProjectRecord (internal authoritative record)

- id: stable lowercase slug, 1–64 ASCII characters, unique.
- publicationStatus: published or draft; only published records are returned.
- localizedContent: exactly es and en; each contains nonempty title (120
  characters maximum), summary (400 maximum), detail (4000 maximum).
- technologies: readonly list of 1–12 nonempty names (64 characters maximum).
- href: optional approved HTTPS destination; omitted in the first record.
- Catalog: at most 50 published records in this feature; reject invalid
  catalog at startup, rather than silently publishing invalid content.

## PublicProjectSummary

id, localized title, summary and optional approved href. No publication
metadata, draft fields or private source data.

## PublicProjectDetail

Summary fields plus localized detail and technology names.

## ProjectListResult

locale (es/en), projects (ordered bounded list of summaries).
Locale is explicit in every operation; unknown locale is invalid.
Order is stable by id in this increment.

## View state

Loading, ready list, empty, detail loading, detail ready, recoverable error,
unavailable. The widget derives these from validated tool results and local
selection. No persistence or model-generated HTML. Web fetch failure is not
equivalent to a successful empty catalog.
