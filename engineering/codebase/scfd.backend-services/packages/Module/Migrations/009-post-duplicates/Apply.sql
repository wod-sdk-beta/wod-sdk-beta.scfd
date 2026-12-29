-- 009-post-duplicates: which links are copies of another, and the merges an operator made or refused.

-- A copy points at its reference and never at another copy, so checking either reading again refreshes the group.
CREATE TABLE IF NOT EXISTS scfd.post_duplicates (
    link_id           uuid        NOT NULL,
    reference_link_id uuid        NOT NULL,
    match             text        NOT NULL,
    similarity        real        NOT NULL,
    matched_at        timestamptz NOT NULL,

    CONSTRAINT pk_post_duplicates PRIMARY KEY (link_id),
    CONSTRAINT fk_post_duplicates_link FOREIGN KEY (link_id) REFERENCES scfd.post_links (id) ON DELETE CASCADE,
    CONSTRAINT fk_post_duplicates_reference_link FOREIGN KEY (reference_link_id) REFERENCES scfd.post_links (id) ON DELETE CASCADE,
    CONSTRAINT ck_post_duplicates_distinct_links CHECK (link_id <> reference_link_id),
    CONSTRAINT ck_post_duplicates_match CHECK (match IN ('exact', 'similar')),
    CONSTRAINT ck_post_duplicates_similarity CHECK (similarity BETWEEN 0 AND 1)
);

CREATE INDEX IF NOT EXISTS ix_post_duplicates_reference_link ON scfd.post_duplicates (reference_link_id);

-- link_ids are the links the merge moved, which its undo moves back.
CREATE TABLE IF NOT EXISTS scfd.post_merges (
    id          uuid        NOT NULL,
    survivor_id uuid        NOT NULL,
    loser_id    uuid        NOT NULL,
    link_ids    uuid[]      NOT NULL,
    created_at  timestamptz NOT NULL,
    undone_at   timestamptz NULL,

    CONSTRAINT pk_post_merges PRIMARY KEY (id),
    CONSTRAINT fk_post_merges_survivor FOREIGN KEY (survivor_id) REFERENCES scfd.posts (id),
    CONSTRAINT fk_post_merges_loser FOREIGN KEY (loser_id) REFERENCES scfd.posts (id),
    CONSTRAINT ck_post_merges_distinct_posts CHECK (survivor_id <> loser_id)
);

-- A pair an operator keeps apart, once, in id order.
CREATE TABLE IF NOT EXISTS scfd.post_keep_apart (
    left_post_id  uuid        NOT NULL,
    right_post_id uuid        NOT NULL,
    created_at    timestamptz NOT NULL,

    CONSTRAINT pk_post_keep_apart PRIMARY KEY (left_post_id, right_post_id),
    CONSTRAINT fk_post_keep_apart_left FOREIGN KEY (left_post_id) REFERENCES scfd.posts (id),
    CONSTRAINT fk_post_keep_apart_right FOREIGN KEY (right_post_id) REFERENCES scfd.posts (id),
    CONSTRAINT ck_post_keep_apart_order CHECK (left_post_id < right_post_id)
);
