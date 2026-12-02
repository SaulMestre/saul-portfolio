# Interface Contracts

## HTTP

- GET /api/portfolio/projects?locale=es|en
- GET /api/portfolio/projects/{id}?locale=es|en

200 returns the appropriate public result. Invalid arguments return 400,
missing or unpublished project returns 404, limits return 429, and
unexpected failures return sanitized problem details. No mutation route.
Explicit DTOs and an embedded OpenAPI 3.1 document at GET /api/portfolio/openapi.json describe actual endpoints. The same public-read host and rate-limit policy applies to the contract. Integration tests compare required properties to serialized HTTP results in both locales. Set limits and
cancellation at the transport boundary; no raw exception text.

## MCP

Remote Streamable HTTP /mcp. Discovery exposes only:

| Tool | Input | Result |
| --- | --- | --- |
| list_projects | locale: es or en | ProjectListResult and text summary; UI resource association |
| get_project_details | locale: es or en, project_id: bounded slug | PublicProjectDetail and complete essential text fallback |

Both tools are read-only, non-destructive, idempotent and do not call
external systems. Validate actual schemas server-side; reject extra or
malformed inputs and unknown/unpublished IDs using SDK-supported errors.
HTTP and MCP invoke the same Application queries and publication rules.

## MCP Apps resource

`ui://portfolio/projects.html` with `text/html;profile=mcp-app`.
List tool metadata uses standard `_meta.ui.resourceUri`. Only the list
tool has a UI association; detail tool can be called from model or view.
The view consumes validated structured data delivered by the host, calls
get_project_details through the official bridge on selection, and returns
to the existing list without a network request. No direct fetch, arbitrary
URL, credential, external script or host-specific global is required.
Resource policy is restrictive; no permission for external network calls
unless separately reviewed. If a host cannot render UI, the text and
structured result remain independently useful.

## Limits (initial proposed settings)

MCP/API request bodies at most 64 KiB, catalog at most 50 records,
bounded application execution (5-second request budget excluding host
transport handshake), rate limit initially 60 reads/minute per validated
client partition plus a bounded global budget. Refine only with evidence.
Validate host/origin and trusted proxy configuration; do not trust arbitrary
forwarded headers. No raw request content in telemetry. Retain health route.

## Web

Use shared ProjectCard presentation with backend DTO adaptation.
The web route renders loading/error/empty states where applicable,
never a parallel hardcoded inventory. No external assistant connection
control until verified.
