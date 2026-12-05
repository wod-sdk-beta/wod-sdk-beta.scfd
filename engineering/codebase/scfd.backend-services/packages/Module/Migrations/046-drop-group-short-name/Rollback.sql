-- Adds the column back empty, with its check: the short names it held are gone, so every group shows its name.

ALTER TABLE scfd.source_groups
    ADD COLUMN IF NOT EXISTS short_name text NULL
        CONSTRAINT ck_source_groups_short_name CHECK (short_name IS NULL OR char_length(short_name) BETWEEN 1 AND 40);
