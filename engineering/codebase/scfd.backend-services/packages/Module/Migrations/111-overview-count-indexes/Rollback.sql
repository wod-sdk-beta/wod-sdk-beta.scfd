CREATE INDEX IF NOT EXISTS ix_post_links_post ON scfd.post_links (post_id);
DROP INDEX IF EXISTS scfd.ix_post_links_post_content_source;
DROP INDEX IF EXISTS scfd.ix_post_link_pipelines_first;
