-- Synthetic data only. Applied between migrations to verify an upgrade.
INSERT INTO knowledge.documents (id) VALUES
    ('00000000-0000-0000-0000-000000000001'),
    ('00000000-0000-0000-0000-000000000002');
INSERT INTO knowledge.revisions
    (id, document_id, revision_number, title, locale, source_reference, content, content_hash, approved_at, indexed_at)
VALUES
    ('10000000-0000-0000-0000-000000000001', '00000000-0000-0000-0000-000000000001',
     1, 'Published fixture', 'en', 'operator-only-source', 'Public architecture fixture', repeat('a', 64), now(), now()),
    ('10000000-0000-0000-0000-000000000002', '00000000-0000-0000-0000-000000000001',
     2, 'Draft fixture', 'en', 'operator-only-draft', 'Unpublished replacement fixture', repeat('b', 64), NULL, NULL),
    ('10000000-0000-0000-0000-000000000003', '00000000-0000-0000-0000-000000000002',
     1, 'Private fixture', 'es', 'operator-only-private', 'Documento privado de prueba', repeat('c', 64), NULL, NULL);
INSERT INTO knowledge.chunks (id, revision_id, ordinal, start_offset, end_offset, passage) VALUES
    ('20000000-0000-0000-0000-000000000001', '10000000-0000-0000-0000-000000000001', 0, 0, 27, 'Public architecture fixture'),
    ('20000000-0000-0000-0000-000000000002', '10000000-0000-0000-0000-000000000002', 0, 0, 31, 'Unpublished replacement fixture'),
    ('20000000-0000-0000-0000-000000000003', '10000000-0000-0000-0000-000000000003', 0, 0, 26, 'Documento privado de prueba');
UPDATE knowledge.documents
SET published_revision_id = '10000000-0000-0000-0000-000000000001'
WHERE id = '00000000-0000-0000-0000-000000000001';
