-- Drops the key check and turns the underscores back into hyphens, in the publisher keys, the catalog keys and the
-- postPublisher context. No key held an underscore before 059, so only a doubled hyphen it had collapsed stays single.

ALTER TABLE scfd.post_publishers DROP CONSTRAINT IF EXISTS ck_post_publishers_key;

UPDATE scfd.post_publishers SET key = replace(key, '_', '-'), updated_at = now() WHERE strpos(key, '_') > 0;

UPDATE scfd.catalog_sources SET key = replace(key, '_', '-') WHERE key ~ '^(ocharo|marketplace)\..*_';

UPDATE scfd.post_sources
SET catalog_key = replace(catalog_key, '_', '-'), updated_at = now()
WHERE catalog_key ~ '^(ocharo|marketplace)\..*_';

CREATE OR REPLACE FUNCTION pg_temp.scfd_context(context jsonb) RETURNS jsonb LANGUAGE sql IMMUTABLE AS $$
    SELECT CASE WHEN strpos(context ->> 'postPublisher', '_') > 0
        THEN jsonb_set(context, '{postPublisher}', to_jsonb(replace(context ->> 'postPublisher', '_', '-')))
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
WHERE jsonb_typeof(selector #> '{postSources,include}') = 'array';

UPDATE scfd.subscriptions
SET selector = jsonb_set(selector, '{postSources,exclude}', pg_temp.scfd_refs(selector #> '{postSources,exclude}'))
WHERE jsonb_typeof(selector #> '{postSources,exclude}') = 'array';

UPDATE scfd.subscription_selectors
SET selector = jsonb_set(selector, '{postSources,include}', pg_temp.scfd_refs(selector #> '{postSources,include}'))
WHERE jsonb_typeof(selector #> '{postSources,include}') = 'array';

UPDATE scfd.subscription_selectors
SET selector = jsonb_set(selector, '{postSources,exclude}', pg_temp.scfd_refs(selector #> '{postSources,exclude}'))
WHERE jsonb_typeof(selector #> '{postSources,exclude}') = 'array';

UPDATE scfd.subscriptions
SET context = pg_temp.scfd_context(context)
WHERE strpos(context ->> 'postPublisher', '_') > 0;

DROP FUNCTION pg_temp.scfd_refs(jsonb);
DROP FUNCTION pg_temp.scfd_context(jsonb);
