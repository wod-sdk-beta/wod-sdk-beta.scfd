-- Older code reads runs by pipeline and queue time only; the runs stay, only the index goes.
DROP INDEX IF EXISTS ix_harvest_runs_pipeline_finished;
