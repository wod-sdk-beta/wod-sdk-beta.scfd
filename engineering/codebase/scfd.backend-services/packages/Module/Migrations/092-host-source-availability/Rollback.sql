-- A host snapshot cannot reconstruct the old flags. Use the original registration default for existing rows.
-- The publisher's constraint keeps the name 091 left it with, from before its column was renamed.
ALTER TABLE scfd.content_publishers ADD COLUMN IF NOT EXISTS is_registered boolean
    CONSTRAINT content_publishers_is_declared_not_null NOT NULL DEFAULT true;
ALTER TABLE scfd.content_publishers ALTER COLUMN is_registered DROP DEFAULT;
ALTER TABLE scfd.content_sources ADD COLUMN IF NOT EXISTS is_registered boolean
    CONSTRAINT content_sources_is_registered_not_null NOT NULL DEFAULT true;
ALTER TABLE scfd.content_sources ALTER COLUMN is_registered DROP DEFAULT;
