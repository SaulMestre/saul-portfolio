-- Exercise actual PostgreSQL constraints and the pgvector extension.
DO $$
BEGIN
    IF (SELECT count(*) FROM public."__EFMigrationsHistory") <> 6
       OR (SELECT extversion FROM pg_extension WHERE extname = 'vector') IS DISTINCT FROM '0.8.7'
       OR current_setting('server_version_num')::integer / 10000 <> 18 THEN
        RAISE EXCEPTION 'Unexpected migration or database version';
    END IF;
    IF to_regclass('knowledge.chunks_lexical_document_idx') IS NULL THEN
        RAISE EXCEPTION 'Missing lexical index';
    END IF;
    IF (SELECT count(*) FROM knowledge.published_chunks) <> 1 THEN
        RAISE EXCEPTION 'Published revision was not preserved during reapplication';
    END IF;
    UPDATE knowledge.revisions
    SET project_metadata = '{"id":"sample-project","english":{"title":"Sample project","summary":"Summary","detail":"Detail"},"spanish":{"title":"Proyecto de ejemplo","summary":"Resumen","detail":"Detalle"},"technologies":["PostgreSQL"],"href":null}'::jsonb,
        content_start_offset = 1
    WHERE id = '10000000-0000-0000-0000-000000000001';
    UPDATE knowledge.documents
    SET active_project_id = 'sample-project'
    WHERE id = '00000000-0000-0000-0000-000000000001';
    IF (SELECT count(*) FROM knowledge.published_projects) <> 1
       OR (SELECT source_document_id FROM knowledge.published_projects LIMIT 1)
          IS DISTINCT FROM '00000000-0000-0000-0000-000000000001'::uuid THEN
        RAISE EXCEPTION 'Published project projection is invalid';
    END IF;
    BEGIN
        UPDATE knowledge.documents
        SET active_project_id = 'sample-project'
        WHERE id = '00000000-0000-0000-0000-000000000002';
        RAISE EXCEPTION 'Duplicate active project identifier unexpectedly succeeded';
    EXCEPTION WHEN unique_violation THEN NULL;
    END;

    IF (SELECT count(*) FROM knowledge.documents WHERE has_ever_been_published) <> 2
       OR (SELECT has_ever_been_published FROM knowledge.documents
           WHERE id = '00000000-0000-0000-0000-000000000002') THEN
        RAISE EXCEPTION 'Publication history backfill was inaccurate';
    END IF;
    BEGIN
        UPDATE knowledge.documents SET has_ever_been_published = false
        WHERE id = '00000000-0000-0000-0000-000000000001';
        RAISE EXCEPTION 'Active document lost publication history';
    EXCEPTION WHEN check_violation THEN NULL;
    END;

    -- Drafts and approved-but-not-indexed revisions are both valid states.
    IF NOT EXISTS (
        SELECT 1 FROM knowledge.revisions
        WHERE id = '10000000-0000-0000-0000-000000000002'
          AND approved_at IS NULL AND indexed_at IS NULL AND NOT publication_ready
    ) THEN
        RAISE EXCEPTION 'Draft state was not preserved';
    END IF;
    UPDATE knowledge.revisions SET approved_at = now()
    WHERE id = '10000000-0000-0000-0000-000000000002';
    IF NOT EXISTS (
        SELECT 1 FROM knowledge.revisions
        WHERE id = '10000000-0000-0000-0000-000000000002'
          AND approved_at IS NOT NULL AND indexed_at IS NULL AND NOT publication_ready
    ) THEN
        RAISE EXCEPTION 'Approval alone must not make a revision publishable';
    END IF;
    BEGIN
        UPDATE knowledge.revisions SET indexed_at = approved_at - interval '1 second'
        WHERE id = '10000000-0000-0000-0000-000000000002';
        RAISE EXCEPTION 'Indexing before approval unexpectedly succeeded';
    EXCEPTION WHEN check_violation THEN NULL;
    END;
    UPDATE knowledge.revisions SET approved_at = NULL
    WHERE id = '10000000-0000-0000-0000-000000000002';

    BEGIN
        UPDATE knowledge.documents SET published_revision_id = '10000000-0000-0000-0000-000000000002'
        WHERE id = '00000000-0000-0000-0000-000000000001';
        RAISE EXCEPTION 'Draft publication unexpectedly succeeded';
    EXCEPTION WHEN foreign_key_violation THEN NULL;
    END;
    BEGIN
        UPDATE knowledge.documents SET published_revision_id = '10000000-0000-0000-0000-000000000001', has_ever_been_published = true
        WHERE id = '00000000-0000-0000-0000-000000000002';
        RAISE EXCEPTION 'Cross-document publication unexpectedly succeeded';
    EXCEPTION WHEN foreign_key_violation THEN NULL;
    END;
    BEGIN
        UPDATE knowledge.revisions SET indexed_at = NULL
        WHERE id = '10000000-0000-0000-0000-000000000001';
        RAISE EXCEPTION 'Active revision invalidation unexpectedly succeeded';
    EXCEPTION WHEN foreign_key_violation THEN NULL;
    END;
    BEGIN
        UPDATE knowledge.revisions SET indexed_at = now()
        WHERE id = '10000000-0000-0000-0000-000000000002';
        RAISE EXCEPTION 'Unapproved indexing unexpectedly succeeded';
    EXCEPTION WHEN check_violation THEN NULL;
    END;
END $$;

INSERT INTO knowledge.embedding_generations (id, provider, model, model_version, dimensions)
VALUES ('30000000-0000-0000-0000-000000000001', 'fixture', 'synthetic', '1', 3);
INSERT INTO knowledge.embeddings (chunk_id, generation_id, dimensions, embedding)
VALUES
    ('20000000-0000-0000-0000-000000000001', '30000000-0000-0000-0000-000000000001', 3, '[1,0,0]'),
    ('20000000-0000-0000-0000-000000000002', '30000000-0000-0000-0000-000000000001', 3, '[0,1,0]');
DO $$
BEGIN
    BEGIN
        INSERT INTO knowledge.embeddings (chunk_id, generation_id, dimensions, embedding)
        VALUES ('20000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000001', 3, '[1,0]');
        RAISE EXCEPTION 'Wrong vector dimension unexpectedly accepted';
    EXCEPTION WHEN check_violation THEN NULL;
    END;
    BEGIN
        INSERT INTO knowledge.embeddings (chunk_id, generation_id, dimensions, embedding)
        VALUES ('20000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000001', 2, '[1,0]');
        RAISE EXCEPTION 'Wrong generation dimension unexpectedly accepted';
    EXCEPTION WHEN foreign_key_violation THEN NULL;
    END;
END $$;

-- Only these views are granted to the non-owner read role.
CREATE ROLE knowledge_test_reader NOLOGIN;
GRANT USAGE ON SCHEMA knowledge TO knowledge_test_reader;
GRANT SELECT ON knowledge.published_chunks, knowledge.published_embeddings, knowledge.published_projects TO knowledge_test_reader;
-- Administrative records are isolated from the published knowledge reader.
DO $$
BEGIN
    IF has_schema_privilege('knowledge_test_reader', 'administration', 'USAGE')
       OR has_table_privilege('knowledge_test_reader', 'administration.admin_sessions', 'SELECT')
       OR has_table_privilege('knowledge_test_reader', 'administration.idempotency_records', 'SELECT')
       OR has_table_privilege('knowledge_test_reader', 'administration.audit_events', 'SELECT')
       OR has_table_privilege('knowledge_test_reader', 'administration.mfa_challenges', 'SELECT')
       OR has_table_privilege('knowledge_test_reader', 'administration.mfa_owner_state', 'SELECT') THEN
        RAISE EXCEPTION 'Public reader can access administration records';
    END IF;
END $$;
SET ROLE knowledge_test_reader;
DO $$
BEGIN
    IF (SELECT count(*) FROM knowledge.published_chunks) <> 1
       OR EXISTS (SELECT 1 FROM knowledge.published_chunks
                  WHERE id = '20000000-0000-0000-0000-000000000002')
       OR EXISTS (SELECT 1 FROM knowledge.published_chunks
                  WHERE id = '20000000-0000-0000-0000-000000000003') THEN
        RAISE EXCEPTION 'Private or draft content visible';
    END IF;
    IF (SELECT count(*) FROM knowledge.published_projects) <> 1 THEN
        RAISE EXCEPTION 'Published project is unavailable to the reader';
    END IF;
    IF (SELECT count(*) FROM knowledge.published_chunks
        WHERE lexical_document @@ plainto_tsquery('pg_catalog.simple', 'architecture')) <> 1
       OR EXISTS (SELECT 1 FROM knowledge.published_chunks
        WHERE lexical_document @@ plainto_tsquery('pg_catalog.simple', 'unpublished')) THEN
        RAISE EXCEPTION 'Lexical baseline exposed private data or missed published text';
    END IF;
    IF (SELECT count(*) FROM knowledge.published_embeddings) <> 1
       OR (SELECT embedding <=> '[1,0,0]'::public.vector FROM knowledge.published_embeddings
           WHERE generation_id = '30000000-0000-0000-0000-000000000001') IS DISTINCT FROM 0::double precision THEN
        RAISE EXCEPTION 'Vector retrieval failed or exposed draft';
    END IF;
    IF has_table_privilege(current_user, 'knowledge.revisions', 'SELECT')
       OR has_table_privilege(current_user, 'knowledge.chunks', 'SELECT')
       OR has_table_privilege(current_user, 'knowledge.embeddings', 'SELECT')
       OR has_table_privilege(current_user, 'knowledge.documents', 'UPDATE') THEN
        RAISE EXCEPTION 'Reader has base-table access';
    END IF;
    BEGIN
        PERFORM content FROM knowledge.revisions;
        RAISE EXCEPTION 'Reader directly accessed original content';
    EXCEPTION WHEN insufficient_privilege THEN NULL;
    END;
    IF NOT has_table_privilege(current_user, 'knowledge.published_projects', 'SELECT') THEN
        RAISE EXCEPTION 'Reader cannot read the published project view';
    END IF;
    BEGIN
        UPDATE knowledge.documents SET published_revision_id = NULL;
        RAISE EXCEPTION 'Reader wrote publication state';
    EXCEPTION WHEN insufficient_privilege THEN NULL;
    END;
END $$;
RESET ROLE;

-- Publish a replacement atomically. The old content is no longer visible.
BEGIN;
UPDATE knowledge.revisions SET approved_at = now(), indexed_at = now()
WHERE id = '10000000-0000-0000-0000-000000000002';
UPDATE knowledge.documents SET published_revision_id = '10000000-0000-0000-0000-000000000002'
WHERE id = '00000000-0000-0000-0000-000000000001';
COMMIT;
SET ROLE knowledge_test_reader;
DO $$
BEGIN
    IF (SELECT array_agg(id) FROM knowledge.published_chunks)
       IS DISTINCT FROM ARRAY['20000000-0000-0000-0000-000000000002'::uuid] THEN
        RAISE EXCEPTION 'Replacement publication is not isolated';
    END IF;
END $$;
RESET ROLE;
UPDATE knowledge.documents SET published_revision_id = NULL
WHERE id = '00000000-0000-0000-0000-000000000001';
SET ROLE knowledge_test_reader;
DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM knowledge.published_chunks)
       OR EXISTS (SELECT 1 FROM knowledge.published_embeddings) THEN
        RAISE EXCEPTION 'Retracted knowledge remains visible';
    END IF;
END $$;
RESET ROLE;
-- Exact boundary and bounded maintenance under the non-owner runtime role.
CREATE ROLE knowledge_test_retention NOLOGIN;
GRANT USAGE ON SCHEMA administration TO knowledge_test_retention;
GRANT SELECT, INSERT ON administration.audit_events TO knowledge_test_retention;
GRANT EXECUTE ON FUNCTION administration.prune_audit_events() TO knowledge_test_retention;
DO $$
BEGIN
    IF has_function_privilege('knowledge_test_reader', 'administration.prune_audit_events()', 'EXECUTE') THEN
        RAISE EXCEPTION 'Public reader can prune audit data';
    END IF;
END $$;
BEGIN;
INSERT INTO administration.audit_events (event_id, occurred_at, operation, outcome)
SELECT gen_random_uuid(), transaction_timestamp() - interval '100 days', 'fixture', 'old'
FROM generate_series(1, 501);
INSERT INTO administration.audit_events (event_id, occurred_at, operation, outcome)
VALUES (gen_random_uuid(), transaction_timestamp() - interval '2160 hours', 'fixture', 'boundary'),
       (gen_random_uuid(), transaction_timestamp(), 'fixture', 'recent');
SET LOCAL ROLE knowledge_test_retention;
DO $$
BEGIN
    BEGIN
        DELETE FROM administration.audit_events;
        RAISE EXCEPTION 'Runtime direct DELETE unexpectedly succeeded';
    EXCEPTION WHEN insufficient_privilege THEN NULL;
    END;
    BEGIN
        UPDATE administration.audit_events SET outcome = 'changed';
        RAISE EXCEPTION 'Runtime direct UPDATE unexpectedly succeeded';
    EXCEPTION WHEN insufficient_privilege THEN NULL;
    END;
    IF administration.prune_audit_events() <> 500 THEN
        RAISE EXCEPTION 'Retention did not remove the first batch';
    END IF;
    IF (SELECT count(*) FROM administration.audit_events) <> 5 THEN
        RAISE EXCEPTION 'Retention did not enforce its batch limit';
    END IF;
    IF administration.prune_audit_events() <> 3 THEN
        RAISE EXCEPTION 'Retention did not remove the remaining old records';
    END IF;
    IF administration.prune_audit_events() <> 0 THEN
        RAISE EXCEPTION 'Retention removed ineligible records';
    END IF;
    IF (SELECT count(*) FROM administration.audit_events) <> 2
       OR NOT EXISTS (SELECT 1 FROM administration.audit_events WHERE outcome = 'boundary')
       OR NOT EXISTS (SELECT 1 FROM administration.audit_events WHERE outcome = 'recent') THEN
        RAISE EXCEPTION 'Retention did not preserve the exact cutoff and recent records';
    END IF;
END $$;
RESET ROLE;
DO $$
BEGIN
    IF NOT (SELECT has_ever_been_published FROM knowledge.documents
        WHERE id = '00000000-0000-0000-0000-000000000003')
       OR EXISTS (SELECT 1 FROM knowledge.published_chunks) THEN
        RAISE EXCEPTION 'Retention changed withdrawal state or public visibility';
    END IF;
END $$;
COMMIT;
SELECT 'Knowledge persistence integration checks passed' AS result;
