-- Adds the column back as it was, empty: nothing wrote it.

ALTER TABLE scfd.link_readings ADD COLUMN IF NOT EXISTS ai jsonb NULL;
