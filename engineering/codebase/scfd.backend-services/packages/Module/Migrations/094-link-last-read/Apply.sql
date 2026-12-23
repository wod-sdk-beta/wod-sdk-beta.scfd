-- 094-link-last-read: when the newest saved text of a link was read, whether it had changed or not.
-- A stored link starts at its newest changed capture; its next read moves the time on.
ALTER TABLE scfd.link_schedule ADD COLUMN IF NOT EXISTS last_read_at timestamptz NULL;

UPDATE scfd.link_schedule schedule
SET last_read_at = link.latest_captured_at
FROM scfd.post_links link
WHERE link.id = schedule.link_id AND schedule.last_read_at IS NULL AND link.latest_captured_at IS NOT NULL;
