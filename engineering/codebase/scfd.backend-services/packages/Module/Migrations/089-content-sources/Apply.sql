-- lint-allow: expand-only a cut-over with no external users: the release that runs it reads a source's identity from content_sources only
-- lint-allow: constraint-not-valid content_sources, post_sources and content_source_categories hold tens of rows, and each check reads each once
-- lint-allow: index-concurrently content_sources and content_publishers hold tens of rows, so the unique constraints build in no noticeable time
-- lint-allow: alter-column-type post_sources and content_source_categories hold tens of rows, so SET NOT NULL scans them for no noticeable time
-- lint-allow: published-tables all three references stay in the same SCFD set, which keeps history in public and its tables in scfd since 032
-- 089-content-sources: a source's identity moves to `scfd.content_sources`; `scfd.post_sources` keeps SCFD's settings.
--   - `content_sources` takes each source's id, key, name, publisher, platform, url, read method and registration flag;
--     its publisher pair (id, key) is one foreign key to `content_publishers (id, key)`, so the key follows the id
--   - `post_sources.id` is a foreign key to `content_sources (id)`; the moved columns are dropped, `updated_at` is filled
--   - `content_source_categories.content_source_id` joins its key in one foreign key to `content_sources (id, key)`;
--     a category whose key names no source is deleted
--   - the legacy keys move to the declared ones, ids kept: publishers `olx`, `joymee`, `hata`, `birbir` take `_uz`, their
--     `{legacy}_website` sources take `{declared}_website`, and an Afisha source becomes `afisha_website`; a taken key is skipped
--   - the catalog keys `ocharo.{legacy}` and `marketplace.{legacy}` move the same way in catalog_sources and post_sources,
--     and the postPublisher context of subscriptions and their selectors follows the publisher renames made
--   - `content_key_rewrites` records each change, so the rollback reverts only those
-- A rerun finds the columns gone and changes nothing
-- (docs: packages/Module/Migrations/migrations.md § Schema).

DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_constraint
                   WHERE conrelid = 'scfd.content_publishers'::regclass AND conname = 'ux_content_publishers_id_key') THEN
        ALTER TABLE scfd.content_publishers ADD CONSTRAINT ux_content_publishers_id_key UNIQUE (id, key);
    END IF;
END
$$;

CREATE TABLE IF NOT EXISTS scfd.content_sources (
    id                     uuid                         NOT NULL,
    key                    varchar(64)                  NOT NULL,
    name                   varchar(200)                 NOT NULL,
    content_publisher_id   uuid                         NOT NULL,
    content_publisher_key  varchar(64)                  NOT NULL,
    platform_instance_type scfd.platform_instance_type  NOT NULL,
    url                    varchar(2048)                NOT NULL,
    read_method            scfd.post_source_read_method NOT NULL,
    is_registered          boolean                      NOT NULL,
    created_at             timestamptz                  NOT NULL,
    updated_at             timestamptz                  NOT NULL,
    CONSTRAINT pk_content_sources PRIMARY KEY (id),
    CONSTRAINT ux_content_sources_key UNIQUE (key),
    CONSTRAINT ux_content_sources_id_key UNIQUE (id, key),
    CONSTRAINT ux_content_sources_address UNIQUE (platform_instance_type, url),
    CONSTRAINT ck_content_sources_key CHECK (key ~ '^[a-z0-9]+(_[a-z0-9]+)*$'),
    CONSTRAINT ck_content_sources_name CHECK (char_length(name) >= 1),
    CONSTRAINT fk_content_sources_content_publisher FOREIGN KEY (content_publisher_id, content_publisher_key)
        REFERENCES scfd.content_publishers (id, key) ON UPDATE CASCADE
);

DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = 'scfd' AND table_name = 'post_sources' AND column_name = 'key') THEN
        EXECUTE $q$
            INSERT INTO scfd.content_sources (id, key, name, content_publisher_id, content_publisher_key, platform_instance_type,
                url, read_method, is_registered, created_at, updated_at)
            SELECT s.id, s.key, s.name, s.post_publisher_id, p.key, s.platform_instance_type,
                s.url, s.read_method, s.is_declared, s.created_at, coalesce(s.updated_at, s.created_at)
            FROM scfd.post_sources s
            JOIN scfd.content_publishers p ON p.id = s.post_publisher_id
            ON CONFLICT (id) DO NOTHING
            $q$;
    END IF;

    IF NOT EXISTS (SELECT 1 FROM pg_constraint
                   WHERE conrelid = 'scfd.post_sources'::regclass AND conname = 'fk_post_sources_content_source') THEN
        ALTER TABLE scfd.post_sources
            ADD CONSTRAINT fk_post_sources_content_source FOREIGN KEY (id) REFERENCES scfd.content_sources (id);
    END IF;
END
$$;

ALTER TABLE scfd.post_sources
    DROP COLUMN IF EXISTS key,
    DROP COLUMN IF EXISTS platform_instance_type,
    DROP COLUMN IF EXISTS url,
    DROP COLUMN IF EXISTS read_method,
    DROP COLUMN IF EXISTS name,
    DROP COLUMN IF EXISTS post_publisher_id,
    DROP COLUMN IF EXISTS is_declared;

UPDATE scfd.post_sources SET updated_at = created_at WHERE updated_at IS NULL;
ALTER TABLE scfd.post_sources ALTER COLUMN updated_at SET NOT NULL;

ALTER TABLE scfd.content_source_categories ADD COLUMN IF NOT EXISTS content_source_id uuid NULL;

UPDATE scfd.content_source_categories c
SET content_source_id = s.id
FROM scfd.content_sources s
WHERE s.key = c.content_source_key AND c.content_source_id IS NULL;

DELETE FROM scfd.content_source_categories WHERE content_source_id IS NULL;

ALTER TABLE scfd.content_source_categories ALTER COLUMN content_source_id SET NOT NULL;

DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_constraint
                   WHERE conrelid = 'scfd.content_source_categories'::regclass AND conname = 'fk_content_source_categories_content_source') THEN
        ALTER TABLE scfd.content_source_categories
            ADD CONSTRAINT fk_content_source_categories_content_source FOREIGN KEY (content_source_id, content_source_key)
                REFERENCES scfd.content_sources (id, key) ON UPDATE CASCADE;
    END IF;
END
$$;

-- The publisher renames cascade to content_sources.content_publisher_key and source renames to the categories.
-- A declared key may already exist before 089. Record only rows that actually change.
CREATE TABLE IF NOT EXISTS scfd.content_key_rewrites (
    target   varchar(32)  NOT NULL,
    row_ref  varchar(200) NOT NULL,
    old_key  varchar(200) NOT NULL,
    new_key  varchar(200) NOT NULL,
    CONSTRAINT pk_content_key_rewrites PRIMARY KEY (target, row_ref, old_key)
);

WITH changed AS (
    UPDATE scfd.content_publishers p
    SET key = m.declared, updated_at = now()
    FROM (VALUES ('olx', 'olx_uz'), ('joymee', 'joymee_uz'), ('hata', 'hata_uz'), ('birbir', 'birbir_uz')) AS m (legacy, declared)
    WHERE p.key = m.legacy
        AND NOT EXISTS (SELECT 1 FROM scfd.content_publishers taken WHERE taken.key = m.declared)
    RETURNING p.id, m.legacy, m.declared
)
INSERT INTO scfd.content_key_rewrites (target, row_ref, old_key, new_key)
SELECT 'publisher', id::text, legacy, declared FROM changed
ON CONFLICT DO NOTHING;

WITH candidates AS (
    SELECT s.id, s.key AS legacy, m.declared,
           row_number() OVER (PARTITION BY m.declared ORDER BY m.priority) AS position
    FROM scfd.content_sources s
    JOIN (VALUES ('olx_website', 'olx_uz_website', 1), ('joymee_website', 'joymee_uz_website', 1),
                 ('hata_website', 'hata_uz_website', 1), ('birbir_website', 'birbir_uz_website', 1),
                 ('afisha_fashion', 'afisha_website', 1), ('afisha_exhibitions_ru', 'afisha_website', 2))
        AS m (legacy, declared, priority) ON m.legacy = s.key
    WHERE NOT EXISTS (SELECT 1 FROM scfd.content_sources taken WHERE taken.key = m.declared)
), changed AS (
    UPDATE scfd.content_sources s
    SET key = m.declared, updated_at = now()
    FROM candidates m
    WHERE s.id = m.id AND m.position = 1
    RETURNING s.id, m.legacy, m.declared
)
INSERT INTO scfd.content_key_rewrites (target, row_ref, old_key, new_key)
SELECT 'source', id::text, legacy, declared FROM changed
ON CONFLICT DO NOTHING;

WITH pairs AS (
    SELECT c.prefix || '.' || m.legacy AS legacy, c.prefix || '.' || m.declared AS declared
    FROM (VALUES ('olx', 'olx_uz'), ('joymee', 'joymee_uz'), ('hata', 'hata_uz'), ('birbir', 'birbir_uz')) AS m (legacy, declared)
    CROSS JOIN (VALUES ('ocharo'), ('marketplace')) AS c (prefix)
), changed AS (
    UPDATE scfd.catalog_sources c
    SET key = p.declared
    FROM pairs p
    WHERE c.key = p.legacy
        AND NOT EXISTS (SELECT 1 FROM scfd.catalog_sources taken WHERE taken.key = p.declared)
    RETURNING p.legacy, p.declared
)
INSERT INTO scfd.content_key_rewrites (target, row_ref, old_key, new_key)
SELECT 'catalog_source', declared, legacy, declared FROM changed
ON CONFLICT DO NOTHING;

WITH pairs AS (
    SELECT c.prefix || '.' || m.legacy AS legacy, c.prefix || '.' || m.declared AS declared
    FROM (VALUES ('olx', 'olx_uz'), ('joymee', 'joymee_uz'), ('hata', 'hata_uz'), ('birbir', 'birbir_uz')) AS m (legacy, declared)
    CROSS JOIN (VALUES ('ocharo'), ('marketplace')) AS c (prefix)
), changed AS (
    UPDATE scfd.post_sources s
    SET catalog_key = p.declared, updated_at = now()
    FROM pairs p
    WHERE s.catalog_key = p.legacy
        AND NOT EXISTS (SELECT 1 FROM scfd.post_sources taken WHERE taken.catalog_key = p.declared)
    RETURNING s.id, p.legacy, p.declared
)
INSERT INTO scfd.content_key_rewrites (target, row_ref, old_key, new_key)
SELECT 'post_source_catalog', id::text, legacy, declared FROM changed
ON CONFLICT DO NOTHING;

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

-- The postPublisher context follows only the publisher renames recorded above.
DO $$
DECLARE
    rename record;
BEGIN
    FOR rename IN SELECT old_key, new_key FROM scfd.content_key_rewrites WHERE target = 'publisher' ORDER BY old_key LOOP
        WITH changed AS (
            UPDATE scfd.subscriptions s
            SET selector = pg_temp.scfd_selector(s.selector, rename.old_key, rename.new_key)
            WHERE pg_temp.scfd_selector(s.selector, rename.old_key, rename.new_key) IS DISTINCT FROM s.selector
            RETURNING s.id
        )
        INSERT INTO scfd.content_key_rewrites (target, row_ref, old_key, new_key)
        SELECT 'subscription_selector', id::text, rename.old_key, rename.new_key FROM changed
        ON CONFLICT DO NOTHING;

        WITH changed AS (
            UPDATE scfd.subscriptions s
            SET context = pg_temp.scfd_context(s.context, rename.old_key, rename.new_key)
            WHERE s.context ->> 'postPublisher' = rename.old_key
            RETURNING s.id
        )
        INSERT INTO scfd.content_key_rewrites (target, row_ref, old_key, new_key)
        SELECT 'subscription_context', id::text, rename.old_key, rename.new_key FROM changed
        ON CONFLICT DO NOTHING;

        WITH changed AS (
            UPDATE scfd.subscription_selectors s
            SET selector = pg_temp.scfd_selector(s.selector, rename.old_key, rename.new_key)
            WHERE pg_temp.scfd_selector(s.selector, rename.old_key, rename.new_key) IS DISTINCT FROM s.selector
            RETURNING s.subscription_id, s.version
        )
        INSERT INTO scfd.content_key_rewrites (target, row_ref, old_key, new_key)
        SELECT 'selector', subscription_id || ':' || version, rename.old_key, rename.new_key FROM changed
        ON CONFLICT DO NOTHING;
    END LOOP;
END
$$;

DROP FUNCTION pg_temp.scfd_selector(jsonb, text, text);
DROP FUNCTION pg_temp.scfd_side(jsonb, text, text, text);
DROP FUNCTION pg_temp.scfd_refs(jsonb, text, text);
DROP FUNCTION pg_temp.scfd_context(jsonb, text, text);
