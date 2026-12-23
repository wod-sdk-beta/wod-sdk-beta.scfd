-- @no-transaction
-- 095-read-path-indexes: reads that scanned a whole table take their rows from an index.
-- The newest posts and the selector preview read unmerged posts by their last update.
CREATE INDEX CONCURRENTLY IF NOT EXISTS ix_posts_last_updated ON scfd.posts (last_updated_at DESC, id DESC)
    WHERE merged_into IS NULL;
-- The hosts health asks per host lane whether it ever had work, and counts the open work through 001's two indexes.
CREATE INDEX CONCURRENTLY IF NOT EXISTS ix_work_item_host_lane ON scfd.work_item (host_key, lane);
-- A listing's offer names its source contentSourceId since 090; 042 built this index on the key before that.
DROP INDEX CONCURRENTLY IF EXISTS scfd.ix_subject_relations_offer;
CREATE INDEX CONCURRENTLY IF NOT EXISTS ix_subject_relations_offer
    ON scfd.subject_relations ((offer->>'contentSourceId'), (offer->>'externalKey')) WHERE offer IS NOT NULL;
