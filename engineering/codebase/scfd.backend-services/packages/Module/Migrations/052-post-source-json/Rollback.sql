-- Puts the old names back in the stored JSON.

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
        pg_temp.scfd_child(item, 'context', 'postSourceChannel', 'sourceChannel'), 'postSourceId', 'sourceId') ORDER BY position), '[]'::jsonb)
    FROM jsonb_array_elements(refs) WITH ORDINALITY AS entry(item, position)
$$;

UPDATE scfd.subscriptions
SET selector = pg_temp.scfd_key(selector, 'postSources', 'sources')
WHERE selector ? 'postSources';

UPDATE scfd.subscriptions
SET selector = jsonb_set(selector, '{sources,include}', pg_temp.scfd_refs(selector #> '{sources,include}'))
WHERE jsonb_typeof(selector #> '{sources,include}') = 'array'
    AND EXISTS (SELECT 1 FROM jsonb_array_elements(selector #> '{sources,include}') item
        WHERE item ? 'postSourceId' OR item->'context' ? 'postSourceChannel');

UPDATE scfd.subscriptions
SET selector = jsonb_set(selector, '{sources,exclude}', pg_temp.scfd_refs(selector #> '{sources,exclude}'))
WHERE jsonb_typeof(selector #> '{sources,exclude}') = 'array'
    AND EXISTS (SELECT 1 FROM jsonb_array_elements(selector #> '{sources,exclude}') item
        WHERE item ? 'postSourceId' OR item->'context' ? 'postSourceChannel');

UPDATE scfd.subscription_selectors
SET selector = pg_temp.scfd_key(selector, 'postSources', 'sources')
WHERE selector ? 'postSources';

UPDATE scfd.subscription_selectors
SET selector = jsonb_set(selector, '{sources,include}', pg_temp.scfd_refs(selector #> '{sources,include}'))
WHERE jsonb_typeof(selector #> '{sources,include}') = 'array'
    AND EXISTS (SELECT 1 FROM jsonb_array_elements(selector #> '{sources,include}') item
        WHERE item ? 'postSourceId' OR item->'context' ? 'postSourceChannel');

UPDATE scfd.subscription_selectors
SET selector = jsonb_set(selector, '{sources,exclude}', pg_temp.scfd_refs(selector #> '{sources,exclude}'))
WHERE jsonb_typeof(selector #> '{sources,exclude}') = 'array'
    AND EXISTS (SELECT 1 FROM jsonb_array_elements(selector #> '{sources,exclude}') item
        WHERE item ? 'postSourceId' OR item->'context' ? 'postSourceChannel');

UPDATE scfd.subscriptions
SET context = pg_temp.scfd_key(context, 'postSourceChannel', 'sourceChannel')
WHERE context ? 'postSourceChannel';

UPDATE scfd.subscription_event
SET matched = pg_temp.scfd_child(matched, 'context', 'postSourceChannel', 'sourceChannel')
WHERE matched -> 'context' ? 'postSourceChannel';

UPDATE scfd.subscription_event
SET matched = jsonb_set(matched, '{clauses}', (
    SELECT coalesce(jsonb_agg(CASE clause #>> '{}'
            WHEN 'postSources' THEN to_jsonb('sources'::text)
            WHEN 'no-post-source' THEN to_jsonb('no-source'::text)
            ELSE clause END ORDER BY position), '[]'::jsonb)
    FROM jsonb_array_elements(matched -> 'clauses') WITH ORDINALITY AS entry(clause, position)))
WHERE jsonb_typeof(matched -> 'clauses') = 'array'
    AND (matched -> 'clauses' ? 'postSources' OR matched -> 'clauses' ? 'no-post-source');

UPDATE scfd.subscription_event
SET payload = pg_temp.scfd_child(payload, 'context', 'postSourceChannel', 'sourceChannel')
WHERE payload -> 'context' ? 'postSourceChannel';

UPDATE scfd.subscription_event
SET payload = jsonb_set(payload, '{links}', (
    SELECT coalesce(jsonb_agg(pg_temp.scfd_key(
            pg_temp.scfd_child(item, 'duplicate', 'referencePostSourceId', 'referenceSourceId'), 'postSourceId', 'sourceId') ORDER BY position), '[]'::jsonb)
    FROM jsonb_array_elements(payload -> 'links') WITH ORDINALITY AS entry(item, position)))
WHERE jsonb_typeof(payload -> 'links') = 'array'
    AND EXISTS (SELECT 1 FROM jsonb_array_elements(payload -> 'links') item
        WHERE item ? 'postSourceId' OR item -> 'duplicate' ? 'referencePostSourceId');

UPDATE scfd.runs
SET frozen = pg_temp.scfd_child(pg_temp.scfd_key(frozen, 'postSource', 'source'),
    'pipeline', 'postSourceId', 'sourceId')
WHERE frozen ? 'postSource' OR frozen -> 'pipeline' ? 'postSourceId';

UPDATE scfd.search_snapshots
SET criteria = pg_temp.scfd_key(pg_temp.scfd_key(criteria, 'includePostSourceIds', 'includeSourceIds'), 'excludePostSourceIds', 'excludeSourceIds')
WHERE criteria ? 'includePostSourceIds' OR criteria ? 'excludePostSourceIds';

UPDATE scfd.subject_relations
SET offer = pg_temp.scfd_key(pg_temp.scfd_key(offer, 'postSourceId', 'sourceId'), 'postSource', 'source')
WHERE offer ? 'postSourceId' OR offer ? 'postSource';

DROP FUNCTION pg_temp.scfd_refs(jsonb);
DROP FUNCTION pg_temp.scfd_child(jsonb, text, text, text);
DROP FUNCTION pg_temp.scfd_key(jsonb, text, text);
