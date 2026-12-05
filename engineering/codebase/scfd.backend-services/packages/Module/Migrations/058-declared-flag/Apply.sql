-- lint-allow: expand-only a cut-over with no external users: the release that runs it states is_declared on every insert
-- lint-allow: constraint-not-valid both tables are small, and the checks read each publisher once
-- 058-declared-flag: a publisher and a post source say whether they were declared. Every row that stands was; a writer
-- states the value, so there is no default. A publisher's name and description hold more than spaces, and the varchar
-- bounds are their only length rules. A blank description becomes none.

ALTER TABLE scfd.post_publishers ADD COLUMN IF NOT EXISTS is_declared boolean NOT NULL DEFAULT true;
ALTER TABLE scfd.post_publishers ALTER COLUMN is_declared DROP DEFAULT;
ALTER TABLE scfd.post_sources ADD COLUMN IF NOT EXISTS is_declared boolean NOT NULL DEFAULT true;
ALTER TABLE scfd.post_sources ALTER COLUMN is_declared DROP DEFAULT;

UPDATE scfd.post_publishers SET description = NULL, updated_at = now() WHERE btrim(description) = '';

ALTER TABLE scfd.post_publishers
    DROP CONSTRAINT IF EXISTS ck_post_publishers_name,
    DROP CONSTRAINT IF EXISTS ck_post_publishers_description;
ALTER TABLE scfd.post_publishers
    ADD CONSTRAINT ck_post_publishers_name CHECK (btrim(name) <> ''),
    ADD CONSTRAINT ck_post_publishers_description CHECK (description IS NULL OR btrim(description) <> '');
