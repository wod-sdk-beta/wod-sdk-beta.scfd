-- 006-pipelines: standing reads of a source and their cadence.
CREATE TABLE IF NOT EXISTS scfd.pipelines (
    id                uuid        NOT NULL,
    content_source_id uuid        NOT NULL,
    scope_key         text        NOT NULL,
    -- The target of the source's plan and the plan as last applied; a pipeline no plan declares holds neither.
    target_key        text        NULL,
    plan              jsonb       NULL,
    name              text        NULL,
    scope             jsonb       NOT NULL DEFAULT '{}',
    limits            jsonb       NOT NULL DEFAULT '{}',
    step_overrides    jsonb       NOT NULL DEFAULT '{}',
    ai_mode_type      text        NOT NULL DEFAULT 'off',
    is_pinned         boolean     NOT NULL DEFAULT false,
    status            text        NOT NULL,
    state_since       timestamptz NOT NULL,
    pause_reason_type text        NULL,
    -- The failed runs that turn the pipeline off, where the count starts, and what the last turn-off recorded.
    auto_off_after    integer     NULL,
    failures_since    timestamptz NULL,
    auto_off_at       timestamptz NULL,
    auto_off_failures integer     NULL,
    auto_off_reason   text        NULL,
    auto_off_run_id   uuid        NULL,
    created_at        timestamptz NOT NULL,
    created_by        text        NULL,

    CONSTRAINT pk_pipelines PRIMARY KEY (id),
    CONSTRAINT ux_pipelines_identity UNIQUE (content_source_id, scope_key),
    CONSTRAINT fk_pipelines_content_source FOREIGN KEY (content_source_id) REFERENCES scfd.content_sources (id),
    CONSTRAINT ck_pipelines_target CHECK (
        (target_key IS NULL) = (plan IS NULL)
        AND (target_key IS NULL OR target_key ~ '^[a-z0-9]+(_[a-z0-9]+)*$' AND char_length(target_key) <= 64)),
    CONSTRAINT ck_pipelines_ai CHECK (ai_mode_type IN ('off', 'gaps', 'full')),
    CONSTRAINT ck_pipelines_status CHECK (status IN ('proposed', 'active', 'paused', 'archived')),
    CONSTRAINT ck_pipelines_pause CHECK (
        (status = 'paused') = (pause_reason_type IS NOT NULL)
        AND (pause_reason_type IS NULL OR pause_reason_type IN ('operator', 'budget_hard', 'idle'))),
    CONSTRAINT ck_pipelines_auto_off_after CHECK (auto_off_after BETWEEN 0 AND 1000)
);

CREATE UNIQUE INDEX IF NOT EXISTS ux_pipelines_content_source_target ON scfd.pipelines (content_source_id, target_key)
    WHERE target_key IS NOT NULL;

-- One row per pipeline and kind of run. next_due_at is stored, so downtime joins missed ticks instead of losing them.
CREATE TABLE IF NOT EXISTS scfd.schedules (
    id             uuid        NOT NULL,
    pipeline_id    uuid        NOT NULL,
    type           text        NOT NULL,
    mode_type      text        NOT NULL,
    every_interval interval    NULL,
    max_interval   interval    NULL,
    cron           text        NULL,
    time_zone      text        NOT NULL DEFAULT 'Asia/Tashkent',
    window_start   time        NULL,
    window_end     time        NULL,
    stage_options  jsonb       NULL,
    is_enabled     boolean     NOT NULL DEFAULT true,
    -- When an operator turned the schedule off; empty for one that is on, never ran or went off by itself.
    turned_off_at  timestamptz NULL,
    next_due_at    timestamptz NULL,
    last_queued_at timestamptz NULL,
    created_at     timestamptz NOT NULL,

    CONSTRAINT pk_schedules PRIMARY KEY (id),
    CONSTRAINT ux_schedules_type UNIQUE (pipeline_id, type),
    CONSTRAINT fk_schedules_pipeline FOREIGN KEY (pipeline_id) REFERENCES scfd.pipelines (id) ON DELETE CASCADE,
    CONSTRAINT ck_schedules_type CHECK (type IN (
        'capture', 'post_preview_capture', 'refresh', 'check', 'metrics', 'post_follow_up_capture', 'post_content_processing')),
    CONSTRAINT ck_schedules_mode CHECK (
        mode_type = 'manual'
        OR mode_type = 'interval' AND every_interval IS NOT NULL
        OR mode_type = 'cron' AND cron IS NOT NULL
        OR mode_type = 'adaptive' AND every_interval IS NOT NULL AND max_interval IS NOT NULL AND max_interval >= every_interval),
    CONSTRAINT ck_schedules_window CHECK ((window_start IS NULL) = (window_end IS NULL))
);

CREATE INDEX IF NOT EXISTS ix_schedules_due ON scfd.schedules (next_due_at) WHERE is_enabled;
