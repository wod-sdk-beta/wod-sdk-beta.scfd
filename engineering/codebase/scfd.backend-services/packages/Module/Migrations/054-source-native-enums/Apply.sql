-- 054-source-native-enums: the closed vocabularies of scfd.post_sources are Postgres enum types named table and column.
-- The stored labels stay, and the types replace the CHECK constraints. A rerun changes nothing.
-- lint-allow: alter-column-type post_sources holds tens of rows, so the rewrite blocks its writes for no noticeable time
-- lint-allow: expand-only a cut-over with no external users: every stored value is a label of its new type
DO $$
BEGIN
    IF to_regtype('scfd.post_source_family') IS NULL THEN
        CREATE TYPE scfd.post_source_family AS ENUM ('page', 'structured', 'site', 'render', 'api', 'feed', 'link', 'listing', 'telegram', 'whatsapp', 'instagram', 'facebook', 'youtube', 'threads', 'x', 'intake', 'manual');
    END IF;
    IF to_regtype('scfd.post_source_posture') IS NULL THEN
        CREATE TYPE scfd.post_source_posture AS ENUM ('official', 'licensed_provider', 'own_fetch', 'consented_intake');
    END IF;
    IF to_regtype('scfd.post_source_permission') IS NULL THEN
        CREATE TYPE scfd.post_source_permission AS ENUM ('open', 'restricted', 'granted', 'denied');
    END IF;
    IF to_regtype('scfd.post_source_robots_policy') IS NULL THEN
        CREATE TYPE scfd.post_source_robots_policy AS ENUM ('obey', 'ignore');
    END IF;
    IF to_regtype('scfd.post_source_state') IS NULL THEN
        CREATE TYPE scfd.post_source_state AS ENUM ('active', 'paused', 'unavailable', 'preview_unavailable', 'quota_exhausted', 'retired');
    END IF;
END
$$;

ALTER TABLE scfd.post_sources
    DROP CONSTRAINT IF EXISTS ck_post_sources_family,
    DROP CONSTRAINT IF EXISTS ck_post_sources_posture,
    DROP CONSTRAINT IF EXISTS ck_post_sources_permission,
    DROP CONSTRAINT IF EXISTS ck_post_sources_robots,
    DROP CONSTRAINT IF EXISTS ck_post_sources_state,
    ALTER COLUMN permission DROP DEFAULT,
    ALTER COLUMN robots_policy DROP DEFAULT,
    ALTER COLUMN state DROP DEFAULT;

ALTER TABLE scfd.post_sources
    ALTER COLUMN family TYPE scfd.post_source_family USING family::text::scfd.post_source_family,
    ALTER COLUMN posture TYPE scfd.post_source_posture USING posture::text::scfd.post_source_posture,
    ALTER COLUMN permission TYPE scfd.post_source_permission USING permission::text::scfd.post_source_permission,
    ALTER COLUMN robots_policy TYPE scfd.post_source_robots_policy USING robots_policy::text::scfd.post_source_robots_policy,
    ALTER COLUMN state TYPE scfd.post_source_state USING state::text::scfd.post_source_state;

ALTER TABLE scfd.post_sources
    ALTER COLUMN permission SET DEFAULT 'open',
    ALTER COLUMN robots_policy SET DEFAULT 'obey',
    ALTER COLUMN state SET DEFAULT 'active';
