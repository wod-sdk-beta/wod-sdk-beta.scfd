-- @no-transaction
-- A source's summary reads its pipelines' runs by when they finished: the 53-week activity grid and the runs needing
-- attention over the last 7 days. The included kind, status and reason answer both from the index.
-- Rebuild on retry because an interrupted concurrent build can leave an invalid index.
DROP INDEX CONCURRENTLY IF EXISTS ix_harvest_runs_pipeline_finished;
CREATE INDEX CONCURRENTLY ix_harvest_runs_pipeline_finished
    ON harvest_runs (pipeline_id, finished_at) INCLUDE (kind, status, completion_reason)
    WHERE finished_at IS NOT NULL;
