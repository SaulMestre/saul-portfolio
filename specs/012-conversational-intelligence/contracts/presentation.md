# Shared Presentation Contract (proposed)

The application is the authority for selection/validation; React is a renderer, never an evaluator of executable model content. Existing project list/detail DTOs and Zod schemas remain canonical for project fields.

## v2 additions

- `sourceGroups`: array, at most ten, each with `documentId`, `revisionId`, `title`, `locale`, optional approved `url`, nonempty unique `passageIds` (aggregate max ten, subset of cited current v1 sources). Stable opaque published identifiers only. No raw retrieved text in group. Distinct same-title docs stay distinct; do not infer missing provenance by title.
- `presentations`: array, at most two, each with `version: 1`, `kind` and `data` discriminated below. Use existing project DTO field limits and safe public links; total serialized presentation payload at most 32 KiB UTF-8. Oversize/unknown/invalid component omitted (do not truncate structured fields into invalid DTO). Legacy text still usable.

| Kind | Data | UI |
|---|---|---|
| projectList | Existing ProjectListResult, at most 12 published items (amendment; currently five) | Inline cards; expand list/detail |
| projectDetail | Existing PublicProjectDetail | Inline summary; expanded detail |
| technologies | {projects: array of at most 12 (amendment; currently five) {projectId, title, technologies}} using canonical existing project technology values/limits | Accessible technology list, optional project detail action |

A model may propose only kind/canonical project identifiers, never data or rendering code. Backend checks allowed scope, grounded association or explicit supported catalog query, publication, locale, bounds, and resolves approved data via the shared asynchronous ProjectQueries. ProjectQueries merges active document-backed projects from the restricted published-project reader with the legacy static catalog; published documents take precedence for matching IDs. Candidate IDs not in the allowed set cause omission. No HTML/JS/JSX/CSS, arbitrary component/module names, URLs, external fetch or MCP tool calls from the model. Detail navigation uses the existing approved read-only project query/endpoint/tool and revalidates publication; missing detail shows localized safe state.

Document-backed cards are defined by the [project frontmatter contract](project-frontmatter.md). They become eligible for every channel only after explicit knowledge publication. Drafts and retracted revisions are not project catalog entries; a configured published-reader error must not silently return stale static data.

## Shared rendering

Existing project card/contracts are reused by website and MCP; extract shared ProjectList/ProjectDetails/ProjectTechnologies components where actual chat/MCP consumers exist. Inject loadDetails and close/navigation callbacks, no host adapter inside shared components. Web inline views always remain available; large list/detail may open side panel with explicit open/close controls, no focus steal; mobile expanded view fits viewport, focus restoration/Escape for modal, keyboard and screen-reader status, reduced motion/theme/ES/EN. MCP renders within its host container; no guarantee of host sidebar. MCP existing tool structuredContent remains unchanged and is adapted locally to shared views; text fallback independent. Preserve resource CSP; no external resource/connect relaxation.

Source/event panel may show grouped published citations, the currently resolved topic if safe, and real coarse events/outcome. Never expose private reasoning, hidden prompts, confidence inventions, raw search terms/visitor messages or provider output. Do not add timeline/architecture/contact view types until separate owner-reviewed approved data and scope.
