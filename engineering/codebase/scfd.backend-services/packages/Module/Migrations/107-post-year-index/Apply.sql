-- @no-transaction
-- 107-post-year-index: the year a post without an occurrence counts in, its posted year or else its first-seen year.
-- The key repeats PostgresSubjectReadRepository.OwnYear word for word: the planner takes the index for that expression only.
-- It holds every post: a partial index over the surviving ones would offer every other statement a scan of all of them.
-- Rebuild on retry because an interrupted concurrent build can leave an invalid index.
DROP INDEX CONCURRENTLY IF EXISTS scfd.ix_posts_year;
CREATE INDEX CONCURRENTLY ix_posts_year ON scfd.posts ((
    COALESCE(CASE WHEN base->'postedAt'->>'value' ~ '^[0-9]{4}' THEN CAST(left(base->'postedAt'->>'value',4) AS integer) END,
        CAST(extract(year FROM first_seen_at AT TIME ZONE 'UTC') AS integer))));
