-- 016-post-processing: what models are asked about a post, their answers, and the runs an operator starts over stored posts.

-- A run an operator started over stored posts: what it covers and what it queued.
CREATE TABLE IF NOT EXISTS scfd.processing_runs (
    id                 uuid        NOT NULL,
    scope              text        NOT NULL,
    use_cases          text[]      NOT NULL,
    post_ids           uuid[]      NOT NULL DEFAULT '{}',
    content_source_ids uuid[]      NOT NULL DEFAULT '{}',
    since              timestamptz NULL,
    prompt_before      integer     NULL,
    counts             jsonb       NOT NULL DEFAULT '{}',
    requested_by       text        NULL,
    created_at         timestamptz NOT NULL,

    CONSTRAINT pk_processing_runs PRIMARY KEY (id),
    CONSTRAINT ck_processing_runs_scope CHECK (scope IN ('posts', 'sources', 'all')),
    CONSTRAINT ck_processing_runs_use_cases CHECK (
        cardinality(use_cases) > 0 AND use_cases <@ ARRAY['post-tags', 'extract-event', 'extract-listing']),
    CONSTRAINT ck_processing_runs_prompt_before CHECK (prompt_before IS NULL OR prompt_before > 0),
    CONSTRAINT ck_processing_runs_counts CHECK (jsonb_typeof(counts) = 'object')
);

CREATE INDEX IF NOT EXISTS ix_processing_runs_created ON scfd.processing_runs (created_at);

-- Work on one post outside any pipeline run: one row per post and kind with the content it waits to process, a retry
-- time and a lease. A later write of the post replaces the waiting content.
CREATE TABLE IF NOT EXISTS scfd.post_work (
    post_id      uuid        NOT NULL,
    kind         text        NOT NULL,
    content_hash bytea       NOT NULL,
    run_id       uuid        NULL,
    is_explicit  boolean     NOT NULL DEFAULT false,
    attempts     integer     NOT NULL DEFAULT 0,
    last_error   text        NULL,
    lease_owner  text        NULL,
    lease_until  timestamptz NULL,
    not_before   timestamptz NOT NULL,
    queued_at    timestamptz NOT NULL,

    CONSTRAINT pk_post_work PRIMARY KEY (post_id, kind),
    CONSTRAINT fk_post_work_post FOREIGN KEY (post_id) REFERENCES scfd.posts (id) ON DELETE CASCADE,
    CONSTRAINT ck_post_work_kind CHECK (kind IN ('post-tags', 'extract-event', 'extract-listing', 'subject-resolve')),
    CONSTRAINT ck_post_work_hash CHECK (octet_length(content_hash) = 32),
    CONSTRAINT ck_post_work_attempts CHECK (attempts >= 0),
    CONSTRAINT ck_post_work_lease CHECK ((lease_owner IS NULL) = (lease_until IS NULL))
);

-- Many rows are queued at one instant, so the claim's order needs the post beside the time.
CREATE INDEX IF NOT EXISTS ix_post_work_due ON scfd.post_work (kind, not_before, post_id);

-- One tagging answer per post and content. content_hash is the SHA-256 of the title and text, so a revision that only
-- writes tags back queues nothing. A failed or unavailable answer keeps its status and writes no tags.
CREATE TABLE IF NOT EXISTS scfd.post_tags (
    post_id        uuid         NOT NULL,
    content_hash   bytea        NOT NULL,
    revision       integer      NOT NULL,
    status         text         NOT NULL,
    subject_type   text         NULL,
    timeframe_type text         NULL,
    domains        jsonb        NOT NULL DEFAULT '[]',
    topics         text[]       NOT NULL DEFAULT '{}',
    language       text         NULL,
    title_en       text         NULL,
    about          text         NULL,
    items          integer      NULL,
    confidence     numeric(4,3) NULL,
    flags          jsonb        NOT NULL DEFAULT '[]',
    error          text         NULL,
    inference_id   uuid         NULL,
    model          text         NULL,
    prompt_version integer      NULL,
    prompt_hash    text         NULL,
    created_at     timestamptz  NOT NULL,

    CONSTRAINT pk_post_tags PRIMARY KEY (post_id, content_hash),
    CONSTRAINT fk_post_tags_post FOREIGN KEY (post_id) REFERENCES scfd.posts (id) ON DELETE CASCADE,
    CONSTRAINT ck_post_tags_hash CHECK (octet_length(content_hash) = 32),
    CONSTRAINT ck_post_tags_status CHECK (status IN ('done', 'failed', 'unavailable')),
    CONSTRAINT ck_post_tags_done CHECK (status <> 'done' OR subject_type IS NOT NULL AND timeframe_type IS NOT NULL),
    CONSTRAINT ck_post_tags_subject_type CHECK (subject_type IS NULL OR subject_type IN ('event', 'listing', 'none', 'unsure')),
    CONSTRAINT ck_post_tags_timeframe CHECK (
        timeframe_type IS NULL OR timeframe_type IN ('upcoming', 'ongoing', 'past', 'evergreen', 'unsure')),
    CONSTRAINT ck_post_tags_domains CHECK (jsonb_typeof(domains) = 'array'),
    CONSTRAINT ck_post_tags_items CHECK (items IS NULL OR items >= 0),
    CONSTRAINT ck_post_tags_confidence CHECK (confidence IS NULL OR confidence BETWEEN 0 AND 1),
    CONSTRAINT ck_post_tags_flags CHECK (jsonb_typeof(flags) = 'array')
);

CREATE INDEX IF NOT EXISTS ix_post_tags_done ON scfd.post_tags (post_id, created_at DESC) WHERE status = 'done';
CREATE INDEX IF NOT EXISTS ix_post_tags_created ON scfd.post_tags (created_at);

-- One extraction answer per post, content and use case, under the hash its tagging answer has. answer holds the checked
-- shape with quotes as evidence; the post itself is never written. A later failure never replaces a done answer.
CREATE TABLE IF NOT EXISTS scfd.post_extractions (
    post_id        uuid        NOT NULL,
    content_hash   bytea       NOT NULL,
    use_case       text        NOT NULL,
    revision       integer     NOT NULL,
    status         text        NOT NULL,
    role           text        NULL,
    answer         jsonb       NULL,
    flags          jsonb       NOT NULL DEFAULT '[]',
    error          text        NULL,
    attempts       integer     NOT NULL DEFAULT 1,
    inference_id   uuid        NULL,
    model          text        NULL,
    prompt_version integer     NULL,
    prompt_hash    text        NULL,
    created_at     timestamptz NOT NULL,
    updated_at     timestamptz NOT NULL,

    CONSTRAINT pk_post_extractions PRIMARY KEY (post_id, content_hash, use_case),
    CONSTRAINT fk_post_extractions_post FOREIGN KEY (post_id) REFERENCES scfd.posts (id) ON DELETE CASCADE,
    CONSTRAINT ck_post_extractions_hash CHECK (octet_length(content_hash) = 32),
    CONSTRAINT ck_post_extractions_use_case CHECK (use_case IN ('extract-event', 'extract-listing')),
    CONSTRAINT ck_post_extractions_status CHECK (status IN ('done', 'failed', 'unavailable')),
    CONSTRAINT ck_post_extractions_done CHECK (status <> 'done' OR answer IS NOT NULL AND role IS NOT NULL),
    CONSTRAINT ck_post_extractions_role CHECK (role IS NULL OR role IN ('announcement', 'update', 'report', 'mention', 'unsure')),
    CONSTRAINT ck_post_extractions_answer CHECK (answer IS NULL OR jsonb_typeof(answer) = 'object'),
    CONSTRAINT ck_post_extractions_flags CHECK (jsonb_typeof(flags) = 'array'),
    CONSTRAINT ck_post_extractions_attempts CHECK (attempts >= 1)
);

CREATE INDEX IF NOT EXISTS ix_post_extractions_done ON scfd.post_extractions (post_id, use_case, updated_at DESC) WHERE status = 'done';
CREATE INDEX IF NOT EXISTS ix_post_extractions_updated ON scfd.post_extractions (updated_at);
