ALTER TABLE scfd.step_attempts DROP COLUMN IF EXISTS observed_category_path;
ALTER TABLE scfd.discovery_scopes DROP COLUMN IF EXISTS section_url;
ALTER TABLE scfd.work_item DROP COLUMN IF EXISTS section_url;
