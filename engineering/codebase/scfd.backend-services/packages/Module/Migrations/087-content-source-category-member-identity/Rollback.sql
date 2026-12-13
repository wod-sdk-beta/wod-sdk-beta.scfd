-- 087-content-source-category-member-identity rollback: drops the unique constraint on (content_source_key, external_key).
-- The rows stay; the route constraint from 086 still holds.

ALTER TABLE scfd.content_source_categories DROP CONSTRAINT IF EXISTS ux_content_source_categories_source_external;
