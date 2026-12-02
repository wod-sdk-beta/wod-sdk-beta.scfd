-- lint-allow: expand-only a name move: SCFD's entity tables, columns, sequence, indexes and constraints take the word subject, and old code reads none of the new names
-- 041-subjects: SCFD's concept of the events and listings resolved from posts is a subject, no longer an entity (decision
-- 2026-12-03: the wow2 .NET conventions keep Entities/ and the *Entity suffix for persistence classes).
--
--   - the six entity tables become subjects, subject_events, subject_flags, subject_keep_apart, subject_occurrences and
--     subject_relations; the identity sequence of the change feed follows
--   - the columns entity_type, entity_id, left_entity_id and right_entity_id (and post_tags.entity_type) take subject
--   - every index and constraint name that holds the word moves with it; a name another object already holds stops the file
--   - the stored values follow: the change feed's entity.* event types become subject.*, the post_work kind entity-resolve
--     becomes subject-resolve, the selector key entityTypes becomes subjectTypes and the feed payload's relatedEntityId
--     becomes relatedSubjectId
--   - only old names and values change, so a rerun finds nothing left to do

DO $$
DECLARE
    item record;
    new_name text;
BEGIN
    FOR item IN SELECT unnest(ARRAY['entities', 'entity_events', 'entity_flags', 'entity_keep_apart', 'entity_occurrences', 'entity_relations']) AS old_name
    LOOP
        IF to_regclass(format('scfd.%I', item.old_name)) IS NOT NULL THEN
            EXECUTE format('ALTER TABLE scfd.%I RENAME TO %I', item.old_name, replace(replace(item.old_name, 'entities', 'subjects'), 'entity', 'subject'));
        END IF;
    END LOOP;

    FOR item IN
        SELECT * FROM (VALUES ('subjects', 'entity_type'), ('subject_events', 'entity_id'), ('subject_events', 'entity_type'),
            ('subject_keep_apart', 'left_entity_id'), ('subject_keep_apart', 'right_entity_id'), ('subject_occurrences', 'entity_id'),
            ('subject_relations', 'entity_id'), ('post_tags', 'entity_type')) AS columns_to_move(table_name, old_name)
    LOOP
        IF EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = 'scfd' AND table_name = item.table_name AND column_name = item.old_name) THEN
            EXECUTE format('ALTER TABLE scfd.%I RENAME COLUMN %I TO %I', item.table_name, item.old_name, replace(item.old_name, 'entity', 'subject'));
        END IF;
    END LOOP;

    -- An index is renamed first, which renames the constraint it backs (primary key, unique); the rest are renamed on their table.
    FOR item IN
        SELECT c.relname AS old_name FROM pg_class c
        WHERE c.relnamespace = 'scfd'::regnamespace AND c.relkind IN ('i', 'I') AND c.relname ~ '(^|[^d])entit(y|ies)' ORDER BY c.relname
    LOOP
        new_name := replace(replace(item.old_name, 'entities', 'subjects'), 'entity', 'subject');
        IF to_regclass(format('scfd.%I', new_name)) IS NOT NULL THEN
            RAISE EXCEPTION '041-subjects: index scfd.% cannot take the name %, which scfd already holds', item.old_name, new_name;
        END IF;
        EXECUTE format('ALTER INDEX scfd.%I RENAME TO %I', item.old_name, new_name);
    END LOOP;

    FOR item IN
        SELECT con.conname AS old_name, con.conrelid, rel.relname AS table_name FROM pg_constraint con JOIN pg_class rel ON rel.oid = con.conrelid
        WHERE con.connamespace = 'scfd'::regnamespace AND con.coninhcount = 0 AND con.conname ~ '(^|[^d])entit(y|ies)' ORDER BY rel.relname, con.conname
    LOOP
        new_name := replace(replace(item.old_name, 'entities', 'subjects'), 'entity', 'subject');
        IF EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = item.conrelid AND conname = new_name) THEN
            RAISE EXCEPTION '041-subjects: constraint % on scfd.% cannot take the name %, which the table already holds', item.old_name, item.table_name, new_name;
        END IF;
        EXECUTE format('ALTER TABLE scfd.%I RENAME CONSTRAINT %I TO %I', item.table_name, item.old_name, new_name);
    END LOOP;
END
$$;

ALTER SEQUENCE IF EXISTS scfd.entity_events_id_seq RENAME TO subject_events_id_seq;

-- The change feed's event types and the queued resolution kind, with the CHECKs that name them.
ALTER TABLE scfd.subject_events DROP CONSTRAINT IF EXISTS ck_subject_events_type;
UPDATE scfd.subject_events SET type = 'subject.' || substr(type, 8) WHERE type LIKE 'entity.%';
ALTER TABLE scfd.subject_events ADD CONSTRAINT ck_subject_events_type CHECK (type IN ('subject.created', 'subject.changed', 'subject.merged',
    'subject.split', 'occurrence.added', 'occurrence.changed', 'occurrence.confirmed', 'occurrence.predicted', 'occurrence.removed')) NOT VALID;
ALTER TABLE scfd.subject_events VALIDATE CONSTRAINT ck_subject_events_type;

ALTER TABLE scfd.post_work DROP CONSTRAINT IF EXISTS ck_post_work_kind;
UPDATE scfd.post_work SET kind = 'subject-resolve' WHERE kind = 'entity-resolve';
ALTER TABLE scfd.post_work ADD CONSTRAINT ck_post_work_kind CHECK (kind IN ('post-tags', 'extract-event', 'extract-listing', 'subject-resolve')) NOT VALID;
ALTER TABLE scfd.post_work VALIDATE CONSTRAINT ck_post_work_kind;

-- Stored JSON keys.
UPDATE scfd.subscriptions SET selector = (selector - 'entityTypes') || jsonb_build_object('subjectTypes', selector -> 'entityTypes') WHERE selector ? 'entityTypes';
UPDATE scfd.subscription_selectors SET selector = (selector - 'entityTypes') || jsonb_build_object('subjectTypes', selector -> 'entityTypes') WHERE selector ? 'entityTypes';
UPDATE scfd.subject_events SET payload = (payload - 'relatedEntityId') || jsonb_build_object('relatedSubjectId', payload -> 'relatedEntityId') WHERE payload ? 'relatedEntityId';
