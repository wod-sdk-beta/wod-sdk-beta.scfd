-- Gives the entity tables, columns, sequence, indexes, constraints and stored values their old names back, as 041 found them.

UPDATE scfd.subject_events SET payload = (payload - 'relatedSubjectId') || jsonb_build_object('relatedEntityId', payload -> 'relatedSubjectId') WHERE payload ? 'relatedSubjectId';
UPDATE scfd.subscription_selectors SET selector = (selector - 'subjectTypes') || jsonb_build_object('entityTypes', selector -> 'subjectTypes') WHERE selector ? 'subjectTypes';
UPDATE scfd.subscriptions SET selector = (selector - 'subjectTypes') || jsonb_build_object('entityTypes', selector -> 'subjectTypes') WHERE selector ? 'subjectTypes';

ALTER TABLE scfd.post_work DROP CONSTRAINT IF EXISTS ck_post_work_kind;
UPDATE scfd.post_work SET kind = 'entity-resolve' WHERE kind = 'subject-resolve';
ALTER TABLE scfd.post_work ADD CONSTRAINT ck_post_work_kind CHECK (kind IN ('post-tags', 'extract-event', 'extract-listing', 'entity-resolve'));

ALTER TABLE scfd.subject_events DROP CONSTRAINT IF EXISTS ck_subject_events_type;
UPDATE scfd.subject_events SET type = 'entity.' || substr(type, 9) WHERE type LIKE 'subject.%';
ALTER TABLE scfd.subject_events ADD CONSTRAINT ck_subject_events_type CHECK (type IN ('entity.created', 'entity.changed', 'entity.merged',
    'entity.split', 'occurrence.added', 'occurrence.changed', 'occurrence.confirmed', 'occurrence.predicted', 'occurrence.removed'));

ALTER SEQUENCE IF EXISTS scfd.subject_events_id_seq RENAME TO entity_events_id_seq;

DO $$
DECLARE
    item record;
    new_name text;
BEGIN
    FOR item IN
        SELECT con.conname AS old_name, con.conrelid, rel.relname AS table_name FROM pg_constraint con JOIN pg_class rel ON rel.oid = con.conrelid
        WHERE con.connamespace = 'scfd'::regnamespace AND con.coninhcount = 0 AND con.conname ~ 'subject' ORDER BY rel.relname, con.conname
    LOOP
        new_name := replace(replace(item.old_name, 'subjects', 'entities'), 'subject', 'entity');
        EXECUTE format('ALTER TABLE scfd.%I RENAME CONSTRAINT %I TO %I', item.table_name, item.old_name, new_name);
    END LOOP;

    FOR item IN
        SELECT c.relname AS old_name FROM pg_class c
        WHERE c.relnamespace = 'scfd'::regnamespace AND c.relkind IN ('i', 'I') AND c.relname ~ 'subject' ORDER BY c.relname
    LOOP
        EXECUTE format('ALTER INDEX scfd.%I RENAME TO %I', item.old_name, replace(replace(item.old_name, 'subjects', 'entities'), 'subject', 'entity'));
    END LOOP;

    FOR item IN
        SELECT * FROM (VALUES ('subjects', 'subject_type'), ('subject_events', 'subject_id'), ('subject_events', 'subject_type'),
            ('subject_keep_apart', 'left_subject_id'), ('subject_keep_apart', 'right_subject_id'), ('subject_occurrences', 'subject_id'),
            ('subject_relations', 'subject_id'), ('post_tags', 'subject_type')) AS columns_to_move(table_name, old_name)
    LOOP
        IF EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = 'scfd' AND table_name = item.table_name AND column_name = item.old_name) THEN
            EXECUTE format('ALTER TABLE scfd.%I RENAME COLUMN %I TO %I', item.table_name, item.old_name, replace(item.old_name, 'subject', 'entity'));
        END IF;
    END LOOP;

    FOR item IN SELECT unnest(ARRAY['subjects', 'subject_events', 'subject_flags', 'subject_keep_apart', 'subject_occurrences', 'subject_relations']) AS old_name
    LOOP
        IF to_regclass(format('scfd.%I', item.old_name)) IS NOT NULL THEN
            EXECUTE format('ALTER TABLE scfd.%I RENAME TO %I', item.old_name, replace(replace(item.old_name, 'subjects', 'entities'), 'subject', 'entity'));
        END IF;
    END LOOP;
END
$$;
