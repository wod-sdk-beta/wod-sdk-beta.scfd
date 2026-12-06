-- A publisher may be without a description again: the check is the one 058 made ("description IS NULL OR btrim(description)
-- <> ''"), the column drops NOT NULL, and each publisher scfd.publisher_description_fills recorded has no description
-- again. A publisher written since 076 keeps its description, and a recorded one is skipped when it is gone. The table is
-- dropped; a rerun finds no table and changes only the constraint, which it restores the same way.

ALTER TABLE scfd.post_publishers
    DROP CONSTRAINT IF EXISTS ck_post_publishers_description,
    ALTER COLUMN description DROP NOT NULL;
ALTER TABLE scfd.post_publishers
    ADD CONSTRAINT ck_post_publishers_description CHECK (description IS NULL OR btrim(description) <> '');

DO $$
BEGIN
    IF to_regclass('scfd.publisher_description_fills') IS NOT NULL THEN
        UPDATE scfd.post_publishers publisher
        SET description = fill.old_value, updated_at = now()
        FROM scfd.publisher_description_fills fill
        WHERE fill.id = publisher.id;
    END IF;
END
$$;

DROP TABLE IF EXISTS scfd.publisher_description_fills;
