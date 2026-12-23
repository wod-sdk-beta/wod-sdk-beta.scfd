-- lint-allow: index-concurrently pipelines holds tens of rows, so the build blocks its writes for no noticeable time
-- A pipeline a source's plan declares keeps the target's key and the target as last applied; any other holds neither.
ALTER TABLE scfd.pipelines
    ADD COLUMN IF NOT EXISTS target_key text NULL,
    ADD COLUMN IF NOT EXISTS plan jsonb NULL;

ALTER TABLE scfd.pipelines DROP CONSTRAINT IF EXISTS ck_pipelines_target;
ALTER TABLE scfd.pipelines ADD CONSTRAINT ck_pipelines_target CHECK (
    (target_key IS NULL) = (plan IS NULL)
    AND (target_key IS NULL OR (target_key ~ '^[a-z0-9]+(_[a-z0-9]+)*$' AND char_length(target_key) <= 64))) NOT VALID;
ALTER TABLE scfd.pipelines VALIDATE CONSTRAINT ck_pipelines_target;

CREATE UNIQUE INDEX IF NOT EXISTS ux_pipelines_content_source_target
    ON scfd.pipelines (content_source_id, target_key) WHERE target_key IS NOT NULL;
