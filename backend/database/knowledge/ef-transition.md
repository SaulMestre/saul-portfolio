# EF Core persistence transition (draft)

This branch is stacked on feature 006 B1. It introduces the EF model only; the
existing SQL migrations and Npgsql runtime adapters remain authoritative until
the replacement is tested. Do not apply this branch to a hosted database.

## Complete before merge

1. Restore the exact package versions with NuGet audit enabled. Regenerate and
   commit every affected packages.lock.json using the SDK; verify locked restore.
2. Scaffold the initial migration and model snapshot with the matching dotnet-ef
   10.0.15 tool. Use Infrastructure as the project and a suitable .NET startup
   project with the design package; use PortfolioDbContext explicitly.
3. Review generated DDL against 001_documents.sql, 002_embeddings.sql and
   003_lexical_index.sql. Add the composite active_revision foreign key manually
   in the migration, because publication_ready changes and must not be modeled
   as a tracked alternate key. Preserve the existing nullable generated columns,
   unique constraints, schema and public privileges, security-barrier views,
   vector dimensions and GIN index. Review additional convention-created indexes.
   Add a reverse migration that removes views and the circular FK before tables;
   do not remove a shared vector extension inadvertently.
4. Decide fresh install versus baseline adoption by inspecting the target
   database read-only. Never execute an initial create migration over existing
   tables or blindly insert migration history rows. A nonempty legacy schema
   requires verified schema parity and a separately tested data-preserving
   adoption procedure.
5. Update the disposable PostgreSQL test harness to exercise EF migration
   installation, repeated application, seeded upgrade/adoption and the current
   SQL security/constraint tests. Keep SQL fixtures and privilege tests; remove
   the manual migration runner only after parity is demonstrated.
6. Refactor storage operations separately: keep explicit transactional row
   locks and atomic publication operations as parameterized SQL where useful.
   Keep the public reader on its restricted views and separate credentials.
7. Deploy through a reviewed migration bundle or equivalent single migration
   operator; no automatic API startup migration, no direct DBeaver DDL.

No database changes, runtime registration or public endpoints are introduced
by this candidate. Local SDK and Docker execution were unavailable; the model,
package resolution and test compilation remain unverified. The branch is not
merge-ready.
