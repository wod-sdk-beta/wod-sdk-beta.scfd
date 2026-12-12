-- Notify-only: every write of a run row sends its ids and status on the channel scfd_run_changed once its transaction
-- commits. It changes no data; the module's run change feed listens on the channel.
CREATE OR REPLACE FUNCTION scfd.notify_run_changed()
RETURNS trigger
LANGUAGE plpgsql
AS $$
BEGIN
    PERFORM pg_notify('scfd_run_changed', json_build_object(
        'runId', NEW.id,
        'pipelineId', NEW.pipeline_id,
        'postSourceId', (SELECT post_source_id FROM scfd.pipelines WHERE id = NEW.pipeline_id),
        'status', NEW.status)::text);
    RETURN NULL;
END
$$;

CREATE OR REPLACE TRIGGER trg_runs_notify_changed
AFTER INSERT OR UPDATE ON scfd.runs
FOR EACH ROW EXECUTE FUNCTION scfd.notify_run_changed();
