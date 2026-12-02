# Research: Public Portfolio and First MCP App

Reviewed 2026-12-01.

## Transport

Decision: existing ASP.NET Core host and official SDK, Streamable HTTP,
read-only and preferably stateless. The official SDK documents MapMcp
and its stateless default in v2. NuGet lists 2.4.0 as a compatible candidate.
Verify actual host negotiation and exact package restore; do not assume all
clients negotiate the latest revision. No separate Node MCP server.

- https://csharp.sdk.modelcontextprotocol.io/v2/concepts/transports/transports.html
- https://www.nuget.org/packages/ModelContextProtocol.AspNetCore/

## Embedded UI

Decision: standard MCP Apps metadata and bridge, React with existing tokens.
The tool links to a ui:// resource via _meta.ui.resourceUri; the resource
uses text/html;profile=mcp-app. The bridge handles initialization and
tool results/calls. Prefer standard host context over vendor globals.
Use self-contained local assets, no network permissions unless justified.
Verify exact bridge/peer versions and production bundling in dependency task.

- https://apps.extensions.modelcontextprotocol.io/api/documents/overview.html
- https://apps.extensions.modelcontextprotocol.io/api/
- https://developers.openai.com/plugins/build/chatgpt-ui
- https://support.claude.com/en/articles/13454812-use-interactive-connectors-in-claude

## Content and publication

Decision: one immutable, reviewed, versioned bilingual catalog in the
backend initially. Public reads need no user identity because no personal
or privileged data is returned. A database/CMS and arbitrary search would
increase cost and attack surface without a current requirement.

## Test and release

Decision: protocol integration tests, HTTP/MCP contract parity, reference
host interaction and separately observed real ChatGPT/Claude smoke tests.
Public HTTPS test endpoint requires owner deployment approval. Current
host docs describe connecting a custom MCP server; eligibility and
connection policies still depend on account/workspace. Directory review
is separate from a custom connection.

- https://developers.openai.com/plugins/deploy/connect-chatgpt
- https://support.claude.com/en/articles/11175166-get-started-with-custom-connectors-using-remote-mcp

These sources establish the technical route, not successful implementation.

## Implemented dependency and HTTP contract decisions

The approved implementation uses ModelContextProtocol.AspNetCore 2.4.0,
@modelcontextprotocol/ext-apps 2.0.4, @modelcontextprotocol/client 2.4.0,
Zod 4.6.7, Vite 8.3.8 and vite-plugin-singlefile 2.3.4. Locked restores and
the published-resource/reference-host checks succeeded in run 46898027447.
The reference host source is pinned; it uses the portfolio's audited packages
and a loopback-only standard-library fixture, not the upstream monorepo install.

The two public HTTP operations have a small versioned, embedded OpenAPI 3.1
contract and response-shape integration tests rather than an extra generation
package. Contract source and endpoint/DTO changes must be reviewed together.
Reference: https://spec.openapis.org/oas/v3.1.0. No automatic generator is claimed.
