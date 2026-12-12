-- lint-allow: expand-only removes the run change notification Apply added; it holds no data
DROP TRIGGER IF EXISTS trg_runs_notify_changed ON scfd.runs;
-- lint-allow: expand-only removes the run change notification Apply added; it holds no data
DROP FUNCTION IF EXISTS scfd.notify_run_changed();
