# Knowledge persistence

This increment introduces SQL migrations only. It does not configure the
portfolio API or any deployed database. Application-level document validation,
immutable revision writes, indexing completeness and transaction orchestration
remain the next persistence increment. Database constraints provide defense
in depth for publication readiness, document ownership and vector dimensions;
they do not independently establish that an operator reviewed the content or
that indexing is complete.

## Versions and local verification

PostgreSQL 17 (17.12 in the pinned image) and pgvector 0.8.7 are the initial
test target. The test image is pinned by its multi-platform manifest digest:
`pgvector/pgvector:0.8.7-pg17@sha256:b513c48566e4777cd3370451400000c78eda6a08131d68f4c31d4a76f27bd8fd`.
Both upstream projects use the PostgreSQL License. The image tag/digest and
extension support were reviewed on 2026-12-03. No .NET package is added in this
increment; driver selection, package audit and real lock generation remain open.
Deployment requires a separate target-version and security review, including
the image/base packages and actual hosted extension availability.

References:
- https://www.postgresql.org/about/licence/
- https://github.com/pgvector/pgvector
- https://hub.docker.com/layers/pgvector/pgvector/0.8.7-pg17/images/sha256-0a547a6067fdea4eec4cfb0887c4ddae2e91b1932cecc071541c14ee318312ce
- https://render.com/docs/postgresql-extensions

From the repository root, with Docker running:

```sh
bash scripts/verify_knowledge_database.sh
```

The script creates a disposable network-isolated database with no published
ports or host mounts. It tests a seeded upgrade, reapplication, a clean install,
real vector operations, read-role permissions, draft isolation and retraction.
Trust authentication is restricted to that ephemeral test container; never
use it for a deployed database. Cleanup removes the container and its volume.

## Migration and access

Execute numbered migrations in order with psql -X -v ON_ERROR_STOP=1 as the
migration owner. Each migration is transactional and records its version.
Use one migration operator at a time; no automatic API startup migration.
Run against a dedicated development database first; production requires
verified backup/recovery, target version, separate credentials and owner
approval. Do not edit an applied migration. Fixes use a new version.
The migrations expect the vector extension in the public schema.

The runtime public reader must not own the schema/tables, be a superuser,
or inherit an operator/migration role. Grant only USAGE on knowledge and
SELECT on knowledge.published_chunks and knowledge.published_embeddings.
No default PUBLIC grants. Operator permissions and concrete credential
provisioning must be reviewed before deployment. Never expose source
references, original content or private metadata through the public views.

A publication pointer is constrained to an approved/indexed revision of its
own document. Switching it or clearing it changes subsequent view reads.
Application use cases will validate complete index state before publication.
The embedding table accepts multiple generations but enforces vector
dimensions. No generation is active yet; the retrieval adapter must filter
one generation before ranking. No semantic search, external API or paid
calls are implemented in this slice.
