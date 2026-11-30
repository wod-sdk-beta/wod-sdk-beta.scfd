DROP INDEX IF EXISTS ix_harvest_search_snapshots_reuse;

ALTER TABLE harvest_search_snapshots
    DROP COLUMN IF EXISTS reusable_until,
    DROP COLUMN IF EXISTS request_hash;
