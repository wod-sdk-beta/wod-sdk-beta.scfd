-- lint-allow: expand-only a cut-over with no external users: the release that runs it writes and reads snake_case keys only
-- lint-allow: constraint-not-valid post_publishers holds a few hundred rows at most, and the check reads each once
-- 059-publisher-snake-keys: a post publisher's key is lowercase snake_case, held by ck_post_publishers_key. Every stored
-- key turns each run of other characters into one underscore; a key another publisher holds takes _2 and on. The same
-- change reaches the catalog keys built from these ids (ocharo.{publisher}, marketplace.{site}) in catalog_sources and
-- post_sources, so an entry turned off stays off, and the postPublisher context of subscriptions and their selectors.
-- Channel ids, search keys and the delivered event history stay. A rerun finds nothing left to rewrite.

DO $$
DECLARE
    item record;
    snake text;
    candidate text;
    ordinal integer;
BEGIN
    FOR item IN
        SELECT id, key FROM scfd.post_publishers WHERE key !~ '^[a-z0-9]+(_[a-z0-9]+)*$' ORDER BY created_at, id
    LOOP
        snake := coalesce(nullif(btrim(regexp_replace(item.key, '[^a-z0-9]+', '_', 'g'), '_'), ''), 'publisher');
        candidate := snake;
        ordinal := 1;
        WHILE EXISTS (SELECT 1 FROM scfd.post_publishers WHERE key = candidate) LOOP
            ordinal := ordinal + 1;
            candidate := rtrim(left(snake, 63 - length(ordinal::text)), '_') || '_' || ordinal;
        END LOOP;
        UPDATE scfd.post_publishers SET key = candidate, updated_at = now() WHERE id = item.id;
    END LOOP;
END
$$;

ALTER TABLE scfd.post_publishers DROP CONSTRAINT IF EXISTS ck_post_publishers_key;
ALTER TABLE scfd.post_publishers ADD CONSTRAINT ck_post_publishers_key CHECK (key ~ '^[a-z0-9]+(_[a-z0-9]+)*$');

UPDATE scfd.catalog_sources
SET key = regexp_replace(key, '-+', '_', 'g')
WHERE key ~ '^(ocharo|marketplace)\..*-';

UPDATE scfd.post_sources
SET catalog_key = regexp_replace(catalog_key, '-+', '_', 'g'), updated_at = now()
WHERE catalog_key ~ '^(ocharo|marketplace)\..*-';

CREATE OR REPLACE FUNCTION pg_temp.scfd_context(context jsonb) RETURNS jsonb LANGUAGE sql IMMUTABLE AS $$
    SELECT CASE WHEN context ->> 'postPublisher' LIKE '%-%'
        THEN jsonb_set(context, '{postPublisher}', to_jsonb(regexp_replace(context ->> 'postPublisher', '-+', '_', 'g')))
        ELSE context END
$$;

CREATE OR REPLACE FUNCTION pg_temp.scfd_refs(refs jsonb) RETURNS jsonb LANGUAGE sql IMMUTABLE AS $$
    SELECT coalesce(jsonb_agg(CASE WHEN jsonb_typeof(item -> 'context') = 'object'
        THEN jsonb_set(item, '{context}', pg_temp.scfd_context(item -> 'context'))
        ELSE item END ORDER BY position), '[]'::jsonb)
    FROM jsonb_array_elements(refs) WITH ORDINALITY AS entry(item, position)
$$;

UPDATE scfd.subscriptions
SET selector = jsonb_set(selector, '{postSources,include}', pg_temp.scfd_refs(selector #> '{postSources,include}'))
WHERE jsonb_typeof(selector #> '{postSources,include}') = 'array'
    AND EXISTS (SELECT 1 FROM jsonb_array_elements(selector #> '{postSources,include}') item
        WHERE item -> 'context' ->> 'postPublisher' LIKE '%-%');

UPDATE scfd.subscriptions
SET selector = jsonb_set(selector, '{postSources,exclude}', pg_temp.scfd_refs(selector #> '{postSources,exclude}'))
WHERE jsonb_typeof(selector #> '{postSources,exclude}') = 'array'
    AND EXISTS (SELECT 1 FROM jsonb_array_elements(selector #> '{postSources,exclude}') item
        WHERE item -> 'context' ->> 'postPublisher' LIKE '%-%');

UPDATE scfd.subscription_selectors
SET selector = jsonb_set(selector, '{postSources,include}', pg_temp.scfd_refs(selector #> '{postSources,include}'))
WHERE jsonb_typeof(selector #> '{postSources,include}') = 'array'
    AND EXISTS (SELECT 1 FROM jsonb_array_elements(selector #> '{postSources,include}') item
        WHERE item -> 'context' ->> 'postPublisher' LIKE '%-%');

UPDATE scfd.subscription_selectors
SET selector = jsonb_set(selector, '{postSources,exclude}', pg_temp.scfd_refs(selector #> '{postSources,exclude}'))
WHERE jsonb_typeof(selector #> '{postSources,exclude}') = 'array'
    AND EXISTS (SELECT 1 FROM jsonb_array_elements(selector #> '{postSources,exclude}') item
        WHERE item -> 'context' ->> 'postPublisher' LIKE '%-%');

UPDATE scfd.subscriptions
SET context = pg_temp.scfd_context(context)
WHERE context ->> 'postPublisher' LIKE '%-%';

DROP FUNCTION pg_temp.scfd_refs(jsonb);
DROP FUNCTION pg_temp.scfd_context(jsonb);
