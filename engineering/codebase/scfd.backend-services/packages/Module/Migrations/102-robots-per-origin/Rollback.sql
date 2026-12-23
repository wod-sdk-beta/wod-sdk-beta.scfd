-- Older code keeps a host's one robots answer; it starts empty and reads the file again.
ALTER TABLE scfd.host_state
    DROP COLUMN IF EXISTS robots,
    ADD COLUMN IF NOT EXISTS robots_origin text NULL,
    ADD COLUMN IF NOT EXISTS robots_status smallint NULL,
    ADD COLUMN IF NOT EXISTS robots_body text NULL,
    ADD COLUMN IF NOT EXISTS robots_cached_at timestamptz NULL;
