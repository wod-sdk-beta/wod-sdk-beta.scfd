-- 008-post-links: a post as seen at one address of one source, and the pipelines that found it there.

-- A link has its own state. A merge moves it to the surviving post and an undo moves it back.
CREATE TABLE IF NOT EXISTS scfd.post_links (
    id                  uuid        NOT NULL,
    post_id             uuid        NOT NULL,
    content_source_id   uuid        NOT NULL,
    external_key        text        NOT NULL,
    url                 text        NOT NULL,
    url_key             bytea       NOT NULL,
    origin_key          text        NULL,
    role_type           text        NOT NULL DEFAULT 'primary',
    locale              text        NULL,
    check_capability    text        NOT NULL DEFAULT 'full',
    status              text        NOT NULL DEFAULT 'live',
    state_since         timestamptz NOT NULL,
    relist_count        integer     NOT NULL DEFAULT 0,
    -- The newest changed capture. No foreign key: captures is partitioned by its time.
    latest_capture_id   uuid        NULL,
    latest_captured_at  timestamptz NULL,
    latest_content_hash bytea       NULL,
    images_tx           xid8        NULL,
    first_seen_at       timestamptz NOT NULL,
    last_updated_at     timestamptz NOT NULL,
    gone_at             timestamptz NULL,
    retired_at          timestamptz NULL,
    retired_reason      text        NULL,

    CONSTRAINT pk_post_links PRIMARY KEY (id),
    CONSTRAINT ux_post_links_identity UNIQUE (content_source_id, external_key),
    CONSTRAINT fk_post_links_post FOREIGN KEY (post_id) REFERENCES scfd.posts (id),
    CONSTRAINT fk_post_links_content_source FOREIGN KEY (content_source_id) REFERENCES scfd.content_sources (id),
    CONSTRAINT ck_post_links_url_key CHECK (octet_length(url_key) = 16),
    CONSTRAINT ck_post_links_role CHECK (role_type IN ('primary', 'alternate', 'copy', 'part', 'reply')),
    CONSTRAINT ck_post_links_check CHECK (check_capability IN ('full', 'weak', 'none')),
    CONSTRAINT ck_post_links_status CHECK (status IN ('live', 'suspect', 'gone', 'relisted')),
    CONSTRAINT ck_post_links_retired CHECK (
        (retired_at IS NULL) = (retired_reason IS NULL)
        AND (retired_reason IS NULL OR retired_reason IN ('moved', 'merged_duplicate', 'covered_by_pool', 'source_removed')))
);

CREATE INDEX IF NOT EXISTS ix_post_links_post_content_source ON scfd.post_links (post_id, content_source_id);
CREATE INDEX IF NOT EXISTS ix_post_links_first_seen ON scfd.post_links (content_source_id, first_seen_at);
CREATE INDEX IF NOT EXISTS ix_post_links_url_key ON scfd.post_links (url_key);
CREATE INDEX IF NOT EXISTS ix_post_links_origin_key ON scfd.post_links (origin_key) WHERE origin_key IS NOT NULL;
CREATE INDEX IF NOT EXISTS ix_post_links_duplicate_hash ON scfd.post_links (latest_content_hash)
    WHERE retired_at IS NULL AND latest_content_hash IS NOT NULL;
CREATE INDEX IF NOT EXISTS ix_post_links_images_tx ON scfd.post_links (images_tx) WHERE images_tx IS NOT NULL;

CREATE OR REPLACE TRIGGER trg_post_links_stamp_images_added BEFORE INSERT ON scfd.post_links
    FOR EACH ROW EXECUTE FUNCTION scfd.stamp_images_tx();
CREATE OR REPLACE TRIGGER trg_post_links_stamp_images_changed
    BEFORE UPDATE OF post_id, content_source_id, retired_at, first_seen_at ON scfd.post_links
    FOR EACH ROW WHEN (OLD.post_id IS DISTINCT FROM NEW.post_id OR OLD.content_source_id IS DISTINCT FROM NEW.content_source_id
        OR OLD.retired_at IS DISTINCT FROM NEW.retired_at OR OLD.first_seen_at IS DISTINCT FROM NEW.first_seen_at)
    EXECUTE FUNCTION scfd.stamp_images_tx();

-- Several pipelines may read one source, so a link's source does not say whose post it is (docs:
-- packages/Module/Delivery/delivery.md § Which pipeline found a post). An imported link also belongs to a pipeline
-- declared later, until a run finds it.
CREATE TABLE IF NOT EXISTS scfd.post_link_pipelines (
    link_id       uuid        NOT NULL,
    pipeline_id   uuid        NOT NULL,
    is_imported   boolean     NOT NULL DEFAULT false,
    first_seen_at timestamptz NOT NULL,

    CONSTRAINT pk_post_link_pipelines PRIMARY KEY (link_id, pipeline_id),
    CONSTRAINT fk_post_link_pipelines_link FOREIGN KEY (link_id) REFERENCES scfd.post_links (id) ON DELETE CASCADE,
    CONSTRAINT fk_post_link_pipelines_pipeline FOREIGN KEY (pipeline_id) REFERENCES scfd.pipelines (id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS ix_post_link_pipelines_first ON scfd.post_link_pipelines (link_id, first_seen_at, pipeline_id);
CREATE INDEX IF NOT EXISTS ix_post_link_pipelines_pipeline ON scfd.post_link_pipelines (pipeline_id);
