-- lint-allow: expand-only a cut-over with no external users: the release that runs it states every value and has no created_by
-- 056-drop-post-source-defaults: a writer of a post source states every value, so the column defaults that hid a missing
-- one go. created_by held nothing: no code wrote it.

ALTER TABLE scfd.post_sources
    ALTER COLUMN permission DROP DEFAULT,
    ALTER COLUMN robots_policy DROP DEFAULT,
    ALTER COLUMN authority DROP DEFAULT,
    ALTER COLUMN retention_class DROP DEFAULT,
    ALTER COLUMN capability_policy DROP DEFAULT,
    ALTER COLUMN state DROP DEFAULT,
    ALTER COLUMN model_processing DROP DEFAULT;

ALTER TABLE scfd.post_sources DROP COLUMN IF EXISTS created_by;
