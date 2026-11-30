-- @no-transaction
-- lint-allow: expand-only the dropped index is a prefix of the keyset index built first, so every read it served keeps an index
-- One keyset index serves a pipeline's run history and a source's run pages: newest queued first, the run id breaking a
-- tie, so a page token of (queued_at, id) continues without a skip or a repeat.
-- Rebuild on retry because an interrupted concurrent build can leave an invalid index.
DROP INDEX CONCURRENTLY IF EXISTS ix_harvest_runs_pipeline_keyset;
CREATE INDEX CONCURRENTLY ix_harvest_runs_pipeline_keyset
    ON harvest_runs (pipeline_id, queued_at DESC, id DESC);

DROP INDEX CONCURRENTLY IF EXISTS ix_harvest_runs_pipeline;
