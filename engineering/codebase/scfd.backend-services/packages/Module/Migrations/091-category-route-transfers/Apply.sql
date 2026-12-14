-- lint-allow: expand-only the same pair stays unique under the same constraint name in one transaction
-- lint-allow: index-concurrently the small source catalog already has unique routes and the constraint is replaced atomically
-- 091-category-route-transfers: co-ordinated moves can temporarily share routes inside a sync.
-- The final routes must remain unique per source at commit. Member identity stays immediately unique.

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint
        WHERE conrelid = 'scfd.content_source_categories'::regclass
          AND conname = 'ux_content_source_categories_source_route'
          AND condeferrable AND condeferred
    ) THEN
        ALTER TABLE scfd.content_source_categories
            DROP CONSTRAINT IF EXISTS ux_content_source_categories_source_route,
            ADD CONSTRAINT ux_content_source_categories_source_route UNIQUE (content_source_key, route) DEFERRABLE INITIALLY DEFERRED;
    END IF;
END
$$;
