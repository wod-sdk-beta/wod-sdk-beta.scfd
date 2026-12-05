-- 055-post-source-publisher-required rollback: a source may be without a publisher again. The publishers the apply declared
-- and the sources filed under them stay, since nothing tells them from ones declared by hand.
ALTER TABLE scfd.post_sources ALTER COLUMN post_publisher_id DROP NOT NULL;
