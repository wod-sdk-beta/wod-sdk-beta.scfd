-- Puts the old names back, in the tables, the constraints, the indexes and the stored JSON.

DO $$
BEGIN
    IF to_regclass('scfd.post_publishers') IS NOT NULL THEN
        ALTER TABLE scfd.post_publishers RENAME TO source_groups;
    END IF;
    IF EXISTS (SELECT 1 FROM pg_attribute WHERE attrelid = 'scfd.sources'::regclass AND attname = 'post_publisher_id' AND NOT attisdropped) THEN
        ALTER TABLE scfd.sources RENAME COLUMN post_publisher_id TO group_id;
    END IF;
    IF EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = 'scfd.sources'::regclass AND conname = 'fk_sources_post_publisher') THEN
        ALTER TABLE scfd.sources RENAME CONSTRAINT fk_sources_post_publisher TO fk_sources_group;
    END IF;
END
$$;

-- an index first, which renames the constraint it backs; then the checks and not-null constraints
DO $$
DECLARE
    item record;
BEGIN
    FOR item IN
        SELECT c.relname AS name FROM pg_class c
        WHERE c.relnamespace = 'scfd'::regnamespace AND c.relkind = 'i' AND strpos(c.relname, 'post_publishers') > 0
    LOOP
        EXECUTE format('ALTER INDEX scfd.%I RENAME TO %I', item.name, replace(item.name, 'post_publishers', 'source_groups'));
    END LOOP;

    FOR item IN
        SELECT con.conname AS name FROM pg_constraint con
        WHERE con.conrelid = 'scfd.source_groups'::regclass AND strpos(con.conname, 'post_publishers') > 0
    LOOP
        EXECUTE format('ALTER TABLE scfd.source_groups RENAME CONSTRAINT %I TO %I', item.name, replace(item.name, 'post_publishers', 'source_groups'));
    END LOOP;
END
$$;

CREATE OR REPLACE FUNCTION pg_temp.scfd_key(doc jsonb, old_key text, new_key text) RETURNS jsonb LANGUAGE sql IMMUTABLE AS $$
    SELECT CASE WHEN doc ? old_key THEN (doc - old_key) || jsonb_build_object(new_key, doc -> old_key) ELSE doc END
$$;

CREATE OR REPLACE FUNCTION pg_temp.scfd_refs(refs jsonb) RETURNS jsonb LANGUAGE sql IMMUTABLE AS $$
    SELECT coalesce(jsonb_agg(pg_temp.scfd_key(
        CASE WHEN jsonb_typeof(item -> 'context') = 'object'
            THEN jsonb_set(item, '{context}', pg_temp.scfd_key(item -> 'context', 'postPublisher', 'sourceGroup'))
            ELSE item END, 'postPublisherId', 'groupId') ORDER BY position), '[]'::jsonb)
    FROM jsonb_array_elements(refs) WITH ORDINALITY AS entry(item, position)
$$;

UPDATE scfd.subscriptions
SET selector = jsonb_set(selector, '{sources,include}', pg_temp.scfd_refs(selector #> '{sources,include}'))
WHERE jsonb_typeof(selector #> '{sources,include}') = 'array'
    AND EXISTS (SELECT 1 FROM jsonb_array_elements(selector #> '{sources,include}') item
        WHERE item ? 'postPublisherId' OR item->'context' ? 'postPublisher');

UPDATE scfd.subscriptions
SET selector = jsonb_set(selector, '{sources,exclude}', pg_temp.scfd_refs(selector #> '{sources,exclude}'))
WHERE jsonb_typeof(selector #> '{sources,exclude}') = 'array'
    AND EXISTS (SELECT 1 FROM jsonb_array_elements(selector #> '{sources,exclude}') item
        WHERE item ? 'postPublisherId' OR item->'context' ? 'postPublisher');

UPDATE scfd.subscription_selectors
SET selector = jsonb_set(selector, '{sources,include}', pg_temp.scfd_refs(selector #> '{sources,include}'))
WHERE jsonb_typeof(selector #> '{sources,include}') = 'array'
    AND EXISTS (SELECT 1 FROM jsonb_array_elements(selector #> '{sources,include}') item
        WHERE item ? 'postPublisherId' OR item->'context' ? 'postPublisher');

UPDATE scfd.subscription_selectors
SET selector = jsonb_set(selector, '{sources,exclude}', pg_temp.scfd_refs(selector #> '{sources,exclude}'))
WHERE jsonb_typeof(selector #> '{sources,exclude}') = 'array'
    AND EXISTS (SELECT 1 FROM jsonb_array_elements(selector #> '{sources,exclude}') item
        WHERE item ? 'postPublisherId' OR item->'context' ? 'postPublisher');

UPDATE scfd.subscriptions
SET context = pg_temp.scfd_key(context, 'postPublisher', 'sourceGroup')
WHERE context ? 'postPublisher';

UPDATE scfd.subscription_event
SET matched = jsonb_set(matched, '{context}', pg_temp.scfd_key(matched -> 'context', 'postPublisher', 'sourceGroup'))
WHERE matched -> 'context' ? 'postPublisher';

UPDATE scfd.subscription_event
SET payload = jsonb_set(payload, '{context}', pg_temp.scfd_key(payload -> 'context', 'postPublisher', 'sourceGroup'))
WHERE payload -> 'context' ? 'postPublisher';

UPDATE scfd.search_snapshots
SET criteria = pg_temp.scfd_key(pg_temp.scfd_key(criteria, 'includePostPublisherIds', 'includeSourceGroupIds'), 'excludePostPublisherIds', 'excludeSourceGroupIds')
WHERE criteria ? 'includePostPublisherIds' OR criteria ? 'excludePostPublisherIds';

DROP FUNCTION pg_temp.scfd_refs(jsonb);
DROP FUNCTION pg_temp.scfd_key(jsonb, text, text);
