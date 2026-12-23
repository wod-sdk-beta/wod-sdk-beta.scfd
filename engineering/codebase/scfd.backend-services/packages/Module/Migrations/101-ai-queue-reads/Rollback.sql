-- Older code counts a text's answers from its last change and claims through the key 012 gave the index.
ALTER TABLE scfd.post_revisions DROP COLUMN IF EXISTS prices_hash;
ALTER TABLE scfd.post_revisions DROP COLUMN IF EXISTS content_hash;
DROP INDEX IF EXISTS scfd.ix_post_work_due;
CREATE INDEX IF NOT EXISTS ix_post_work_due ON scfd.post_work (kind, not_before);
