-- Add a language-neutral lexical baseline without changing existing chunk IDs.
BEGIN;
SELECT EXISTS (
    SELECT 1 FROM knowledge.schema_migrations WHERE version = 2
) AS foundation_exists \gset
\if :foundation_exists
\else
    SELECT 1 / 0;
\endif
SELECT NOT EXISTS (
    SELECT 1 FROM knowledge.schema_migrations WHERE version = 3
) AS apply_migration \gset
\if :apply_migration
ALTER TABLE knowledge.chunks ADD COLUMN lexical_document tsvector
    GENERATED ALWAYS AS (to_tsvector('pg_catalog.simple'::regconfig, passage)) STORED;
CREATE INDEX chunks_lexical_document_idx ON knowledge.chunks USING gin (lexical_document);

-- Extend the existing restricted view; its grants and publication filter remain intact.
CREATE OR REPLACE VIEW knowledge.published_chunks WITH (security_barrier = true) AS
SELECT c.id, r.document_id, r.id AS revision_id, r.title, r.locale,
       c.ordinal, c.passage, r.approved_at, c.lexical_document
FROM knowledge.documents d
JOIN knowledge.revisions r ON r.document_id = d.id AND r.id = d.published_revision_id
JOIN knowledge.chunks c ON c.revision_id = r.id
WHERE r.publication_ready;
REVOKE ALL ON knowledge.published_chunks FROM PUBLIC;
INSERT INTO knowledge.schema_migrations (version) VALUES (3);
\endif
COMMIT;
