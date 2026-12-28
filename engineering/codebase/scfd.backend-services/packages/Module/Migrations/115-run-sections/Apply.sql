-- 115-run-sections: the listing each work item was queued for, the listing that last showed each discovery, and the
-- category an item's own page named. Stored rows keep null, which reads "not recorded".
ALTER TABLE scfd.work_item ADD COLUMN IF NOT EXISTS section_url text NULL;
ALTER TABLE scfd.discovery_scopes ADD COLUMN IF NOT EXISTS section_url text NULL;
ALTER TABLE scfd.step_attempts ADD COLUMN IF NOT EXISTS observed_category_path text NULL;
