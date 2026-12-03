# MCP preview deployment

## Scope and approval

Feature 005 code was merged in PR #20. This increment packages the existing
backend and its embedded UI for an HTTPS interoperability test. It does not
publish the website, integrate a model provider, add a database, or submit a
plugin to a directory.

The proposed target is one Render Docker web service, named
`saul-portfolio-mcp-preview` subject to name availability, from the approved
main branch. Free compute (512 MB, subject to workspace quotas) is preferred
for temporary tests. Free services spin down after 15 idle minutes; warm
the service manually before client testing. A paid plan, custom domain,
public launch and changes to other services require separate owner approval.
Confirm the workspace and consent to public HTTPS exposure before creation.

## Packaging and configuration

Build context: repository root. Dockerfile: `Dockerfile.mcp`.
The multi-stage build uses the pinned Node and .NET versions, locked npm
and NuGet restores, and the same widget build as CI. Runtime contains only
the ASP.NET Core publish output, runs as the non-root app user and listens
on port 10000. No secrets or environment files are build inputs.

Render health check: `/health`. Disable automatic deployment initially.
Set `PublicPortfolio__AllowedHosts__0` to the actual assigned
onrender.com hostname (without scheme or path). Do not add a wildcard.
Keep AllowedOrigins empty unless an observed, verified client requires
an exact browser origin. No API credentials, model key or database.
Never trust arbitrary forwarded client addresses; verify behavior behind
the Render proxy before a public launch.

## Acceptance and rollback

CI builds and starts the same Dockerfile, then uses the locked MCP client
to verify discovery, real calls, HTTP parity, embedded HTML and OpenAPI.
After approved creation, verify the assigned HTTPS URL, deployed commit,
health, both languages, MCP negotiation and resource read. Use the actual
URL ending in /mcp to create private test connections in ChatGPT and Claude.
Record each host's result independently. If access or rendering fails,
capture evidence without weakening security. Suspend/remove only this
preview service after testing or with owner approval; no other services
are modified.

References:
- https://render.com/docs/docker
- https://render.com/docs/free
- https://render.com/docs/web-services
- https://developers.openai.com/plugins/deploy/connect-chatgpt
- https://support.claude.com/en/articles/11175166-get-started-with-custom-connectors-using-remote-mcp

Status: proposed packaging; no cloud service created and no live host
verification claimed until actual evidence exists.
