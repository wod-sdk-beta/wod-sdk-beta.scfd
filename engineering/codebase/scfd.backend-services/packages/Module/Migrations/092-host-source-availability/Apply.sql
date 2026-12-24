-- @contract since=v0.4.32
-- Package availability belongs to the current host. Keep every publisher, source and relationship.
ALTER TABLE scfd.content_sources DROP COLUMN IF EXISTS is_registered;
ALTER TABLE scfd.content_publishers DROP COLUMN IF EXISTS is_registered;
