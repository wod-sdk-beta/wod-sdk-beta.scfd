-- lint-allow: index-concurrently content_source_categories is new and no writer fills it yet, so the unique constraint builds in no noticeable time
-- 087-content-source-category-member-identity: the external member identifies a category row within its source; the route
-- is the row's current address and may move while the member stays
-- (docs: engineering/development/source-categories.md § The category entity).
--
--   - the pair (content_source_key, external_key) becomes unique, so a member has one row per source
--   - the pair (content_source_key, route) stays unique: two members of one source never share an address
--
-- Adding the constraint stops with a unique violation when two rows of one source hold one member; remove the extra row
-- and apply again. A rerun finds the constraint there and changes nothing.

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint
        WHERE conrelid = 'scfd.content_source_categories'::regclass AND conname = 'ux_content_source_categories_source_external'
    ) THEN
        ALTER TABLE scfd.content_source_categories
            ADD CONSTRAINT ux_content_source_categories_source_external UNIQUE (content_source_key, external_key);
    END IF;
END
$$;
