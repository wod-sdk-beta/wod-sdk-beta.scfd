-- lint-allow: expand-only a rename with no external users: the release that runs it reads only the new names
-- 052-post-source-json: the stored JSON the code reads back says post source. A selector's sources is postSources, a
-- ref's sourceId is postSourceId and the context key sourceChannel is postSourceChannel (subscriptions, selector
-- history, delivered events); the match clauses sources and no-source are postSources and no-post-source. A delivered
-- event's links, a run's frozen registration, a search snapshot's source filters and a subject relation's offer take
-- the new names too. A rerun finds nothing left to do.

CREATE OR REPLACE FUNCTION pg_temp.scfd_key(doc jsonb, old_key text, new_key text) RETURNS jsonb LANGUAGE sql IMMUTABLE AS $$
    SELECT CASE WHEN doc ? old_key THEN (doc - old_key) || jsonb_build_object(new_key, doc -> old_key) ELSE doc END
$$;

-- renames a key of the object held under one property; a value that is no object stays
CREATE OR REPLACE FUNCTION pg_temp.scfd_child(doc jsonb, child text, old_key text, new_key text) RETURNS jsonb LANGUAGE sql IMMUTABLE AS $$
    SELECT CASE WHEN jsonb_typeof(doc -> child) = 'object'
        THEN jsonb_set(doc, ARRAY[child], pg_temp.scfd_key(doc -> child, old_key, new_key))
        ELSE doc END
$$;

CREATE OR REPLACE FUNCTION pg_temp.scfd_refs(refs jsonb) RETURNS jsonb LANGUAGE sql IMMUTABLE AS $$
    SELECT coalesce(jsonb_agg(pg_temp.scfd_key(
        pg_temp.scfd_child(item, 'context', 'sourceChannel', 'postSourceChannel'), 'sourceId', 'postSourceId') ORDER BY position), '[]'::jsonb)
    FROM jsonb_array_elements(refs) WITH ORDINALITY AS entry(item, position)
$$;

UPDATE scfd.subscriptions
SET selector = pg_temp.scfd_key(selector, 'sources', 'postSources')
WHERE selector ? 'sources';

UPDATE scfd.subscriptions
SET selector = jsonb_set(selector, '{postSources,include}', pg_temp.scfd_refs(selector #> '{postSources,include}'))
WHERE jsonb_typeof(selector #> '{postSources,include}') = 'array'
    AND EXISTS (SELECT 1 FROM jsonb_array_elements(selector #> '{postSources,include}') item
        WHERE item ? 'sourceId' OR item->'context' ? 'sourceChannel');

UPDATE scfd.subscriptions
SET selector = jsonb_set(selector, '{postSources,exclude}', pg_temp.scfd_refs(selector #> '{postSources,exclude}'))
WHERE jsonb_typeof(selector #> '{postSources,exclude}') = 'array'
    AND EXISTS (SELECT 1 FROM jsonb_array_elements(selector #> '{postSources,exclude}') item
        WHERE item ? 'sourceId' OR item->'context' ? 'sourceChannel');

UPDATE scfd.subscription_selectors
SET selector = pg_temp.scfd_key(selector, 'sources', 'postSources')
WHERE selector ? 'sources';

UPDATE scfd.subscription_selectors
SET selector = jsonb_set(selector, '{postSources,include}', pg_temp.scfd_refs(selector #> '{postSources,include}'))
WHERE jsonb_typeof(selector #> '{postSources,include}') = 'array'
    AND EXISTS (SELECT 1 FROM jsonb_array_elements(selector #> '{postSources,include}') item
        WHERE item ? 'sourceId' OR item->'context' ? 'sourceChannel');

UPDATE scfd.subscription_selectors
SET selector = jsonb_set(selector, '{postSources,exclude}', pg_temp.scfd_refs(selector #> '{postSources,exclude}'))
WHERE jsonb_typeof(selector #> '{postSources,exclude}') = 'array'
    AND EXISTS (SELECT 1 FROM jsonb_array_elements(selector #> '{postSources,exclude}') item
        WHERE item ? 'sourceId' OR item->'context' ? 'sourceChannel');

UPDATE scfd.subscriptions
SET context = pg_temp.scfd_key(context, 'sourceChannel', 'postSourceChannel')
WHERE context ? 'sourceChannel';

UPDATE scfd.subscription_event
SET matched = pg_temp.scfd_child(matched, 'context', 'sourceChannel', 'postSourceChannel')
WHERE matched -> 'context' ? 'sourceChannel';

UPDATE scfd.subscription_event
SET matched = jsonb_set(matched, '{clauses}', (
    SELECT coalesce(jsonb_agg(CASE clause #>> '{}'
            WHEN 'sources' THEN to_jsonb('postSources'::text)
            WHEN 'no-source' THEN to_jsonb('no-post-source'::text)
            ELSE clause END ORDER BY position), '[]'::jsonb)
    FROM jsonb_array_elements(matched -> 'clauses') WITH ORDINALITY AS entry(clause, position)))
WHERE jsonb_typeof(matched -> 'clauses') = 'array'
    AND (matched -> 'clauses' ? 'sources' OR matched -> 'clauses' ? 'no-source');

UPDATE scfd.subscription_event
SET payload = pg_temp.scfd_child(payload, 'context', 'sourceChannel', 'postSourceChannel')
WHERE payload -> 'context' ? 'sourceChannel';

UPDATE scfd.subscription_event
SET payload = jsonb_set(payload, '{links}', (
    SELECT coalesce(jsonb_agg(pg_temp.scfd_key(
            pg_temp.scfd_child(item, 'duplicate', 'referenceSourceId', 'referencePostSourceId'), 'sourceId', 'postSourceId') ORDER BY position), '[]'::jsonb)
    FROM jsonb_array_elements(payload -> 'links') WITH ORDINALITY AS entry(item, position)))
WHERE jsonb_typeof(payload -> 'links') = 'array'
    AND EXISTS (SELECT 1 FROM jsonb_array_elements(payload -> 'links') item
        WHERE item ? 'sourceId' OR item -> 'duplicate' ? 'referenceSourceId');

UPDATE scfd.runs
SET frozen = pg_temp.scfd_child(pg_temp.scfd_key(frozen, 'source', 'postSource'),
    'pipeline', 'sourceId', 'postSourceId')
WHERE frozen ? 'source' OR frozen -> 'pipeline' ? 'sourceId';

UPDATE scfd.search_snapshots
SET criteria = pg_temp.scfd_key(pg_temp.scfd_key(criteria, 'includeSourceIds', 'includePostSourceIds'), 'excludeSourceIds', 'excludePostSourceIds')
WHERE criteria ? 'includeSourceIds' OR criteria ? 'excludeSourceIds';

UPDATE scfd.subject_relations
SET offer = pg_temp.scfd_key(pg_temp.scfd_key(offer, 'sourceId', 'postSourceId'), 'source', 'postSource')
WHERE offer ? 'sourceId' OR offer ? 'source';

DROP FUNCTION pg_temp.scfd_refs(jsonb);
DROP FUNCTION pg_temp.scfd_child(jsonb, text, text, text);
DROP FUNCTION pg_temp.scfd_key(jsonb, text, text);
