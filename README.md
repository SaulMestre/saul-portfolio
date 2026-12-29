# Saül Portfolio

A personal software engineering portfolio that presents real projects, technical decisions, development practices and an interactive demonstration of conversational AI.

## Current status

Early development. The localized creative public frontend, public project catalog and first MCP app are implemented; the public website is not launched yet and its hosting is still undecided.

| Area | State |
| --- | --- |
| Web shell (Next.js) | Implemented. Spanish and English routes, light/dark/system themes, illustrated hero, project grid and design-system showcase. Deliberately `noindex`. |
| Chat-first home | Implemented. Visual conversational entry with explicit unavailability, backend-loaded featured projects, MCP preview information and an illustrated interactive timeline with example milestones. |
| Web assistant | Implemented and disabled by default. Grounded answers over published knowledge with follow-up context, grouped sources, project views and categorized failures. It needs a configured provider and published reader. Optional progress streaming stays off until verified on the deployed ingress. |
| Project catalog | Implemented as a read-only HTTP API with an embedded OpenAPI 3.1 contract. The approved catalog currently contains one project. |
| MCP server | Implemented: four read-only tools (project catalog, knowledge search and fetch) and an embedded React view (MCP Apps). A free Render HTTPS preview is deployed and its two catalog tools were verified with ChatGPT; the knowledge tools have not been verified with a real host. Claude verification and public release are pending. |
| Knowledge base | Persistence, import, review, publication and lexical indexing on PostgreSQL, plus a shared bounded lexical search/fetch Application capability. The web assistant and the MCP knowledge tools share it. Retrieval has only been evaluated with synthetic data. |
| Administration | Owner-only document manager with GitHub OAuth, publication history and bounded audit retention. Disabled by default. Fresh MFA and hosted admin proxy are implemented; hosted activation is separately gated. |

Not implemented yet: the approved timeline biography, the professional profile pages and a production deployment of the website.

## Stack

- Frontend: Next.js 16, React 19, strict TypeScript, Tailwind CSS, Vitest and Playwright. Node.js 24.
- Backend: ASP.NET Core on .NET 11, layered as Domain, Application, Infrastructure and Api. EF Core with PostgreSQL and pgvector.
- MCP: ModelContextProtocol.AspNetCore with a single-file React view built by Vite.
- CI and hosting: GitHub Actions; MCP preview packaged with `Dockerfile.mcp` and deployed on Render.

## Repository layout

```text
frontend/   Next.js web app, MCP view (frontend/mcp) and end-to-end tests
backend/    .NET solution (src/, tests/, database/)
specs/      Spec Kit features 002–012 (spec, plan, tasks)
docs/       Product brief, architecture, design system, development and security notes
scripts/    Verification and deployment helpers
```

## Getting started

See [docs/development.md](docs/development.md) for toolchains and commands. In short:

```sh
cd frontend && npm ci && npm run build:mcp && cd ..
dotnet restore backend/Portfolio.slnx --locked-mode
dotnet run --project backend/src/Portfolio.Api --no-restore -- --urls http://localhost:5080
cd frontend && PORTFOLIO_API_URL=http://localhost:5080 npm run dev
```

## Documentation

- [Project constitution](.specify/memory/constitution.md) — binding requirements.
- [Product brief](docs/product-brief.md) — product scope.
- [Architecture](docs/architecture.md) — current and proposed boundaries.
- [MCP preview deployment](docs/mcp-preview-deployment.md).

This repository is public for inspection. Credentials, private data and proprietary third-party code must never be committed. No open-source license has been granted at this stage.

## Conversational assistant status

Feature 010 implements the provider-agnostic conversational assistant (backend, same-origin proxy and UI). It is disabled by default and remains unavailable until a real provider adapter and published-knowledge reader are wired in; see `docs/architecture.md`.