-- lint-allow: index-concurrently Postgres cannot build an index concurrently on the partitioned scfd.captures; capture writes wait while it reads the table once
-- 064-capture-scrub-index: a scrub batch reads only the captures that still hold a body.
-- A capture of a policy that keeps no body expires as it is written and is never marked scrubbed, so under
-- ix_captures_expiry every batch read all of them again before it reached a body to clear.
CREATE INDEX IF NOT EXISTS ix_captures_body_expiry ON scfd.captures (expires_at)
    WHERE scrubbed_at IS NULL AND body_inline IS NOT NULL;
