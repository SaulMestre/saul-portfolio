# Project Metadata Frontmatter Contract

Markdown knowledge imports may optionally begin with one YAML frontmatter block. A valid top-level `project` object supplies the complete card metadata for one project in both supported locales. It is the same imported document that supplies the knowledge body; no separate project upload is needed.

```markdown
---
project:
  id: sample-project
  title:
    en: Sample Project
    es: Proyecto de ejemplo
  summary:
    en: A concise public summary.
    es: Un resumen público y conciso.
  detail:
    en: A longer public description.
    es: Una descripción pública más extensa.
  technologies:
    - TypeScript
    - PostgreSQL
  href: https://example.com/projects/sample-project
---

# Project knowledge

The approved knowledge body follows the closing frontmatter delimiter.
```

## Parsing and validation

- Frontmatter is recognized only at the beginning of a UTF-8 Markdown import and is bounded by the standard `---` delimiters. Markdown without frontmatter and `.txt` imports continue to be ordinary knowledge documents.
- A leading `---` with no closing delimiter is not frontmatter. A closed block that cannot be parsed rejects the import only if it contains a top-level `project:` line; otherwise it stays ordinary knowledge.
- A frontmatter block without a `project` key is ordinary knowledge. If `project` is present, it must be a mapping with exactly the supported fields shown above. Unknown or duplicate keys, malformed YAML, multiple YAML documents, missing required values or values of the wrong type reject the import with the specific `invalid_project_metadata` error; no draft revision is created.
- `id` follows the existing project slug rules: lowercase ASCII letters, digits and single hyphens, 1–64 characters.
- `title`, `summary` and `detail` each require `en` and `es` plain-text strings and use the existing `ProjectRules` limits: title 1–120 characters, summary 1–400, detail 1–4,000. Values are not inferred or translated.
- `technologies` is one shared list of 1–12 nonempty plain-text values, each at most 64 characters, using existing project validation.
- `href` is optional. When present it must be an absolute HTTPS URL accepted by existing project-link validation.
- The entire imported file continues to be subject to the existing import byte limit. The parser must also enforce bounded YAML depth, node count and scalar size; implementation tests must prove these limits and reject duplicate keys.

## Indexing and publication

- Preserve the full original content and raw-content hash in the administrative revision. Keep frontmatter inert in administration review; index only the body following the closing delimiter, with chunk offsets relative to the original content.
- Metadata belongs to the immutable revision. Import creates a draft only after validation; only the existing explicit publish operation makes its project eligible. Re-importing a project creates a new revision and does not change public cards until that revision is published.
- At most one active document may publish each project ID. A duplicate active ID is a publication conflict (`project_id_conflict`, HTTP 409) that leaves the previous published revision and card unchanged.
- A card is eligible for a chat answer when the cited evidence comes from its source document or mentions its title.
- Retraction removes the project from the public projection. The public reader may select only from the published-project view and must not read drafts or base revision metadata.

## Compatibility

Existing HTTP project DTOs, project routes, MCP project tools and presentation event schemas do not change. The server resolves card data from the published projection and the legacy static catalog; published document metadata takes precedence for a matching ID. If the published reader is not configured, existing static-catalog behavior remains available. A failure from a configured reader is surfaced using the existing unavailable/error handling rather than masked with stale data.
