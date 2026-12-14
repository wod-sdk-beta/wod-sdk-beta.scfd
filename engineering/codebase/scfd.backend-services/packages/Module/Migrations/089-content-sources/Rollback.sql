-- lint-allow: expand-only a cut-over with no external users: the release that runs it reads a source's identity from post_sources only
-- lint-allow: constraint-not-valid post_sources holds tens of rows, and each check reads each once
-- lint-allow: index-concurrently post_sources holds tens of rows, so the unique constraints build in no noticeable time
-- lint-allow: alter-column-type post_sources holds tens of rows, so SET NOT NULL scans them for no noticeable time
-- 089-content-sources rollback: restores the schema of 088; the data maps best effort.
--   - only 089's recorded key changes revert, provided the row still has that key and its former key is free
--   - a recorded postPublisher context reverts only with its publisher's key
--   - `post_sources` takes its identity columns back from `content_sources` and keeps the filled `updated_at` values
--   - a content source with no settings row is dropped with `content_sources`

CREATE OR REPLACE FUNCTION pg_temp.scfd_context(context jsonb, legacy text, declared text) RETURNS jsonb LANGUAGE sql IMMUTABLE AS $$
    SELECT CASE WHEN context ->> 'postPublisher' = legacy
        THEN jsonb_set(context, '{postPublisher}', to_jsonb(declared))
        ELSE context END
$$;

CREATE OR REPLACE FUNCTION pg_temp.scfd_refs(refs jsonb, legacy text, declared text) RETURNS jsonb LANGUAGE sql IMMUTABLE AS $$
    SELECT coalesce(jsonb_agg(CASE WHEN jsonb_typeof(item -> 'context') = 'object'
        THEN jsonb_set(item, '{context}', pg_temp.scfd_context(item -> 'context', legacy, declared))
        ELSE item END ORDER BY position), '[]'::jsonb)
    FROM jsonb_array_elements(refs) WITH ORDINALITY AS entry(item, position)
$$;

CREATE OR REPLACE FUNCTION pg_temp.scfd_side(selector jsonb, side text, legacy text, declared text) RETURNS jsonb LANGUAGE sql IMMUTABLE AS $$
    SELECT CASE WHEN jsonb_typeof(selector -> 'postSources' -> side) = 'array'
        THEN jsonb_set(selector, ARRAY['postSources', side], pg_temp.scfd_refs(selector -> 'postSources' -> side, legacy, declared))
        ELSE selector END
$$;

CREATE OR REPLACE FUNCTION pg_temp.scfd_selector(selector jsonb, legacy text, declared text) RETURNS jsonb LANGUAGE sql IMMUTABLE AS $$
    SELECT pg_temp.scfd_side(pg_temp.scfd_side(selector, 'include', legacy, declared), 'exclude', legacy, declared)
$$;

DO $$
DECLARE
    rename record;
    reverted integer;
BEGIN
    IF to_regclass('scfd.content_key_rewrites') IS NOT NULL THEN
        UPDATE scfd.catalog_sources c
        SET key = r.old_key
        FROM scfd.content_key_rewrites r
        WHERE r.target = 'catalog_source' AND c.key = r.row_ref AND c.key = r.new_key
            AND NOT EXISTS (SELECT 1 FROM scfd.catalog_sources taken WHERE taken.key = r.old_key);

        UPDATE scfd.post_sources s
        SET catalog_key = r.old_key, updated_at = now()
        FROM scfd.content_key_rewrites r
        WHERE r.target = 'post_source_catalog' AND s.id::text = r.row_ref AND s.catalog_key = r.new_key
            AND NOT EXISTS (SELECT 1 FROM scfd.post_sources taken WHERE taken.catalog_key = r.old_key);

        UPDATE scfd.content_sources s
        SET key = r.old_key, updated_at = now()
        FROM scfd.content_key_rewrites r
        WHERE r.target = 'source' AND s.id::text = r.row_ref AND s.key = r.new_key
            AND NOT EXISTS (SELECT 1 FROM scfd.content_sources taken WHERE taken.key = r.old_key);

        FOR rename IN SELECT row_ref, old_key, new_key FROM scfd.content_key_rewrites WHERE target = 'publisher' ORDER BY old_key LOOP
            UPDATE scfd.content_publishers p
            SET key = rename.old_key, updated_at = now()
            WHERE p.id::text = rename.row_ref AND p.key = rename.new_key
                AND NOT EXISTS (SELECT 1 FROM scfd.content_publishers taken WHERE taken.key = rename.old_key);
            GET DIAGNOSTICS reverted = ROW_COUNT;
            CONTINUE WHEN reverted = 0;

            UPDATE scfd.subscriptions s
            SET selector = pg_temp.scfd_selector(s.selector, rename.new_key, rename.old_key)
            FROM scfd.content_key_rewrites r
            WHERE r.target = 'subscription_selector' AND r.old_key = rename.old_key AND s.id::text = r.row_ref;

            UPDATE scfd.subscriptions s
            SET context = pg_temp.scfd_context(s.context, rename.new_key, rename.old_key)
            FROM scfd.content_key_rewrites r
            WHERE r.target = 'subscription_context' AND r.old_key = rename.old_key AND s.id::text = r.row_ref;

            UPDATE scfd.subscription_selectors s
            SET selector = pg_temp.scfd_selector(s.selector, rename.new_key, rename.old_key)
            FROM scfd.content_key_rewrites r
            WHERE r.target = 'selector' AND r.old_key = rename.old_key AND s.subscription_id || ':' || s.version = r.row_ref;
        END LOOP;
    END IF;
END
$$;

DROP FUNCTION pg_temp.scfd_selector(jsonb, text, text);
DROP FUNCTION pg_temp.scfd_side(jsonb, text, text, text);
DROP FUNCTION pg_temp.scfd_refs(jsonb, text, text);
DROP FUNCTION pg_temp.scfd_context(jsonb, text, text);

DROP TABLE IF EXISTS scfd.content_key_rewrites;

ALTER TABLE scfd.post_sources
    ADD COLUMN IF NOT EXISTS name varchar(200) NULL,
    ADD COLUMN IF NOT EXISTS post_publisher_id uuid NULL,
    ADD COLUMN IF NOT EXISTS is_declared boolean NULL,
    ADD COLUMN IF NOT EXISTS key varchar(64) NULL,
    ADD COLUMN IF NOT EXISTS platform_instance_type scfd.platform_instance_type NULL,
    ADD COLUMN IF NOT EXISTS url varchar(2048) NULL,
    ADD COLUMN IF NOT EXISTS read_method scfd.post_source_read_method NULL;

DO $$
BEGIN
    IF to_regclass('scfd.content_sources') IS NOT NULL THEN
        EXECUTE $q$
            UPDATE scfd.post_sources p
            SET name = s.name, post_publisher_id = s.content_publisher_id, is_declared = s.is_registered, key = s.key,
                platform_instance_type = s.platform_instance_type, url = s.url, read_method = s.read_method
            FROM scfd.content_sources s
            WHERE s.id = p.id AND p.key IS NULL
            $q$;
    END IF;
END
$$;

ALTER TABLE scfd.post_sources
    ALTER COLUMN name SET NOT NULL,
    ALTER COLUMN post_publisher_id SET NOT NULL,
    ALTER COLUMN is_declared SET NOT NULL,
    ALTER COLUMN key SET NOT NULL,
    ALTER COLUMN platform_instance_type SET NOT NULL,
    ALTER COLUMN url SET NOT NULL,
    ALTER COLUMN read_method SET NOT NULL,
    ALTER COLUMN updated_at DROP NOT NULL,
    DROP CONSTRAINT IF EXISTS fk_post_sources_content_source,
    DROP CONSTRAINT IF EXISTS ck_post_sources_display_name,
    ADD CONSTRAINT ck_post_sources_display_name CHECK (name IS NULL OR char_length(name) >= 1 AND char_length(name) <= 200),
    DROP CONSTRAINT IF EXISTS ck_post_sources_key,
    ADD CONSTRAINT ck_post_sources_key CHECK (key ~ '^[a-z0-9]+(_[a-z0-9]+)*$'),
    DROP CONSTRAINT IF EXISTS ux_post_sources_key,
    ADD CONSTRAINT ux_post_sources_key UNIQUE (key),
    DROP CONSTRAINT IF EXISTS ux_post_sources_address,
    ADD CONSTRAINT ux_post_sources_address UNIQUE (platform_instance_type, url),
    DROP CONSTRAINT IF EXISTS fk_post_sources_post_publisher,
    ADD CONSTRAINT fk_post_sources_post_publisher FOREIGN KEY (post_publisher_id) REFERENCES scfd.content_publishers (id);

ALTER TABLE scfd.content_source_categories
    DROP CONSTRAINT IF EXISTS fk_content_source_categories_content_source,
    DROP COLUMN IF EXISTS content_source_id;

DROP TABLE IF EXISTS scfd.content_sources;

DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = 'scfd.post_sources'::regclass
               AND conname = 'post_sources_platform_instance_type_not_null') THEN
        ALTER TABLE scfd.post_sources RENAME CONSTRAINT post_sources_platform_instance_type_not_null TO post_sources_type_not_null;
    END IF;
END
$$;

ALTER TABLE scfd.content_publishers DROP CONSTRAINT IF EXISTS ux_content_publishers_id_key;
