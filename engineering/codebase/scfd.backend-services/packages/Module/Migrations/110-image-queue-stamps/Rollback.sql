-- Older code reads every link each time. The indexes go with their columns.
DROP TRIGGER IF EXISTS trg_posts_stamp_images_added ON scfd.posts;
DROP TRIGGER IF EXISTS trg_posts_stamp_images_changed ON scfd.posts;
DROP TRIGGER IF EXISTS trg_post_links_stamp_images_added ON scfd.post_links;
DROP TRIGGER IF EXISTS trg_post_links_stamp_images_changed ON scfd.post_links;
DROP FUNCTION IF EXISTS scfd.stamp_images_tx();
ALTER TABLE scfd.posts DROP COLUMN IF EXISTS images_tx;
ALTER TABLE scfd.post_links DROP COLUMN IF EXISTS images_tx;
