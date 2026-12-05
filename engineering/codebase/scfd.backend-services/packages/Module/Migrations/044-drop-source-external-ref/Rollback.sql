-- Adds the column back empty: the keys it held are not restored.

ALTER TABLE scfd.sources ADD COLUMN IF NOT EXISTS external_ref text NULL;
