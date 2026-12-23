-- 094-link-last-read: when the newest saved text of a link was read, whether it had changed or not.
-- A stored link has no value until its next read; until then its newest changed capture, post_links.latest_captured_at,
-- is its newest read. No row is written, so the lock the new column takes on link_schedule lasts for this statement only.
ALTER TABLE scfd.link_schedule ADD COLUMN IF NOT EXISTS last_read_at timestamptz NULL;
