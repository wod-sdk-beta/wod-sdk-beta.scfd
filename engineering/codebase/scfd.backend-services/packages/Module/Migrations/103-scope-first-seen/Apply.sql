-- @contract since=v0.4.30
-- @no-transaction
-- 103-scope-first-seen: when each section first found a discovery. A listing one section found long ago is new to the
-- section that finds it today. For a stored row only the source's first sighting is known, so it takes that.
ALTER TABLE scfd.discovery_scopes ADD COLUMN IF NOT EXISTS first_seen_at timestamptz NULL;
UPDATE scfd.discovery_scopes scope SET first_seen_at = discovery.first_seen_at
FROM scfd.discoveries discovery
WHERE discovery.id = scope.discovery_id AND scope.first_seen_at IS NULL;
ALTER TABLE scfd.discovery_scopes ALTER COLUMN first_seen_at SET NOT NULL;

-- Rebuild on retry because an interrupted concurrent build can leave an invalid index.
DROP INDEX CONCURRENTLY IF EXISTS scfd.ix_discovery_scopes_first_seen;
CREATE INDEX CONCURRENTLY ix_discovery_scopes_first_seen
    ON scfd.discovery_scopes (pipeline_id, first_seen_at DESC, discovery_id DESC);
-- Nothing reads a section's discoveries by their last sighting; the primary key serves every read by section alone.
DROP INDEX CONCURRENTLY IF EXISTS scfd.ix_discovery_scopes_recent;
