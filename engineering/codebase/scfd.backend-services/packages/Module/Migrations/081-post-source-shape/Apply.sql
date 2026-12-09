-- lint-allow: expand-only a cut-over with no external users: the release that runs it writes both shapes and reads the old one
-- lint-allow: constraint-not-valid post_sources holds tens of rows, and the check reads each once
-- lint-allow: index-concurrently post_sources holds tens of rows, so the unique constraints build in no noticeable time
-- lint-allow: alter-column-type post_sources holds tens of rows, so SET NOT NULL scans them for no noticeable time
-- 081-post-source-shape: a post source is addressed by what it is, not by a family and a handle. Adds the snake_case `key`,
-- the native enums `type` (web, telegram, instagram, x, facebook, whats_app, you_tube, threads, tik_tok) and `read_method`
-- (page, sitemap, feed, api), and the canonical `url`, fills them from the family and handle every row keeps, renames
-- `display_name` to a required `name` (a row without one takes its handle, cut to 200), makes the key unique and the pair
-- (type, url) unique, then drops family, handle, posture and authority with their unique index (family, handle) and the two
-- enum types, and `captures.posture`. Every row keeps its id. A row the new shape cannot express (a family with no URL form,
-- or a second row for an address another row holds) is retired: status retired, not declared, key `{publisher}_{type}_legacy`,
-- url `urn:scfd:legacy-source:{id}`. A manual (import-only) web row takes `https://{host}/import`, so it does not share an
-- address with the collection row of the same host. `permission`, `host_state.permission` and `host_policies` stay. A rerun
-- finds every row filled and the legacy columns gone, and changes nothing.

DO $$
BEGIN
    IF to_regtype('scfd.post_source_type') IS NULL THEN
        CREATE TYPE scfd.post_source_type AS ENUM ('web', 'telegram', 'instagram', 'x', 'facebook', 'whats_app', 'you_tube', 'threads', 'tik_tok');
    END IF;
    IF to_regtype('scfd.post_source_read_method') IS NULL THEN
        CREATE TYPE scfd.post_source_read_method AS ENUM ('page', 'sitemap', 'feed', 'api');
    END IF;
END
$$;

ALTER TABLE scfd.post_sources
    ADD COLUMN IF NOT EXISTS key varchar(64) NULL,
    ADD COLUMN IF NOT EXISTS type scfd.post_source_type NULL,
    ADD COLUMN IF NOT EXISTS url varchar(2048) NULL,
    ADD COLUMN IF NOT EXISTS read_method scfd.post_source_read_method NULL;

DO $$
DECLARE
    item record;
    source_type scfd.post_source_type;
    source_url text;
    suffix text;
    base text;
    candidate text;
    ordinal integer;
    expressible boolean;
BEGIN
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                   WHERE table_schema = 'scfd' AND table_name = 'post_sources' AND column_name = 'family') THEN
        RETURN;
    END IF;

    FOR item IN EXECUTE $q$
        SELECT s.id, s.family::text AS family, s.handle, p.key AS publisher_key
        FROM scfd.post_sources s
        JOIN scfd.post_publishers p ON p.id = s.post_publisher_id
        WHERE s.key IS NULL
        ORDER BY s.created_at, s.id
    $q$
    LOOP
        source_type := CASE
            WHEN item.family = 'telegram' THEN 'telegram'
            WHEN item.family = 'instagram' THEN 'instagram'
            WHEN item.family = 'x' THEN 'x'
            WHEN item.family = 'facebook' THEN 'facebook'
            WHEN item.family = 'whatsapp' THEN 'whats_app'
            WHEN item.family = 'youtube' THEN 'you_tube'
            WHEN item.family = 'threads' THEN 'threads'
            WHEN item.family = 'tiktok' THEN 'tik_tok'
            ELSE 'web'
        END;
        source_url := CASE source_type
            WHEN 'web' THEN 'https://' || item.handle || CASE WHEN item.family = 'manual' THEN '/import' ELSE '/' END
            WHEN 'telegram' THEN 'https://t.me/' || regexp_replace(item.handle, '^tg:', '')
            WHEN 'instagram' THEN 'https://www.instagram.com/' || item.handle || '/'
            ELSE NULL
        END;
        expressible := source_url IS NOT NULL
            AND NOT EXISTS (SELECT 1 FROM scfd.post_sources WHERE type = source_type AND url = source_url);
        suffix := CASE source_type WHEN 'web' THEN 'website' ELSE source_type::text END;
        base := item.publisher_key || '_' || suffix;
        IF NOT expressible THEN
            base := base || '_legacy';
            source_url := 'urn:scfd:legacy-source:' || item.id;
        END IF;
        candidate := left(base, 64);
        ordinal := 1;
        WHILE EXISTS (SELECT 1 FROM scfd.post_sources WHERE key = candidate) LOOP
            ordinal := ordinal + 1;
            candidate := rtrim(left(base, 64 - length(ordinal::text) - 1), '_') || '_' || ordinal;
        END LOOP;
        UPDATE scfd.post_sources
        SET key = candidate,
            type = source_type,
            url = source_url,
            read_method = CASE
                WHEN item.family = 'site' THEN 'sitemap'
                WHEN item.family = 'feed' THEN 'feed'
                WHEN item.family IN ('api', 'instagram') THEN 'api'
                ELSE 'page'
            END::scfd.post_source_read_method,
            status = CASE WHEN expressible THEN status ELSE 'retired' END,
            state_since = CASE WHEN expressible OR status = 'retired' THEN state_since ELSE now() END,
            is_declared = CASE WHEN expressible THEN is_declared ELSE false END,
            updated_at = CASE WHEN expressible THEN updated_at ELSE now() END
        WHERE id = item.id;
    END LOOP;
END
$$;

ALTER TABLE scfd.post_sources
    ALTER COLUMN key SET NOT NULL,
    ALTER COLUMN type SET NOT NULL,
    ALTER COLUMN url SET NOT NULL,
    ALTER COLUMN read_method SET NOT NULL;

ALTER TABLE scfd.post_sources DROP CONSTRAINT IF EXISTS ck_post_sources_key;
ALTER TABLE scfd.post_sources ADD CONSTRAINT ck_post_sources_key CHECK (key ~ '^[a-z0-9]+(_[a-z0-9]+)*$');

DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM information_schema.columns
               WHERE table_schema = 'scfd' AND table_name = 'post_sources' AND column_name = 'display_name') THEN
        ALTER TABLE scfd.post_sources RENAME COLUMN display_name TO name;
    END IF;

    IF EXISTS (SELECT 1 FROM information_schema.columns
               WHERE table_schema = 'scfd' AND table_name = 'post_sources' AND column_name = 'handle') THEN
        UPDATE scfd.post_sources SET name = left(handle, 200) WHERE name IS NULL;
    END IF;
END
$$;

ALTER TABLE scfd.post_sources ALTER COLUMN name SET NOT NULL;

ALTER TABLE scfd.post_sources DROP CONSTRAINT IF EXISTS ux_post_sources_key;
ALTER TABLE scfd.post_sources ADD CONSTRAINT ux_post_sources_key UNIQUE (key);
ALTER TABLE scfd.post_sources DROP CONSTRAINT IF EXISTS ux_post_sources_address;
ALTER TABLE scfd.post_sources ADD CONSTRAINT ux_post_sources_address UNIQUE (type, url);

ALTER TABLE scfd.post_sources DROP CONSTRAINT IF EXISTS ux_post_sources_handle;
ALTER TABLE scfd.post_sources
    DROP COLUMN IF EXISTS family,
    DROP COLUMN IF EXISTS handle,
    DROP COLUMN IF EXISTS posture,
    DROP COLUMN IF EXISTS authority;

DROP TYPE IF EXISTS scfd.post_source_family;
DROP TYPE IF EXISTS scfd.post_source_posture;

ALTER TABLE scfd.captures DROP COLUMN IF EXISTS posture;
