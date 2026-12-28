-- @no-transaction
-- 110-image-queue-stamps: the transaction that last changed what the image queue reads of a post or a link, so that a pass
-- reads what changed since the one before (docs: engineering/deployment/deployment.md § Private source media).
-- A transaction id and no time: one that commits late still has an id no pass has gone past. A row that stood before
-- has none, and a host's first pass reads every row.
ALTER TABLE scfd.posts ADD COLUMN IF NOT EXISTS images_tx xid8 NULL;
ALTER TABLE scfd.post_links ADD COLUMN IF NOT EXISTS images_tx xid8 NULL;

CREATE OR REPLACE FUNCTION scfd.stamp_images_tx()
RETURNS trigger
LANGUAGE plpgsql
AS $$
BEGIN
    NEW.images_tx := pg_current_xact_id();
    RETURN NEW;
END
$$;

CREATE OR REPLACE TRIGGER trg_posts_stamp_images_added
BEFORE INSERT ON scfd.posts
FOR EACH ROW EXECUTE FUNCTION scfd.stamp_images_tx();

CREATE OR REPLACE TRIGGER trg_posts_stamp_images_changed
BEFORE UPDATE OF base, status, merged_into ON scfd.posts
FOR EACH ROW
WHEN ((OLD.status, OLD.merged_into) IS DISTINCT FROM (NEW.status, NEW.merged_into)
    OR OLD.base->'media' IS DISTINCT FROM NEW.base->'media')
EXECUTE FUNCTION scfd.stamp_images_tx();

CREATE OR REPLACE TRIGGER trg_post_links_stamp_images_added
BEFORE INSERT ON scfd.post_links
FOR EACH ROW EXECUTE FUNCTION scfd.stamp_images_tx();

CREATE OR REPLACE TRIGGER trg_post_links_stamp_images_changed
BEFORE UPDATE OF post_id, content_source_id, retired_at, first_seen_at ON scfd.post_links
FOR EACH ROW
WHEN ((OLD.post_id, OLD.content_source_id, OLD.retired_at, OLD.first_seen_at)
    IS DISTINCT FROM (NEW.post_id, NEW.content_source_id, NEW.retired_at, NEW.first_seen_at))
EXECUTE FUNCTION scfd.stamp_images_tx();

-- Rebuild on retry because an interrupted concurrent build can leave an invalid index.
DROP INDEX CONCURRENTLY IF EXISTS scfd.ix_posts_images_tx;
CREATE INDEX CONCURRENTLY ix_posts_images_tx ON scfd.posts (images_tx) WHERE images_tx IS NOT NULL;
DROP INDEX CONCURRENTLY IF EXISTS scfd.ix_post_links_images_tx;
CREATE INDEX CONCURRENTLY ix_post_links_images_tx ON scfd.post_links (images_tx) WHERE images_tx IS NOT NULL;
