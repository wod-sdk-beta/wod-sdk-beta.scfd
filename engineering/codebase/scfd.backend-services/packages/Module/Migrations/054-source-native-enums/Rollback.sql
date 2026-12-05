-- 054-source-native-enums rollback: the columns are text under their CHECK constraints again, and the types go.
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
    ALTER COLUMN family TYPE text USING family::text,
    ALTER COLUMN posture TYPE text USING posture::text,
    ALTER COLUMN permission TYPE text USING permission::text,
    ALTER COLUMN robots_policy TYPE text USING robots_policy::text,
    ALTER COLUMN state TYPE text USING state::text;

ALTER TABLE scfd.post_sources
    ALTER COLUMN permission SET DEFAULT 'open',
    ALTER COLUMN robots_policy SET DEFAULT 'obey',
    ALTER COLUMN state SET DEFAULT 'active',
    ADD CONSTRAINT ck_post_sources_family CHECK (family IN ('page', 'structured', 'site', 'render', 'api', 'feed', 'link', 'listing', 'telegram', 'whatsapp', 'instagram', 'facebook', 'youtube', 'threads', 'x', 'intake', 'manual')),
    ADD CONSTRAINT ck_post_sources_posture CHECK (posture IN ('official', 'licensed_provider', 'own_fetch', 'consented_intake')),
    ADD CONSTRAINT ck_post_sources_permission CHECK (permission IN ('open', 'restricted', 'granted', 'denied')),
    ADD CONSTRAINT ck_post_sources_robots CHECK (robots_policy IN ('obey', 'ignore')),
    ADD CONSTRAINT ck_post_sources_state CHECK (state IN ('active', 'paused', 'unavailable', 'preview_unavailable', 'quota_exhausted', 'retired'));

DROP TYPE IF EXISTS scfd.post_source_family;
DROP TYPE IF EXISTS scfd.post_source_posture;
DROP TYPE IF EXISTS scfd.post_source_permission;
DROP TYPE IF EXISTS scfd.post_source_robots_policy;
DROP TYPE IF EXISTS scfd.post_source_state;
