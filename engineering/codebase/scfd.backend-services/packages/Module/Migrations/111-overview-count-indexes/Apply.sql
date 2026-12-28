-- @contract since=v0.4.32
-- @no-transaction
-- 111-overview-count-indexes: the source overview counts every source's posts from these two in their order, so it sorts
-- nothing and opens no table row (docs: packages/Module/Sources/sources.md).
-- Rebuild on retry because an interrupted concurrent build can leave an invalid index.
DROP INDEX CONCURRENTLY IF EXISTS scfd.ix_post_links_post_content_source;
CREATE INDEX CONCURRENTLY ix_post_links_post_content_source ON scfd.post_links (post_id, content_source_id);
-- The index above starts with its only column, so it serves the reads of older code too.
DROP INDEX CONCURRENTLY IF EXISTS scfd.ix_post_links_post;
DROP INDEX CONCURRENTLY IF EXISTS scfd.ix_post_link_pipelines_first;
CREATE INDEX CONCURRENTLY ix_post_link_pipelines_first ON scfd.post_link_pipelines (link_id, first_seen_at, pipeline_id);
