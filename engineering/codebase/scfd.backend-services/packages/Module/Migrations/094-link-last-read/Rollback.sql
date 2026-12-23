-- Older code compares a capture with post_links.latest_captured_at, which stands.
ALTER TABLE scfd.link_schedule DROP COLUMN IF EXISTS last_read_at;
