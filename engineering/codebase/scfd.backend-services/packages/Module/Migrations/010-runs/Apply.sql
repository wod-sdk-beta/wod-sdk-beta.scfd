-- 010-runs: one execution of a pipeline, its queued work, every attempt at it, and the catalog pages still to read.

-- What a run may do is frozen when it is queued. A lease, not the host's start, says whether its worker is alive.
CREATE TABLE IF NOT EXISTS scfd.runs (
    id                        uuid          NOT NULL,
    pipeline_id               uuid          NOT NULL,
    schedule_id               uuid          NULL,
    type                      text          NOT NULL,
    trigger_type              text          NOT NULL,
    scheduled_for             timestamptz   NOT NULL,
    frozen                    jsonb         NOT NULL DEFAULT '{}',
    revision                  integer       NOT NULL DEFAULT 1,
    status                    text          NOT NULL DEFAULT 'queued',
    stage                     text          NULL,
    steps                     jsonb         NOT NULL DEFAULT '[]',
    message                   text          NULL,
    -- The key and the arguments of the message's declared text, to say it in another language; null for a text from outside.
    message_key               text          NULL,
    message_args              jsonb         NULL,
    errors                    jsonb         NOT NULL DEFAULT '[]',
    completion_reason_type    text          NULL,
    fetch_outcome_type        text          NULL,
    is_cancellation_requested boolean       NOT NULL DEFAULT false,
    lease_owner               text          NULL,
    lease_until               timestamptz   NULL,
    discovered                integer       NOT NULL DEFAULT 0,
    captured                  integer       NOT NULL DEFAULT 0,
    unchanged                 integer       NOT NULL DEFAULT 0,
    skipped                   integer       NOT NULL DEFAULT 0,
    failed                    integer       NOT NULL DEFAULT 0,
    gone                      integer       NOT NULL DEFAULT 0,
    new_posts                 integer       NULL,
    pages                     integer       NOT NULL DEFAULT 0,
    requests                  integer       NOT NULL DEFAULT 0,
    bytes                     bigint        NOT NULL DEFAULT 0,
    cost_usd_est              numeric(12,4) NOT NULL DEFAULT 0,
    queued_at                 timestamptz   NOT NULL,
    started_at                timestamptz   NULL,
    finished_at               timestamptz   NULL,

    CONSTRAINT pk_runs PRIMARY KEY (id),
    CONSTRAINT ux_runs_slot UNIQUE (pipeline_id, type, scheduled_for),
    CONSTRAINT fk_runs_pipeline FOREIGN KEY (pipeline_id) REFERENCES scfd.pipelines (id),
    CONSTRAINT fk_runs_schedule FOREIGN KEY (schedule_id) REFERENCES scfd.schedules (id) ON DELETE SET NULL,
    CONSTRAINT ck_runs_type CHECK (type IN (
        'capture', 'post_preview_capture', 'refresh', 'sweep', 'check', 'metrics', 'link', 'intake', 'post_follow_up_capture',
        'post_content_processing')),
    CONSTRAINT ck_runs_trigger CHECK (trigger_type IN ('manual', 'schedule', 'continuation', 'join', 'intake', 'link')),
    CONSTRAINT ck_runs_status CHECK (status IN (
        'queued', 'running', 'completed', 'partial', 'failed', 'cancelled', 'interrupted', 'paused')),
    CONSTRAINT ck_runs_new_posts CHECK (new_posts >= 0)
);

-- A pipeline has one open run of a kind; a second request is refused.
CREATE UNIQUE INDEX IF NOT EXISTS ux_runs_active ON scfd.runs (pipeline_id, type) WHERE status IN ('queued', 'running', 'paused');
CREATE INDEX IF NOT EXISTS ix_runs_lease ON scfd.runs (lease_until) WHERE status = 'running';
-- The run id breaks a tie, so a page of the run history continues without a skip or a repeat.
CREATE INDEX IF NOT EXISTS ix_runs_pipeline_keyset ON scfd.runs (pipeline_id, queued_at DESC, id DESC);
-- Answers a pipeline's newest run of one kind, also when it never had one.
CREATE INDEX IF NOT EXISTS ix_runs_pipeline_type_keyset ON scfd.runs (pipeline_id, type, queued_at DESC, id DESC);
-- Answers a pipeline's newest refusal: only a run that fell short keeps an outcome.
CREATE INDEX IF NOT EXISTS ix_runs_pipeline_outcome_keyset ON scfd.runs (pipeline_id, queued_at DESC, id DESC)
    WHERE fetch_outcome_type IS NOT NULL;
-- Answers a source's activity and its recent failures from the index alone.
CREATE INDEX IF NOT EXISTS ix_runs_pipeline_finished ON scfd.runs (pipeline_id, finished_at)
    INCLUDE (type, status, completion_reason_type) WHERE finished_at IS NOT NULL;

-- Tells the module's run feed about a run once the write commits.
CREATE OR REPLACE FUNCTION scfd.notify_run_changed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    PERFORM pg_notify('scfd_run_changed', json_build_object(
        'runId', NEW.id,
        'pipelineId', NEW.pipeline_id,
        'contentSourceId', (SELECT content_source_id FROM scfd.pipelines WHERE id = NEW.pipeline_id),
        'status', NEW.status)::text);
    RETURN NULL;
END
$$;

CREATE OR REPLACE TRIGGER trg_runs_notify_changed AFTER INSERT OR UPDATE ON scfd.runs
    FOR EACH ROW EXECUTE FUNCTION scfd.notify_run_changed();

-- The unit a worker claims by host and lane, skipping locked rows; a result counts only under the lease it was claimed with.
CREATE TABLE IF NOT EXISTS scfd.work_item (
    id          uuid        NOT NULL,
    run_id      uuid        NOT NULL,
    pipeline_id uuid        NOT NULL,
    step        text        NOT NULL,
    target      text        NOT NULL,
    -- The listing the item was queued for; empty when it was not recorded.
    section_url text        NULL,
    payload     jsonb       NULL,
    plan_ref    jsonb       NOT NULL DEFAULT '{}',
    host_key    text        NOT NULL,
    lane        text        NOT NULL DEFAULT 'default',
    route       text        NULL,
    priority    smallint    NOT NULL DEFAULT 3,
    state       text        NOT NULL DEFAULT 'queued',
    attempts    integer     NOT NULL DEFAULT 0,
    outcome     text        NULL,
    last_error  text        NULL,
    lease_owner text        NULL,
    lease_until timestamptz NULL,
    due_at      timestamptz NOT NULL,
    not_before  timestamptz NOT NULL,
    created_at  timestamptz NOT NULL,
    finished_at timestamptz NULL,

    CONSTRAINT pk_work_item PRIMARY KEY (id),
    CONSTRAINT ux_work_item_target UNIQUE (run_id, step, target),
    CONSTRAINT fk_work_item_run FOREIGN KEY (run_id) REFERENCES scfd.runs (id) ON DELETE CASCADE,
    CONSTRAINT fk_work_item_pipeline FOREIGN KEY (pipeline_id) REFERENCES scfd.pipelines (id),
    CONSTRAINT ck_work_item_route CHECK (route IS NULL OR route IN ('static', 'render', 'api', 'provider')),
    CONSTRAINT ck_work_item_priority CHECK (priority BETWEEN 0 AND 4),
    CONSTRAINT ck_work_item_state CHECK (state IN ('queued', 'running', 'done', 'failed', 'gone', 'blocked'))
);

-- A claim takes the open queue in this order and stops at the first item it can work on.
CREATE INDEX IF NOT EXISTS ix_work_item_open ON scfd.work_item (priority DESC, due_at, id) WHERE state IN ('queued', 'running');
CREATE INDEX IF NOT EXISTS ix_work_item_claim ON scfd.work_item (host_key, lane, priority DESC, due_at) WHERE state = 'queued';
CREATE INDEX IF NOT EXISTS ix_work_item_lease ON scfd.work_item (lease_until) WHERE state = 'running';
CREATE INDEX IF NOT EXISTS ix_work_item_run ON scfd.work_item (run_id, state);
-- The hosts health asks per host lane whether it ever had work.
CREATE INDEX IF NOT EXISTS ix_work_item_host_lane ON scfd.work_item (host_key, lane);

CREATE TABLE IF NOT EXISTS scfd.step_attempts (
    work_item_id           uuid        NOT NULL,
    attempt                integer     NOT NULL,
    run_id                 uuid        NOT NULL,
    operations             jsonb       NOT NULL DEFAULT '[]',
    outcome                text        NULL,
    http_status            smallint    NULL,
    message                text        NULL,
    message_key            text        NULL,
    message_args           jsonb       NULL,
    discovered             integer     NOT NULL DEFAULT 0,
    -- The category the item's own page named; empty when it was not recorded.
    observed_category_path text        NULL,
    started_at             timestamptz NOT NULL,
    finished_at            timestamptz NULL,
    retry_at               timestamptz NULL,

    CONSTRAINT pk_step_attempts PRIMARY KEY (work_item_id, attempt),
    CONSTRAINT fk_step_attempts_work_item FOREIGN KEY (work_item_id) REFERENCES scfd.work_item (id) ON DELETE CASCADE,
    CONSTRAINT fk_step_attempts_run FOREIGN KEY (run_id) REFERENCES scfd.runs (id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS ix_step_attempts_run ON scfd.step_attempts (run_id, started_at, work_item_id, attempt);

-- The pages of a catalog a pipeline has still to read, kept across its runs.
CREATE TABLE IF NOT EXISTS scfd.catalog_pages (
    pipeline_id  uuid        NOT NULL,
    target_key   text        NOT NULL,
    entry_url    text        NOT NULL,
    target       text        NOT NULL,
    payload      jsonb       NULL,
    queued_at    timestamptz NOT NULL,
    completed_at timestamptz NULL,

    CONSTRAINT pk_catalog_pages PRIMARY KEY (pipeline_id, target_key),
    CONSTRAINT fk_catalog_pages_pipeline FOREIGN KEY (pipeline_id) REFERENCES scfd.pipelines (id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS ix_catalog_pages_pending ON scfd.catalog_pages (pipeline_id, queued_at, target_key)
    WHERE completed_at IS NULL;
