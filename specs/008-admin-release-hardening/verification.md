# Verification: publication history and audit retention

This implementation slice covers US2 and US3 (T001–T005); US1 (fresh MFA) and
US4 (hosted transport) remain separate implementation work. The approved
release gate remains in effect; hosted admin stays disabled.

Checks authored: real PostgreSQL upgrade/reapply/clean migration, backfill from
successful evidence, failed publication, concurrent retraction and pruning,
exact age/batch limits, public-reader isolation and operator mutation denial.
The worker is opt-in and uses bounded retries on the next scheduled cycle.

Local verification: `git diff --check`, `bash -n scripts/verify_knowledge_database.sh`
and Spec Kit verifier. Full .NET/EF execution and disposable PostgreSQL require
the pinned dependencies and Docker; CI is required to verify this candidate.
No hosted operation or schema change was performed.
