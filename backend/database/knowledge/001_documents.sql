-- Apply with psql -X -v ON_ERROR_STOP=1. Run by the migration owner only.
BEGIN;
CREATE SCHEMA IF NOT EXISTS knowledge;
REVOKE ALL ON SCHEMA knowledge FROM PUBLIC;
CREATE TABLE IF NOT EXISTS knowledge.schema_migrations (
    version integer PRIMARY KEY,
    applied_at timestamptz NOT NULL DEFAULT now()
);
SELECT NOT EXISTS (
    SELECT 1 FROM knowledge.schema_migrations WHERE version = 1
) AS apply_migration \gset
\if :apply_migration
CREATE TABLE knowledge.documents (
    id uuid PRIMARY KEY,
    created_at timestamptz NOT NULL DEFAULT now(),
    published_revision_id uuid,
    publication_ready boolean GENERATED ALWAYS AS (
        CASE WHEN published_revision_id IS NOT NULL THEN true ELSE NULL END
    ) STORED
);
CREATE TABLE knowledge.revisions (
    id uuid PRIMARY KEY,
    document_id uuid NOT NULL REFERENCES knowledge.documents(id),
    revision_number integer NOT NULL CHECK (revision_number > 0),
    title text NOT NULL CHECK (char_length(btrim(title)) BETWEEN 1 AND 200),
    locale text NOT NULL CHECK (locale IN ('es', 'en')),
    source_reference text NOT NULL CHECK (char_length(btrim(source_reference)) BETWEEN 1 AND 2000),
    content text NOT NULL CHECK (octet_length(content) BETWEEN 1 AND 262144 AND btrim(content) <> ''),
    content_hash text NOT NULL CHECK (content_hash ~ '^[0-9a-f]{64}$'),
    created_at timestamptz NOT NULL DEFAULT now(),
    approved_at timestamptz CHECK (approved_at >= created_at),
    indexed_at timestamptz CHECK (
        indexed_at IS NULL OR (approved_at IS NOT NULL AND indexed_at >= approved_at)
    ),
    publication_ready boolean GENERATED ALWAYS AS (
        approved_at IS NOT NULL AND indexed_at IS NOT NULL
    ) STORED,
    UNIQUE (document_id, revision_number),
    UNIQUE (document_id, id, publication_ready)
);
-- The pointer cannot reference a different document or an unapproved/unindexed revision.
ALTER TABLE knowledge.documents ADD CONSTRAINT active_revision
    FOREIGN KEY (id, published_revision_id, publication_ready)
    REFERENCES knowledge.revisions(document_id, id, publication_ready);

CREATE TABLE knowledge.chunks (
    id uuid PRIMARY KEY,
    revision_id uuid NOT NULL REFERENCES knowledge.revisions(id),
    ordinal integer NOT NULL CHECK (ordinal >= 0),
    start_offset integer NOT NULL CHECK (start_offset >= 0),
    end_offset integer NOT NULL CHECK (end_offset > start_offset),
    passage text NOT NULL CHECK (char_length(btrim(passage)) BETWEEN 1 AND 8000),
    UNIQUE (revision_id, ordinal)
);
-- Source references and original documents are intentionally not exposed.
CREATE VIEW knowledge.published_chunks WITH (security_barrier = true) AS
SELECT c.id, r.document_id, r.id AS revision_id, r.title, r.locale,
       c.ordinal, c.passage, r.approved_at
FROM knowledge.documents d
JOIN knowledge.revisions r ON r.document_id = d.id AND r.id = d.published_revision_id
JOIN knowledge.chunks c ON c.revision_id = r.id
WHERE r.publication_ready;
REVOKE ALL ON ALL TABLES IN SCHEMA knowledge FROM PUBLIC;
INSERT INTO knowledge.schema_migrations (version) VALUES (1);
\endif
COMMIT;
