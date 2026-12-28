-- Older code reads a route on every row, so a row without one gets a path no source lists.
UPDATE scfd.content_source_categories SET route = '/unrouted/' || external_key || '/' WHERE route IS NULL;

ALTER TABLE scfd.content_source_categories
    ALTER COLUMN route SET NOT NULL,
    DROP COLUMN IF EXISTS category_set_key;
