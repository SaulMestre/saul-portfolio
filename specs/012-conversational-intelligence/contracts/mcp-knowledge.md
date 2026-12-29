# MCP Published Knowledge Contract (proposed)

Extend current read-only PortfolioMcpTools; preserve `list_projects`, `get_project_details`, existing `ui://portfolio/projects.html` resource, argument schemas and structured/text responses. Both new tools delegate through shared Application published query/retrieval, never web conversation service or generation. MCP host supplies explicit question/locale/topic; it owns history and model.

| Tool | Input | Result |
|---|---|---|
| search_knowledge | query: nonblank max 1,000 chars; locale: existing supported ES/EN; optional subjectIds: max two approved project IDs | bounded ordered passages (max 5 default, 10 hard max, 16,000 aggregate text chars), each opaque passageId, documentId, revisionId, title, locale, excerpt; safe state supported/empty/unavailable; text fallback conveying same facts |
| fetch_knowledge | passageId: canonical published passage identifier, locale: supported locale | current published passage with same provenance/locale and bounded text, or typed safe not-found/unavailable; text fallback |

Strict server validation, existing MCP request policy, deadline/admission and publication gate; reject unknown IDs, invalid/unsupported fields, arbitrary filters or SQL, non-public facts and cross-locale mismatches. Revalidate current publication on fetch; never read drafts/retired revisions. Semantic retrieval may degrade to lexical-only if embedding unavailable; no Gemini generation; no web session identifiers, proxy credentials, private prompts, write operations, or arbitrary web fetch. Reuse existing bounded retrieval/ranking and safe output limits; apply existing MCP policy and document any stricter tool-specific limits if required by tests.

MCP compatible host may show existing project App using shared components; knowledge tools provide useful text and structured data even without Apps. Host app SDK only in MCP adapter; existing CSP restrictions unchanged. Verify with deterministic tool tests plus owner-approved actual compatible host smoke, and record exact host/version/capability rather than claiming universal compatibility.
