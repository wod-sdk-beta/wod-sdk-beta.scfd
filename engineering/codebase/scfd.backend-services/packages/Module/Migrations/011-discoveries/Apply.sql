-- 011-discoveries: what a listing showed before its own page was read, and the pipelines whose listings showed it.
CREATE TABLE IF NOT EXISTS scfd.discoveries (
    id                 uuid        NOT NULL,
    content_source_id  uuid        NOT NULL,
    external_key       text        NOT NULL,
    link_id            uuid        NULL,
    url                text        NOT NULL,
    title              text        NULL,
    native_fields      jsonb       NULL,
    revision           bigint      NOT NULL DEFAULT 1,
    detail_state       text        NOT NULL DEFAULT 'pending',
    detail_attempts    integer     NOT NULL DEFAULT 0,
    next_detail_at     timestamptz NOT NULL,
    reserved_run_id    uuid        NULL,
    refused_at         timestamptz NULL,
    published_at       timestamptz NULL,
    source_modified_at timestamptz NULL,
    first_seen_at      timestamptz NOT NULL,
    last_seen_at       timestamptz NOT NULL,

    CONSTRAINT pk_discoveries PRIMARY KEY (id),
    CONSTRAINT ux_discoveries_identity UNIQUE (content_source_id, external_key),
    CONSTRAINT fk_discoveries_content_source FOREIGN KEY (content_source_id) REFERENCES scfd.content_sources (id),
    CONSTRAINT fk_discoveries_link FOREIGN KEY (link_id) REFERENCES scfd.post_links (id),
    CONSTRAINT ck_discoveries_detail_state CHECK (detail_state IN ('pending', 'captured', 'failed', 'gone'))
);

CREATE INDEX IF NOT EXISTS ix_discoveries_due ON scfd.discoveries (content_source_id, next_detail_at, id)
    WHERE detail_state IN ('pending', 'failed');
CREATE INDEX IF NOT EXISTS ix_discoveries_link ON scfd.discoveries (link_id) WHERE link_id IS NOT NULL;
CREATE INDEX IF NOT EXISTS ix_discoveries_published ON scfd.discoveries (published_at DESC, id) WHERE published_at IS NOT NULL;

CREATE TABLE IF NOT EXISTS scfd.discovery_scopes (
    pipeline_id   uuid        NOT NULL,
    discovery_id  uuid        NOT NULL,
    catalog_url   text        NOT NULL,
    -- The listing that last showed the discovery; empty when it was not recorded.
    section_url   text        NULL,
    first_seen_at timestamptz NOT NULL,
    last_seen_at  timestamptz NOT NULL,

    CONSTRAINT pk_discovery_scopes PRIMARY KEY (pipeline_id, discovery_id),
    CONSTRAINT fk_discovery_scopes_pipeline FOREIGN KEY (pipeline_id) REFERENCES scfd.pipelines (id) ON DELETE CASCADE,
    CONSTRAINT fk_discovery_scopes_discovery FOREIGN KEY (discovery_id) REFERENCES scfd.discoveries (id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS ix_discovery_scopes_first_seen ON scfd.discovery_scopes (pipeline_id, first_seen_at DESC, discovery_id DESC);
