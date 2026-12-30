# Knowledge operations

## Publishing project cards

A Markdown document can define one project card with a leading `project`
frontmatter object as specified in
`specs/012-conversational-intelligence/contracts/project-frontmatter.md`.
The document still requires the existing explicit review, indexing and publish
workflow. Importing a draft never changes the public project catalog.

Publishing the revision:

1. indexes only the approved Markdown body;
2. updates the active revision and project identifier atomically;
3. makes the same metadata available to HTTP, MCP and chat; and
4. rejects an identifier already active on another document with
   `project_id_conflict`.

Retraction clears the active project projection. Re-indexing and re-importing
preserve metadata as revision data; replacement revisions do not become public
until explicitly published.

## Hosted rollout order

1. Back up and verify the isolated PostgreSQL migration with
   `scripts/verify_knowledge_database.sh`.
2. Apply migration `20261230090000_ProjectDocumentMetadata` with the dedicated
   migration role.
3. Grant only the public read role access to the new view:

   ```sql
   GRANT SELECT ON knowledge.published_projects TO knowledge_public_reader;
   ```

4. Verify that the public role can select the view and cannot select
   `knowledge.revisions`, `knowledge.documents` or draft metadata.
5. Deploy the application code.

Deploying code before the migration and grant is unsupported. A configured
published reader failure is surfaced as unavailable instead of falling back to
stale static project data.

## Rollback

Keep the static catalog and do not import real project content until the
isolated database checks pass. Application rollback is separate from database
rollback. Reversing this additive migration requires a separately reviewed
operation and must drop application usage of the view first.
