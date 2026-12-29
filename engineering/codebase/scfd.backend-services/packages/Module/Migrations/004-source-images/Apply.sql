-- 004-source-images: the private copies of source images (docs: engineering/deployment/deployment.md § Private source media).

-- What the store collects: one row. The first host's clock sets collect_after.
CREATE TABLE IF NOT EXISTS scfd.source_image_policy (
    is_singleton  boolean     NOT NULL DEFAULT true,
    post_presets  text[]      NOT NULL DEFAULT ARRAY['s1', 's2', 's3', 's4', 's5'],
    collect_after timestamptz NULL,

    CONSTRAINT pk_source_image_policy PRIMARY KEY (is_singleton),
    CONSTRAINT ck_source_image_policy_is_singleton CHECK (is_singleton),
    CONSTRAINT ck_source_image_policy_post_presets CHECK (
        cardinality(post_presets) <= 5 AND post_presets <@ ARRAY['s1', 's2', 's3', 's4', 's5'])
);

INSERT INTO scfd.source_image_policy (is_singleton) VALUES (true) ON CONFLICT (is_singleton) DO NOTHING;

-- One image address of a source: its copy once stored, else the last attempt and when to try again.
CREATE TABLE IF NOT EXISTS scfd.source_assets (
    id                uuid        NOT NULL,
    content_source_id uuid        NOT NULL,
    kind              text        NOT NULL,
    origin_url        text        NOT NULL,
    -- The post an image was queued for, asked first whether it still wants the copy. No foreign key: 007 makes the
    -- posts, and an image whose post is gone is looked up in the others.
    post_id           uuid        NULL,
    file_id           uuid        NULL,
    bytes             bigint      NULL,
    outcome           text        NULL,
    retry_at          timestamptz NOT NULL DEFAULT now(),
    finished_at       timestamptz NULL,

    CONSTRAINT pk_source_assets PRIMARY KEY (id),
    CONSTRAINT ux_source_assets_origin UNIQUE (content_source_id, kind, origin_url),
    CONSTRAINT fk_source_assets_content_source FOREIGN KEY (content_source_id) REFERENCES scfd.content_sources (id) ON DELETE CASCADE,
    CONSTRAINT ck_source_assets_kind CHECK (kind IN ('favicon', 'image')),
    CONSTRAINT ck_source_assets_bytes CHECK (bytes >= 0)
);

CREATE UNIQUE INDEX IF NOT EXISTS ux_source_assets_favicon ON scfd.source_assets (content_source_id) WHERE kind = 'favicon';
-- The order a claim takes the jobs in ('favicon' sorts before 'image'), then the source: a claim passes the jobs of a
-- paused source without reading their rows.
CREATE INDEX IF NOT EXISTS ix_source_assets_pending ON scfd.source_assets (kind, retry_at, id, content_source_id)
    WHERE file_id IS NULL;

-- Marks a post or a link with the transaction that last changed what the image queue reads of it. A transaction id and
-- no time: one that commits late still has an id no pass has gone past.
CREATE OR REPLACE FUNCTION scfd.stamp_images_tx() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    NEW.images_tx := pg_current_xact_id();
    RETURN NEW;
END
$$;
