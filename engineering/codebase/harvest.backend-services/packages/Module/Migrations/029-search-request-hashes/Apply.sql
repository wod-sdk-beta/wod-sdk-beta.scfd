-- @no-transaction
ALTER TABLE harvest_search_snapshots
    ADD COLUMN IF NOT EXISTS request_hash bytea NULL,
    ADD COLUMN IF NOT EXISTS reusable_until timestamptz NULL;

-- Rebuild on retry because an interrupted concurrent build can leave an invalid index.
DROP INDEX CONCURRENTLY IF EXISTS ix_harvest_search_snapshots_reuse;
CREATE INDEX CONCURRENTLY ix_harvest_search_snapshots_reuse
    ON harvest_search_snapshots (request_hash, reusable_until DESC, id DESC)
    WHERE request_hash IS NOT NULL;
