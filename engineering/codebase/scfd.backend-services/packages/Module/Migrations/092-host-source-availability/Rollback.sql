-- A host snapshot cannot reconstruct the old flags. Use the original registration default for existing rows.
ALTER TABLE scfd.content_publishers ADD COLUMN IF NOT EXISTS is_registered boolean NOT NULL DEFAULT true;
ALTER TABLE scfd.content_publishers ALTER COLUMN is_registered DROP DEFAULT;
ALTER TABLE scfd.content_sources ADD COLUMN IF NOT EXISTS is_registered boolean NOT NULL DEFAULT true;
ALTER TABLE scfd.content_sources ALTER COLUMN is_registered DROP DEFAULT;
