-- @no-transaction
-- 101-ai-queue-reads: what the AI queue reads. A revision holds the hash of its title and text, the one an answer is stored
-- under, and of its prices, so a text or a price that comes back counts with the answers it already cost.
ALTER TABLE scfd.post_revisions ADD COLUMN IF NOT EXISTS content_hash bytea NULL;
ALTER TABLE scfd.post_revisions ADD COLUMN IF NOT EXISTS prices_hash bytea NULL;

-- A stored post holds its current text and prices only: they are known back to the revision that brought each.
UPDATE scfd.post_revisions revision
SET content_hash = CASE WHEN revision.revision >= post.text_since THEN post.content_hash END,
    prices_hash = CASE WHEN revision.revision >= post.prices_since THEN post.prices_hash END
FROM (SELECT p.id,
          sha256(convert_to(COALESCE(p.base->>'title', '') || chr(31) || COALESCE(p.base->>'text', ''), 'UTF8')) AS content_hash,
          sha256(convert_to(COALESCE(NULLIF(p.base->'prices', 'null'::jsonb)::text, ''), 'UTF8')) AS prices_hash,
          (SELECT COALESCE(max(r.revision), 0) FROM scfd.post_revisions r
           WHERE r.post_id = p.id AND r.updated_fields && ARRAY['title', 'text']) AS text_since,
          (SELECT COALESCE(max(r.revision), 0) FROM scfd.post_revisions r
           WHERE r.post_id = p.id AND 'prices' = ANY(r.updated_fields)) AS prices_since
      FROM scfd.posts p) post
WHERE revision.post_id = post.id AND revision.content_hash IS NULL AND revision.revision >= post.text_since;

-- A backfill queues many rows at one instant, so the claim's order needs the post beside the time.
DROP INDEX CONCURRENTLY IF EXISTS scfd.ix_post_work_due;
CREATE INDEX CONCURRENTLY IF NOT EXISTS ix_post_work_due ON scfd.post_work (kind, not_before, post_id);
