-- 053-source-string-bounds rollback: the columns are text again.
ALTER TABLE scfd.post_sources
    ALTER COLUMN handle TYPE text,
    ALTER COLUMN display_name TYPE text,
    ALTER COLUMN catalog_key TYPE text;

ALTER TABLE scfd.post_publishers
    ALTER COLUMN name TYPE text,
    ALTER COLUMN description TYPE text;
