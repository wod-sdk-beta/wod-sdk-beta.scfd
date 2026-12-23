-- @contract since=v0.4.30
-- 102-robots-per-origin: a host keeps what the robots.txt of each of its origins (scheme, host, port) answered.
-- The one answer a host held is not copied: each origin's file is read again before its next page.
ALTER TABLE scfd.host_state
    ADD COLUMN IF NOT EXISTS robots jsonb NOT NULL DEFAULT '{}'::jsonb,
    DROP COLUMN IF EXISTS robots_origin,
    DROP COLUMN IF EXISTS robots_status,
    DROP COLUMN IF EXISTS robots_body,
    DROP COLUMN IF EXISTS robots_cached_at;
