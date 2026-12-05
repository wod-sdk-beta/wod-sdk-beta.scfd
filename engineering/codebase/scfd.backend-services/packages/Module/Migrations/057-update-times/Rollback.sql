-- Drops both update times; what they held is gone.

ALTER TABLE scfd.post_sources DROP COLUMN IF EXISTS updated_at;
ALTER TABLE scfd.post_publishers DROP COLUMN IF EXISTS updated_at;
