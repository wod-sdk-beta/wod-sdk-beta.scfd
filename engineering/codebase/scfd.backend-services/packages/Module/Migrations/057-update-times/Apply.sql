-- 057-update-times: a publisher and a post source keep when they were last saved. The module's save interceptor stamps
-- it, and every SQL UPDATE of the two tables sets it. A row stored before has none.

ALTER TABLE scfd.post_publishers ADD COLUMN IF NOT EXISTS updated_at timestamptz NULL;
ALTER TABLE scfd.post_sources ADD COLUMN IF NOT EXISTS updated_at timestamptz NULL;
