-- 112-category-declaration: what a source's category rows say about the declaration that fills them.
--   - category_set_key names the enum a row's member belongs to; the next sync fills it for stored rows.
--   - route may be null: a member its declaration gives no route keeps its row without one.
ALTER TABLE scfd.content_source_categories
    ADD COLUMN IF NOT EXISTS category_set_key text,
    ALTER COLUMN route DROP NOT NULL;
