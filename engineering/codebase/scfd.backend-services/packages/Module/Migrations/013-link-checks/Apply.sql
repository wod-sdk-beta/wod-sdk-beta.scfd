-- 013-link-checks: when a link is looked at again, what each look found, and every change of its state.

-- Every poll and check rewrites this row, so the wide post_links row stays still. Room in its pages keeps the rewrites
-- in place, and an early vacuum clears what they leave.
CREATE TABLE IF NOT EXISTS scfd.link_schedule (
    link_id             uuid        NOT NULL,
    is_due              boolean     NOT NULL DEFAULT true,
    next_check_at       timestamptz NULL,
    last_checked_at     timestamptz NULL,
    last_outcome        text        NULL,
    check_count         integer     NOT NULL DEFAULT 0,
    fail_count          integer     NOT NULL DEFAULT 0,
    consecutive_missing integer     NOT NULL DEFAULT 0,
    last_seen_at        timestamptz NULL,
    -- When the newest saved text was read, whether it had changed or not.
    last_read_at        timestamptz NULL,

    CONSTRAINT pk_link_schedule PRIMARY KEY (link_id),
    CONSTRAINT fk_link_schedule_link FOREIGN KEY (link_id) REFERENCES scfd.post_links (id) ON DELETE CASCADE
) WITH (fillfactor = 70, autovacuum_vacuum_scale_factor = 0.02, autovacuum_analyze_scale_factor = 0.02);

CREATE INDEX IF NOT EXISTS ix_link_schedule_is_due ON scfd.link_schedule (next_check_at) WHERE is_due;

-- Every routine check with its evidence.
CREATE TABLE IF NOT EXISTS scfd.link_check_log (
    id           uuid        NOT NULL,
    link_id      uuid        NOT NULL,
    run_id       uuid        NULL,
    work_item_id uuid        NULL,
    method       text        NOT NULL,
    outcome      text        NOT NULL,
    http_status  smallint    NULL,
    evidence     jsonb       NOT NULL DEFAULT '{}',
    checked_at   timestamptz NOT NULL,

    CONSTRAINT pk_link_check_log PRIMARY KEY (id),
    CONSTRAINT fk_link_check_log_link FOREIGN KEY (link_id) REFERENCES scfd.post_links (id) ON DELETE CASCADE
);

-- A claimed check replayed after its worker died must not count as fresh evidence of a disappearance.
CREATE UNIQUE INDEX IF NOT EXISTS ux_link_check_log_run ON scfd.link_check_log (link_id, run_id) WHERE run_id IS NOT NULL;
CREATE INDEX IF NOT EXISTS ix_link_check_log_link ON scfd.link_check_log (link_id, checked_at DESC);
CREATE INDEX IF NOT EXISTS ix_link_check_log_age ON scfd.link_check_log (checked_at);

-- A link's state history with the evidence of each change; rows are only added.
CREATE TABLE IF NOT EXISTS scfd.link_events (
    id         uuid        NOT NULL,
    link_id    uuid        NOT NULL,
    run_id     uuid        NULL,
    from_state text        NULL,
    to_state   text        NOT NULL,
    reason     text        NOT NULL,
    actor      text        NULL,
    evidence   jsonb       NOT NULL DEFAULT '{}',
    at         timestamptz NOT NULL,

    CONSTRAINT pk_link_events PRIMARY KEY (id),
    CONSTRAINT fk_link_events_link FOREIGN KEY (link_id) REFERENCES scfd.post_links (id) ON DELETE CASCADE,
    CONSTRAINT ck_link_events_to CHECK (to_state IN ('live', 'suspect', 'gone', 'relisted')),
    CONSTRAINT ck_link_events_reason CHECK (reason IN (
        'direct_410', 'direct_404', 'named_redirect', 'soft_404', 'node_vanished', 'absent_from_enumeration', 'embed_not_found',
        'mtproto_empty', 'delete_update', 'provider_error_item', 'compliance_delete', 'api_missing', 'seen_again', 'manual'))
);

CREATE INDEX IF NOT EXISTS ix_link_events_link ON scfd.link_events (link_id, at);
CREATE INDEX IF NOT EXISTS ix_link_events_at ON scfd.link_events (at);
