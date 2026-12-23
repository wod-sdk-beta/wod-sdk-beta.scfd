-- Older code reads the same rows without the first two indexes, and the third goes back to the key 042 gave it.
DROP INDEX IF EXISTS scfd.ix_posts_last_updated;
DROP INDEX IF EXISTS scfd.ix_work_item_host_lane;
DROP INDEX IF EXISTS scfd.ix_subject_relations_offer;
CREATE INDEX IF NOT EXISTS ix_subject_relations_offer
    ON scfd.subject_relations ((offer->>'sourceId'), (offer->>'externalKey')) WHERE offer IS NOT NULL;
