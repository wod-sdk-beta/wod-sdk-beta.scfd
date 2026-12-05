-- lint-allow: expand-only a rename with no external users: the release that runs it reads only the new names
-- 049-post-publishers: a source group is a post publisher. Renames scfd.source_groups to scfd.post_publishers,
-- scfd.sources.group_id to post_publisher_id, and the constraints and indexes named after them. The stored JSON the code
-- reads back takes the new names too: a selector ref's groupId, the context key sourceGroup (subscriptions, selector
-- refs, delivered events) and the search snapshots' publisher filters. A rerun finds nothing left to do.

DO $$
BEGIN
    IF to_regclass('scfd.source_groups') IS NOT NULL THEN
        ALTER TABLE scfd.source_groups RENAME TO post_publishers;
    END IF;
    IF EXISTS (SELECT 1 FROM pg_attribute WHERE attrelid = 'scfd.sources'::regclass AND attname = 'group_id' AND NOT attisdropped) THEN
        ALTER TABLE scfd.sources RENAME COLUMN group_id TO post_publisher_id;
    END IF;
    IF EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = 'scfd.sources'::regclass AND conname = 'fk_sources_group') THEN
        ALTER TABLE scfd.sources RENAME CONSTRAINT fk_sources_group TO fk_sources_post_publisher;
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
        WHERE c.relnamespace = 'scfd'::regnamespace AND c.relkind = 'i' AND strpos(c.relname, 'source_groups') > 0
    LOOP
        EXECUTE format('ALTER INDEX scfd.%I RENAME TO %I', item.name, replace(item.name, 'source_groups', 'post_publishers'));
    END LOOP;

    FOR item IN
        SELECT con.conname AS name FROM pg_constraint con
        WHERE con.conrelid = 'scfd.post_publishers'::regclass AND strpos(con.conname, 'source_groups') > 0
    LOOP
        EXECUTE format('ALTER TABLE scfd.post_publishers RENAME CONSTRAINT %I TO %I', item.name, replace(item.name, 'source_groups', 'post_publishers'));
    END LOOP;
END
$$;

CREATE OR REPLACE FUNCTION pg_temp.scfd_key(doc jsonb, old_key text, new_key text) RETURNS jsonb LANGUAGE sql IMMUTABLE AS $$
    SELECT CASE WHEN doc ? old_key THEN (doc - old_key) || jsonb_build_object(new_key, doc -> old_key) ELSE doc END
$$;

CREATE OR REPLACE FUNCTION pg_temp.scfd_refs(refs jsonb) RETURNS jsonb LANGUAGE sql IMMUTABLE AS $$
    SELECT coalesce(jsonb_agg(pg_temp.scfd_key(
        CASE WHEN jsonb_typeof(item -> 'context') = 'object'
            THEN jsonb_set(item, '{context}', pg_temp.scfd_key(item -> 'context', 'sourceGroup', 'postPublisher'))
            ELSE item END, 'groupId', 'postPublisherId') ORDER BY position), '[]'::jsonb)
    FROM jsonb_array_elements(refs) WITH ORDINALITY AS entry(item, position)
$$;

UPDATE scfd.subscriptions
SET selector = jsonb_set(selector, '{sources,include}', pg_temp.scfd_refs(selector #> '{sources,include}'))
WHERE jsonb_typeof(selector #> '{sources,include}') = 'array'
    AND EXISTS (SELECT 1 FROM jsonb_array_elements(selector #> '{sources,include}') item
        WHERE item ? 'groupId' OR item->'context' ? 'sourceGroup');

UPDATE scfd.subscriptions
SET selector = jsonb_set(selector, '{sources,exclude}', pg_temp.scfd_refs(selector #> '{sources,exclude}'))
WHERE jsonb_typeof(selector #> '{sources,exclude}') = 'array'
    AND EXISTS (SELECT 1 FROM jsonb_array_elements(selector #> '{sources,exclude}') item
        WHERE item ? 'groupId' OR item->'context' ? 'sourceGroup');

UPDATE scfd.subscription_selectors
SET selector = jsonb_set(selector, '{sources,include}', pg_temp.scfd_refs(selector #> '{sources,include}'))
WHERE jsonb_typeof(selector #> '{sources,include}') = 'array'
    AND EXISTS (SELECT 1 FROM jsonb_array_elements(selector #> '{sources,include}') item
        WHERE item ? 'groupId' OR item->'context' ? 'sourceGroup');

UPDATE scfd.subscription_selectors
SET selector = jsonb_set(selector, '{sources,exclude}', pg_temp.scfd_refs(selector #> '{sources,exclude}'))
WHERE jsonb_typeof(selector #> '{sources,exclude}') = 'array'
    AND EXISTS (SELECT 1 FROM jsonb_array_elements(selector #> '{sources,exclude}') item
        WHERE item ? 'groupId' OR item->'context' ? 'sourceGroup');

UPDATE scfd.subscriptions
SET context = pg_temp.scfd_key(context, 'sourceGroup', 'postPublisher')
WHERE context ? 'sourceGroup';

UPDATE scfd.subscription_event
SET matched = jsonb_set(matched, '{context}', pg_temp.scfd_key(matched -> 'context', 'sourceGroup', 'postPublisher'))
WHERE matched -> 'context' ? 'sourceGroup';

UPDATE scfd.subscription_event
SET payload = jsonb_set(payload, '{context}', pg_temp.scfd_key(payload -> 'context', 'sourceGroup', 'postPublisher'))
WHERE payload -> 'context' ? 'sourceGroup';

UPDATE scfd.search_snapshots
SET criteria = pg_temp.scfd_key(pg_temp.scfd_key(criteria, 'includeSourceGroupIds', 'includePostPublisherIds'), 'excludeSourceGroupIds', 'excludePostPublisherIds')
WHERE criteria ? 'includeSourceGroupIds' OR criteria ? 'excludeSourceGroupIds';

DROP FUNCTION pg_temp.scfd_refs(jsonb);
DROP FUNCTION pg_temp.scfd_key(jsonb, text, text);
