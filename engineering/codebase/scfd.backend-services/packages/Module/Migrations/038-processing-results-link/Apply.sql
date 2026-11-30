-- @no-transaction
-- A post's processing passes reach their results through the post's links (result.link_id), and only the primary key
-- (capture_id, processor) indexed the table, so every read scanned all results. Built concurrently: captures and
-- processing runs keep writing results meanwhile.
CREATE INDEX CONCURRENTLY IF NOT EXISTS ix_processing_results_link ON scfd.processing_results (link_id);
