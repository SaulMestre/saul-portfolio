-- Independent index generations keep incompatible models/dimensions apart.
BEGIN;
SELECT EXISTS (
    SELECT 1 FROM knowledge.schema_migrations WHERE version = 1
) AS foundation_exists \gset
\if :foundation_exists
\else
    -- Fail rather than applying a migration out of order.
    SELECT 1 / 0;
\endif
SELECT NOT EXISTS (
    SELECT 1 FROM knowledge.schema_migrations WHERE version = 2
) AS apply_migration \gset
\if :apply_migration
CREATE EXTENSION IF NOT EXISTS vector WITH SCHEMA public;
CREATE TABLE knowledge.embedding_generations (
    id uuid PRIMARY KEY,
    provider text NOT NULL CHECK (char_length(btrim(provider)) BETWEEN 1 AND 120),
    model text NOT NULL CHECK (char_length(btrim(model)) BETWEEN 1 AND 200),
    model_version text NOT NULL CHECK (char_length(btrim(model_version)) BETWEEN 1 AND 120),
    dimensions integer NOT NULL CHECK (dimensions BETWEEN 1 AND 16000),
    created_at timestamptz NOT NULL DEFAULT now(),
    UNIQUE (id, dimensions)
);
CREATE TABLE knowledge.embeddings (
    chunk_id uuid NOT NULL REFERENCES knowledge.chunks(id),
    generation_id uuid NOT NULL,
    dimensions integer NOT NULL,
    embedding public.vector NOT NULL CHECK (public.vector_dims(embedding) = dimensions),
    PRIMARY KEY (chunk_id, generation_id),
    FOREIGN KEY (generation_id, dimensions)
        REFERENCES knowledge.embedding_generations(id, dimensions)
);
-- Retrieval must filter a single generation before comparing vectors.
-- No generation is selected or activated by this migration.
CREATE VIEW knowledge.published_embeddings WITH (security_barrier = true) AS
SELECT c.id AS chunk_id, e.generation_id, e.dimensions, e.embedding
FROM knowledge.published_chunks c
JOIN knowledge.embeddings e ON e.chunk_id = c.id;
REVOKE ALL ON ALL TABLES IN SCHEMA knowledge FROM PUBLIC;
INSERT INTO knowledge.schema_migrations (version) VALUES (2);
\endif
COMMIT;
