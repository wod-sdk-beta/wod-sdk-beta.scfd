-- 007-posts: the canonical post, its text per locale and its revisions.

-- A post is derived from what its links read, field by field, and never patched in place.
CREATE TABLE IF NOT EXISTS scfd.posts (
    id              uuid        NOT NULL,
    kind            text        NOT NULL,
    base            jsonb       NOT NULL DEFAULT '{}',
    -- Which link gave each field of base.
    field_prov      jsonb       NOT NULL DEFAULT '{}',
    -- What a source's lists read of every post, kept beside base: a read of base opens the whole document.
    title           text        GENERATED ALWAYS AS (base->>'title') STORED,
    posted_at_text  text        GENERATED ALWAYS AS (base->'postedAt'->>'value') STORED,
    primary_locale  text        GENERATED ALWAYS AS (base->'language'->>'code') STORED,
    revision        integer     NOT NULL DEFAULT 1,
    status          text        NOT NULL DEFAULT 'live',
    state_since     timestamptz NOT NULL,
    dedup_state     text        NOT NULL DEFAULT 'pending',
    merged_into     uuid        NULL,
    relist_count    integer     NOT NULL DEFAULT 0,
    images_tx       xid8        NULL,
    published_at    timestamptz NULL,
    first_seen_at   timestamptz NOT NULL,
    last_updated_at timestamptz NOT NULL,
    purged_at       timestamptz NULL,

    CONSTRAINT pk_posts PRIMARY KEY (id),
    CONSTRAINT fk_posts_merged_into FOREIGN KEY (merged_into) REFERENCES scfd.posts (id),
    CONSTRAINT ck_posts_status CHECK (status IN ('live', 'suspect', 'gone')),
    CONSTRAINT ck_posts_dedup CHECK (dedup_state IN ('pending', 'settled'))
);

CREATE INDEX IF NOT EXISTS ix_posts_kind ON scfd.posts (kind, first_seen_at DESC);
CREATE INDEX IF NOT EXISTS ix_posts_status ON scfd.posts (status, state_since);
CREATE INDEX IF NOT EXISTS ix_posts_last_updated ON scfd.posts (last_updated_at DESC, id DESC) WHERE merged_into IS NULL;
CREATE INDEX IF NOT EXISTS ix_posts_merged_into ON scfd.posts (merged_into) WHERE merged_into IS NOT NULL;
CREATE INDEX IF NOT EXISTS ix_posts_images_tx ON scfd.posts (images_tx) WHERE images_tx IS NOT NULL;
-- The key is the expression PostgresSubjectRepository.OwnYear reads by: the planner takes the index for no other. It
-- holds every post: a partial one would offer every other statement a scan of all of them.
CREATE INDEX IF NOT EXISTS ix_posts_year ON scfd.posts ((coalesce(
    CASE WHEN base->'postedAt'->>'value' ~ '^[0-9]{4}' THEN left(base->'postedAt'->>'value', 4)::int END,
    extract(year FROM first_seen_at AT TIME ZONE 'UTC')::int)));
-- Finds the posts that show one image, for a queued copy whose own post dropped it (PostgresContentSourceAssetRepository).
CREATE INDEX IF NOT EXISTS ix_posts_media ON scfd.posts USING gin ((base->'media') jsonb_path_ops);

CREATE OR REPLACE TRIGGER trg_posts_stamp_images_added BEFORE INSERT ON scfd.posts
    FOR EACH ROW EXECUTE FUNCTION scfd.stamp_images_tx();
CREATE OR REPLACE TRIGGER trg_posts_stamp_images_changed BEFORE UPDATE OF base, status, merged_into ON scfd.posts
    FOR EACH ROW WHEN (OLD.status IS DISTINCT FROM NEW.status OR OLD.merged_into IS DISTINCT FROM NEW.merged_into
        OR OLD.base->'media' IS DISTINCT FROM NEW.base->'media')
    EXECUTE FUNCTION scfd.stamp_images_tx();

-- match_text is the normalized text a new reading is compared with; the hashes find the same text and numbers.
CREATE TABLE IF NOT EXISTS scfd.post_texts (
    post_id        uuid        NOT NULL,
    locale         text        NOT NULL,
    link_id        uuid        NULL,
    title          text        NULL,
    body           text        NULL,
    match_text     text        NOT NULL DEFAULT '',
    text_norm_hash bytea       NULL,
    num_sig        bytea       NULL,
    updated_at     timestamptz NOT NULL,

    CONSTRAINT pk_post_texts PRIMARY KEY (post_id, locale),
    CONSTRAINT fk_post_texts_post FOREIGN KEY (post_id) REFERENCES scfd.posts (id) ON DELETE CASCADE,
    CONSTRAINT ck_post_texts_match CHECK (char_length(match_text) <= 1000),
    CONSTRAINT ck_post_texts_hashes CHECK (
        (text_norm_hash IS NULL OR octet_length(text_norm_hash) = 16) AND (num_sig IS NULL OR octet_length(num_sig) = 16))
);

CREATE INDEX IF NOT EXISTS ix_post_texts_norm_hash ON scfd.post_texts (text_norm_hash) WHERE text_norm_hash IS NOT NULL;

-- content_hash is the hash an answer of the AI layers is stored under, so a text that comes back finds its answers.
CREATE TABLE IF NOT EXISTS scfd.post_revisions (
    post_id        uuid        NOT NULL,
    revision       integer     NOT NULL,
    updated_fields text[]      NOT NULL DEFAULT '{}',
    content_hash   bytea       NULL,
    prices_hash    bytea       NULL,
    at             timestamptz NOT NULL,

    CONSTRAINT pk_post_revisions PRIMARY KEY (post_id, revision),
    CONSTRAINT fk_post_revisions_post FOREIGN KEY (post_id) REFERENCES scfd.posts (id) ON DELETE CASCADE
);
