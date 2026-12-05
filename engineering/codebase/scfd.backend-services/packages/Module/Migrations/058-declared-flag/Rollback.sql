-- Drops both flags and restores the publisher's length checks; a cleared blank description stays empty.

ALTER TABLE scfd.post_publishers
    DROP CONSTRAINT IF EXISTS ck_post_publishers_name,
    DROP CONSTRAINT IF EXISTS ck_post_publishers_description;
ALTER TABLE scfd.post_publishers
    ADD CONSTRAINT ck_post_publishers_name CHECK (char_length(name) BETWEEN 1 AND 200),
    ADD CONSTRAINT ck_post_publishers_description CHECK (description IS NULL OR char_length(description) <= 1000);

ALTER TABLE scfd.post_sources DROP COLUMN IF EXISTS is_declared;
ALTER TABLE scfd.post_publishers DROP COLUMN IF EXISTS is_declared;
