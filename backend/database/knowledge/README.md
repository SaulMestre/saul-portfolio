# Knowledge persistence

EF Core migrations and the .NET persistence adapters are included. Neither adapter
is registered in the API composition root. The operator validates immutable
revisions and exact, complete supplied chunks before marking a revision indexed.
Offsets are UTF-16 code units. B1 adds automatic import, chunking
and a generated lexical index. B2 adds internal publication and reindex staging;
embedding provider calls remain later work. Database constraints provide defense
in depth for publication readiness, document ownership and vector dimensions;
they do not independently establish that an operator reviewed the content or
that indexing is complete.

## Versions and local verification

PostgreSQL 18 (matching the proposed Render target) and pgvector 0.8.7 are the initial
test target. The test image is pinned by its multi-platform manifest digest:
`pgvector/pgvector:0.8.7-pg18@sha256:38681dc6eaf55308e2a4c6de392d131652dcfac70e1263e35cd9b5ea3fe39782`.
Both upstream projects use the PostgreSQL License. The image tag/digest and
extension support were reviewed on 2026-12-03. Npgsql 11.0.0,
Npgsql.EntityFrameworkCore.PostgreSQL 11.0.0, EF Core Design 11.0.0 and
Pgvector.EntityFrameworkCore 0.3.0 are pinned.
The SDK-generated locks, EF model and migration were validated in PR #27.
Deployment requires a separate target-version and security review, including
the image/base packages and actual hosted extension availability.

References:
- https://www.postgresql.org/about/licence/
- https://github.com/pgvector/pgvector
- https://hub.docker.com/layers/pgvector/pgvector/0.8.7-pg18/images/sha256-48b9f223ddc9879c5b0d0e07b005ba62f9d3065e2c06c02743b6115e49ef9311
- https://www.nuget.org/packages/Npgsql/11.0.0
- https://render.com/docs/postgresql-extensions

From the repository root, with .NET 11 SDK and Docker running, restore locked dependencies:

```sh
dotnet restore backend/Portfolio.slnx --locked-mode
dotnet tool restore
bash scripts/verify_knowledge_database.sh
```

The script creates a disposable network-isolated database with no published
ports or host mounts. It tests a clean installation, reapplication with seeded data,
real vector operations, read-role permissions, draft isolation and retraction.
For the .NET suite, run `bash scripts/verify_knowledge_database.sh -- dotnet test backend/Portfolio.slnx --no-restore` after the normal locked restore and widget build.
The script creates a separate clean database, grants distinct test operator and
reader roles, and passes randomized credentials only to the test process. A
random loopback port is published only in this mode. Test code rejects nonlocal
hosts and unexpected database/role names. Cleanup removes the container and volume.

## Migration and access

EF Core is the sole schema migration mechanism. Migrations live in
`backend/src/Portfolio.Infrastructure/Knowledge/Persistence/Migrations`.
The local tool manifest pins dotnet-ef 11.0.0. From the repository root:

```sh
dotnet tool restore
dotnet ef migrations list --no-connect --project backend/src/Portfolio.Infrastructure --startup-project backend/src/Portfolio.Infrastructure --context PortfolioDbContext
dotnet ef migrations add MigrationName --project backend/src/Portfolio.Infrastructure --startup-project backend/src/Portfolio.Infrastructure --context PortfolioDbContext --output-dir Knowledge/Persistence/Migrations
dotnet ef migrations bundle --project backend/src/Portfolio.Infrastructure --startup-project backend/src/Portfolio.Infrastructure --context PortfolioDbContext --configuration Release --output efbundle
```

Review and test migrations before deployment. Apply with an explicitly configured
migration-owner connection using a controlled migration job; do not put credentials
in source control or logs. EF tracks applied migrations in `public.__EFMigrationsHistory`.
The initial migration preserves the security-barrier views and composite publication
foreign key, including special SQL where needed. Never run EnsureCreated against
the target. An existing legacy schema requires a separately reviewed adoption procedure;
never fabricate migration history.
Use one migration operator at a time; no automatic API startup migration.
Run against a dedicated development database first; production requires
verified backup/recovery, target version, separate credentials and owner
approval. Do not edit an applied migration. Fixes use a new version.
The migrations expect the vector extension in the public schema.

The runtime public reader must not own the schema/tables, be a superuser,
or inherit an operator/migration role. Grant only USAGE on knowledge and
SELECT on knowledge.published_chunks and knowledge.published_embeddings.
The public reader must have no USAGE on administration. The separately
provisioned admin runtime role receives USAGE on administration, CRUD on
admin_sessions and idempotency_records, and only SELECT/INSERT on audit_events.
ASP.NET Core Data Protection encrypts ticket payloads before database storage;
the key ring must remain available to the API for session continuity. The
migration does not grant privileges to environment-specific roles. No default
PUBLIC grants. Operator permissions and concrete credential
provisioning must be reviewed before deployment. Never expose source
references, original content or private metadata through the public views.

A publication pointer is constrained to an approved/indexed revision of its
own document. Switching it or clearing it changes subsequent view reads.
The adapter validates complete supplied passage coverage before marking indexed;
lexical indexing is the initial publication requirement. No semantic generation
is activated. The later workflow must enforce operator identity and review.
The embedding table accepts multiple generations but enforces vector
dimensions. No generation is active yet; the retrieval adapter must filter
one generation before ranking. No semantic search, external API or paid
calls are implemented in this slice.

## Document ingestion (B1)

Internal Application use cases accept a bounded stream and metadata for a .md
or .txt file, not a local path or URL. UTF-8 is strict; remove a leading BOM,
normalize line endings to LF and hash the normalized text. Markdown is kept as
literal source text; no HTML rendering or external resource fetching. Import
creates only a draft. Indexing retrieves the approved, unindexed revision
from storage, verifies its hash and stores complete chunks transactionally.
The algorithm uses a 1,600 UTF-16-unit target, prefers paragraph/heading or
word boundaries and uses up to 129 units of overlap for hard splits, preserving
surrogate pairs. IDs derive from revision ID, algorithm version, ordinal and
offsets. Token counts are not guaranteed: actual tokenizer limits are required
before provider calls. No automatic publication or embedding calls.

The initial EF migration adds a generated PostgreSQL simple-config tsvector and GIN index
and extends the published view without exposing original/private metadata.
This is the lexical baseline, not a claim of bilingual ranking quality or
index plan performance. Language-aware ranking and exact identifiers will be
evaluated in PR C. No public search endpoint or operator CLI.

## Document lifecycle (B2)

The internal workflow reads a single immutable revision for owner review,
including revision number, approval/index timestamps and active publication
status. Import continues to create a draft. An explicit publish action approves
the reviewed revision, completes lexical indexing, then switches the publication
pointer. Expected rejected steps have distinct outcomes; unexpected database
failures and cancellation propagate instead of returning success. A retry can
resume an approved or indexed revision without repeating completed steps.

Reindex stages a new draft from an approved source, preserving content and
provenance with a new revision ID. Explicit publication rebuilds the index and
switches the pointer; the old publication remains active until then. Retraction
clears the active pointer without deleting revision history. No embeddings,
provider fees, schema migration, API registration or public routes are added.
The future single-owner web manager must authenticate and authorize every
operation, show safe failures and prevent concurrent duplicate submissions.
Do not invoke these commands from a public transport.


## Hosted preview release

The manual GitHub Actions workflow `portfolio-preview-release.yml` requires
successful push checks on the exact main commit, serializes releases and
applies EF migrations before optionally requesting a Render deploy pinned to
that commit. Auto-deploy must remain disabled in Render. The deploy request
does not establish that the service is live; verify deployment status and health
in Render. Use backward-compatible migrations because the previous application
version remains live during migration and deployment.

Before the first run, verify backup/recovery, the external TLS endpoint and
certificate, and provision a dedicated login `portfolio_migrator` with
ownership/creation privileges limited to the portfolio database and its
migration objects, including history in public. Verify that it cannot access
other application data; PostgreSQL roles are cluster-wide and PUBLIC grants
must be considered. Verify vector is already installed in public. Do not
change shared database privileges without owner review. Configure the GitHub
Actions secret `PORTFOLIO_MIGRATION_CONNECTION` with the external Npgsql
connection string (Database=portfolio, Username=portfolio_migrator,
SSL Mode=VerifyFull). Never use the shared instance administrator.
Configure `RENDER_PREVIEW_DEPLOY_HOOK` only for the existing portfolio preview
service. Do not paste credentials into chat or logs. First run with deploy
unchecked, verify migration history and grants, then run with deploy checked.
No hosted migration has been executed by this change.


## Publication history and audit retention (008)

The publication-history migration adds a durable flag, backfilled exclusively
from active pointers and successful publication/retraction audit events. A
withdrawn document with no surviving evidence cannot be identified retrospectively;
indexing alone is not evidence of publication. Publish sets the flag and
pointer together; retraction clears only the pointer. Neither the published
views nor public-reader privileges change.

The second migration introduces `administration.prune_audit_events()`, a
migration-owner SECURITY DEFINER function with a fixed search path and no
arguments. It deletes at most 500 rows strictly older than 90 elapsed days.
Runtime operators retain only SELECT/INSERT on the audit table. After reviewing
ownership, explicitly grant EXECUTE on this function to the dedicated admin
runtime role (never the public reader). Keep admin disabled through migration
and deployment: old code cannot publish a new document with the new constraint.

Set `Admin__AuditRetentionEnabled=true` only after migration, grants and
operational review. With complete enabled admin configuration, the existing
API runs cleanup after startup and then hourly, at most ten batches each run.
No automatic startup migration, no separate hosted service. Monitor sanitized
removed-count, batch-limit and failure messages. Missed runs or a backlog may
delay expiration; the next scheduled run retries. An unresolved idempotency
claim older than retained evidence remains fail-closed and needs manual
reconciliation; never replay a potentially committed mutation automatically.

Before activation verify backup/recovery. Rollback removes the function but
cannot restore deleted audit rows; rolling back the history column also loses
durable historical state. Do not downgrade after cleanup without an explicit
recovery plan. No hosted migration, grant, configuration or cleanup has been
performed by this implementation.


## MFA persistence and recovery (008)

The additive MFA migration introduces `administration.mfa_owner_state` and
`administration.mfa_challenges`. The latter contains only a hash of the
random challenge identifier, owner/version metadata and lifetime/consumption
timestamps; neither table stores authenticator seeds or codes. The dedicated
admin runtime role requires SELECT, INSERT, UPDATE and DELETE on these two
tables; do not grant any access to the public reader. Apply migrations through
the reviewed migration-owner workflow, never from application startup.

Before any hosted activation, verify credential rotation and restart/rollback
behavior, attempt limits, concurrent challenge consumption, backup/recovery
and access isolation using disposable PostgreSQL first. Keep the authenticator
seed in server-side secret storage. For loss or compromise, disable
administration, generate a new seed, increment the credential version,
invalidate previous sessions, and validate fresh enrollment out of band.
The version is a monotonic database watermark. A newer configured version is
committed on challenge issuance or validation of a full owner session (even
when that session is rejected). An older configuration cannot lower it.
Before completing rotation or rolling back application configuration, confirm
the new version has been committed by a fresh owner sign-in or a subsequent
request with the old full session, and verify an old cookie is rejected.
If persistence is unavailable, keep administration disabled; configuration
changes alone cannot prove durable revocation. Never restore an old MFA
database snapshot or downgrade the credential version; no public reset bypass.
The failure window stores at most five individual timestamps per owner;
each failure expires separately after 15 minutes, including across restart
and successful sign-in. A credential rotation clears old-version attempts.
The hosted release gate remains closed until this procedure is verified.
