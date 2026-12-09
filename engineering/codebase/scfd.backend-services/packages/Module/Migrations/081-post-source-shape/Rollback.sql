-- 081-post-source-shape, reversed in the reverse order of Apply: gives each capture a posture again (its source's, else own
-- fetch), rebuilds family, handle, posture and authority and the unique index on (family, handle) from the type, read
-- method, address and permission (a restricted web source returns as manual, an Instagram source as official, any other as
-- own fetch; authority 50), drops the two unique constraints, renames `name` back to a nullable `display_name`, drops the key
-- check, the four columns and the two enum types. A row's handle follows its address: the host of a web source, `tg:` and the
-- channel of a Telegram source, the first path segment of any other; a row that shares a family and handle with an older
-- row keeps its row and takes its id as a suffix; a row Apply retired stays retired, with the handle `legacy-{id}`.
-- A rerun finds nothing left to drop.

CREATE TYPE scfd.post_source_family AS ENUM ('page', 'structured', 'site', 'render', 'api', 'feed', 'link', 'listing', 'telegram',
    'whatsapp', 'instagram', 'facebook', 'youtube', 'threads', 'x', 'tiktok', 'intake', 'manual');
CREATE TYPE scfd.post_source_posture AS ENUM ('official', 'licensed_provider', 'own_fetch', 'consented_intake');

ALTER TABLE scfd.post_sources
    ADD COLUMN family scfd.post_source_family NULL,
    ADD COLUMN handle varchar(255) NULL,
    ADD COLUMN posture scfd.post_source_posture NULL,
    ADD COLUMN authority smallint NULL;

UPDATE scfd.post_sources
SET family = CASE
        WHEN type = 'web' AND permission = 'restricted' THEN 'manual'
        WHEN type = 'web' AND read_method = 'sitemap' THEN 'site'
        WHEN type = 'web' AND read_method = 'feed' THEN 'feed'
        WHEN type = 'web' AND read_method = 'api' THEN 'api'
        WHEN type = 'web' THEN 'page'
        WHEN type = 'whats_app' THEN 'whatsapp'
        WHEN type = 'you_tube' THEN 'youtube'
        WHEN type = 'tik_tok' THEN 'tiktok'
        ELSE type::text
    END::scfd.post_source_family,
    handle = CASE
        WHEN url LIKE 'urn:scfd:legacy-source:%' THEN 'legacy-' || id
        WHEN type = 'web' THEN left(substring(url FROM '^https?://([^/:?#]+)'), 255)
        WHEN type = 'telegram' THEN left('tg:' || coalesce(substring(url FROM '^https?://[^/]+/([^/?#]+)'), ''), 255)
        ELSE left(coalesce(substring(url FROM '^https?://[^/]+/([^/?#]+)'), key), 255)
    END,
    posture = CASE
        WHEN type = 'web' AND permission = 'restricted' THEN 'consented_intake'
        WHEN type = 'instagram' THEN 'official'
        ELSE 'own_fetch'
    END::scfd.post_source_posture,
    authority = 50;

UPDATE scfd.post_sources s
SET handle = left(s.handle, 218) || '~' || s.id
FROM (SELECT id, row_number() OVER (PARTITION BY family, handle ORDER BY created_at, id) AS rank FROM scfd.post_sources) ranked
WHERE ranked.id = s.id AND ranked.rank > 1;

ALTER TABLE scfd.post_sources
    ALTER COLUMN family SET NOT NULL,
    ALTER COLUMN handle SET NOT NULL,
    ALTER COLUMN posture SET NOT NULL,
    ALTER COLUMN authority SET NOT NULL;
ALTER TABLE scfd.post_sources ADD CONSTRAINT ck_post_sources_authority CHECK (authority BETWEEN 0 AND 100);
ALTER TABLE scfd.post_sources ADD CONSTRAINT ux_post_sources_handle UNIQUE (family, handle);

ALTER TABLE scfd.captures ADD COLUMN IF NOT EXISTS posture text NULL;
UPDATE scfd.captures c
SET posture = COALESCE((SELECT s.posture::text FROM scfd.post_sources s WHERE s.id = c.post_source_id), 'own_fetch')
WHERE c.posture IS NULL;
ALTER TABLE scfd.captures ALTER COLUMN posture SET NOT NULL;

ALTER TABLE scfd.post_sources DROP CONSTRAINT IF EXISTS ux_post_sources_address;
ALTER TABLE scfd.post_sources DROP CONSTRAINT IF EXISTS ux_post_sources_key;

DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM information_schema.columns
               WHERE table_schema = 'scfd' AND table_name = 'post_sources' AND column_name = 'name') THEN
        ALTER TABLE scfd.post_sources RENAME COLUMN name TO display_name;
    END IF;
END
$$;
ALTER TABLE scfd.post_sources ALTER COLUMN display_name DROP NOT NULL;

ALTER TABLE scfd.post_sources DROP CONSTRAINT IF EXISTS ck_post_sources_key;

ALTER TABLE scfd.post_sources
    DROP COLUMN IF EXISTS read_method,
    DROP COLUMN IF EXISTS url,
    DROP COLUMN IF EXISTS type,
    DROP COLUMN IF EXISTS key;

DROP TYPE IF EXISTS scfd.post_source_read_method;
DROP TYPE IF EXISTS scfd.post_source_type;
