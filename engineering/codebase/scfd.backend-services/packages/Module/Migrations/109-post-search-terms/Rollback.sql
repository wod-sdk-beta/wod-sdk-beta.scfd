-- The words stand in scfd.posts; older code reads them through the index of 025.
CREATE INDEX IF NOT EXISTS ix_posts_search_terms ON scfd.posts USING gin (scfd.search_terms(base))
    WHERE status = 'live' AND merged_into IS NULL AND purged_at IS NULL;
-- lint-allow: expand-only removes the triggers, the functions and the table Apply added; the posts keep their words
DROP TRIGGER IF EXISTS trg_posts_write_search_terms ON scfd.posts;
DROP TRIGGER IF EXISTS trg_posts_move_search_terms ON scfd.posts;
DROP FUNCTION IF EXISTS scfd.write_post_search_terms();
DROP FUNCTION IF EXISTS scfd.stated_listing(text, jsonb);
DROP TABLE IF EXISTS scfd.post_search_terms;
