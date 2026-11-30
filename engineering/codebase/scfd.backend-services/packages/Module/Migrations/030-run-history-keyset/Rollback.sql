CREATE INDEX IF NOT EXISTS ix_harvest_runs_pipeline ON harvest_runs (pipeline_id, queued_at DESC);

DROP INDEX IF EXISTS ix_harvest_runs_pipeline_keyset;
