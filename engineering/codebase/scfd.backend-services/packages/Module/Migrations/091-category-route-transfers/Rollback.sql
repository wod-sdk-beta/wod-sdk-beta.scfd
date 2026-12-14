-- 091-category-route-transfers rollback restores immediate route uniqueness without changing any rows.

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint
        WHERE conrelid = 'scfd.content_source_categories'::regclass
          AND conname = 'ux_content_source_categories_source_route'
          AND NOT condeferrable
    ) THEN
        ALTER TABLE scfd.content_source_categories
            DROP CONSTRAINT IF EXISTS ux_content_source_categories_source_route,
            ADD CONSTRAINT ux_content_source_categories_source_route UNIQUE (content_source_key, route);
    END IF;
END
$$;
