-- lint-allow: expand-only a cut-over with no external users: the release that runs it neither reads nor writes the column
-- 048-drop-source-pool-shareable: drops scfd.sources.pool_shareable. Nothing has read it since 042 left one shared pool
-- that every tenant reads.

ALTER TABLE scfd.sources DROP COLUMN IF EXISTS pool_shareable;
