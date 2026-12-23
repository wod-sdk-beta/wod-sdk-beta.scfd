-- Older code orders a section's discoveries by the source's first sighting and keeps 008's index.
DROP INDEX IF EXISTS scfd.ix_discovery_scopes_first_seen;
ALTER TABLE scfd.discovery_scopes DROP COLUMN IF EXISTS first_seen_at;
CREATE INDEX IF NOT EXISTS ix_discovery_scopes_recent
    ON scfd.discovery_scopes (pipeline_id, last_seen_at DESC, discovery_id);
