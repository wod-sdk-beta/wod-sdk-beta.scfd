-- The next start of a release with 097 finds each planned pipeline by its URL again and restores the key.
DROP INDEX IF EXISTS scfd.ux_pipelines_content_source_target;
ALTER TABLE scfd.pipelines DROP CONSTRAINT IF EXISTS ck_pipelines_target;
ALTER TABLE scfd.pipelines DROP COLUMN IF EXISTS plan, DROP COLUMN IF EXISTS target_key;
