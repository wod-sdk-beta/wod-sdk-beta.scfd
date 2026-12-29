-- 017-subjects: the real things posts are about, bound to their posts. Rows hold names, facts and offers, never post text.

-- An event is one record across its editions; a listing is one record across authors and sites.
CREATE TABLE IF NOT EXISTS scfd.subjects (
    id                 uuid         NOT NULL,
    subject_type       text         NOT NULL,
    name               text         NOT NULL,
    name_key           text         NOT NULL,
    aliases            text[]       NOT NULL DEFAULT '{}',
    alias_keys         text[]       NOT NULL DEFAULT '{}',
    primary_domain     text         NULL,
    facts              jsonb        NOT NULL DEFAULT '{}',
    status             text         NOT NULL DEFAULT 'active',
    cadence_type       text         NOT NULL DEFAULT 'unknown',
    cadence_confidence numeric(4,3) NOT NULL DEFAULT 0,
    merged_into        uuid         NULL,
    first_seen_at      timestamptz  NOT NULL,
    last_seen_at       timestamptz  NOT NULL,
    created_at         timestamptz  NOT NULL,
    updated_at         timestamptz  NOT NULL,

    CONSTRAINT pk_subjects PRIMARY KEY (id),
    CONSTRAINT fk_subjects_merged_into FOREIGN KEY (merged_into) REFERENCES scfd.subjects (id),
    CONSTRAINT ck_subjects_type CHECK (subject_type IN ('event', 'listing')),
    CONSTRAINT ck_subjects_name CHECK (char_length(name) BETWEEN 1 AND 300),
    CONSTRAINT ck_subjects_name_key CHECK (char_length(name_key) <= 300),
    CONSTRAINT ck_subjects_facts CHECK (jsonb_typeof(facts) = 'object'),
    CONSTRAINT ck_subjects_status CHECK (status IN ('active', 'sold', 'withdrawn')),
    CONSTRAINT ck_subjects_cadence CHECK (cadence_type IN ('annual', 'semiannual', 'quarterly', 'monthly', 'irregular', 'unknown')),
    CONSTRAINT ck_subjects_cadence_confidence CHECK (cadence_confidence BETWEEN 0 AND 1),
    CONSTRAINT ck_subjects_merge CHECK (merged_into IS NULL OR merged_into <> id)
);

CREATE INDEX IF NOT EXISTS ix_subjects_open ON scfd.subjects (subject_type, last_seen_at DESC) WHERE merged_into IS NULL;
-- Pages the list of every open subject, newest first; ix_subjects_open serves it for one type.
CREATE INDEX IF NOT EXISTS ix_subjects_last_seen ON scfd.subjects (last_seen_at DESC, id) WHERE merged_into IS NULL;
CREATE INDEX IF NOT EXISTS ix_subjects_merged_into ON scfd.subjects (merged_into) WHERE merged_into IS NOT NULL;
-- Finds the open listings an ad may repeat by its rooms, floor and floor count; a fact a listing does not know is 'null'.
CREATE INDEX IF NOT EXISTS ix_subjects_listing_item ON scfd.subjects ((COALESCE(facts->'item'->'rooms','null')),
    (COALESCE(facts->'item'->'floor','null')), (COALESCE(facts->'item'->'floors','null'))) WHERE subject_type='listing' AND merged_into IS NULL;

-- Every name a subject is matched by, one row each, so a match reads one trigram index: its keys and, in lower case,
-- the names themselves.
CREATE TABLE IF NOT EXISTS scfd.subject_names (
    subject_id uuid    NOT NULL,
    is_key     boolean NOT NULL,
    name       text    NOT NULL,

    CONSTRAINT pk_subject_names PRIMARY KEY (subject_id, is_key, name),
    CONSTRAINT fk_subject_names_subject FOREIGN KEY (subject_id) REFERENCES scfd.subjects (id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS ix_subject_names_key ON scfd.subject_names USING gin (name gin_trgm_ops) WHERE is_key;
CREATE INDEX IF NOT EXISTS ix_subject_names_name ON scfd.subject_names USING gin (name gin_trgm_ops) WHERE NOT is_key;

CREATE OR REPLACE FUNCTION scfd.write_subject_names() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    DELETE FROM scfd.subject_names stored WHERE stored.subject_id = NEW.id
        AND stored.name <> ALL (CASE WHEN stored.is_key THEN NEW.alias_keys || NEW.name_key
            ELSE ARRAY(SELECT lower(n.name) FROM unnest(NEW.aliases || NEW.name) AS n(name)) END);
    INSERT INTO scfd.subject_names (subject_id, is_key, name)
    SELECT NEW.id, true, k.name FROM unnest(NEW.alias_keys || NEW.name_key) AS k(name) WHERE k.name <> ''
    UNION
    SELECT NEW.id, false, lower(n.name) FROM unnest(NEW.aliases || NEW.name) AS n(name)
    ON CONFLICT DO NOTHING;
    RETURN NULL;
END
$$;

CREATE OR REPLACE TRIGGER trg_subjects_write_names AFTER INSERT OR UPDATE OF name, name_key, aliases, alias_keys ON scfd.subjects
    FOR EACH ROW EXECUTE FUNCTION scfd.write_subject_names();

-- One run of an event. A predicted row is the next run the cadence expects, and a real one replaces it; history keeps
-- every earlier value with the post that changed it.
CREATE TABLE IF NOT EXISTS scfd.subject_occurrences (
    id              uuid        NOT NULL,
    subject_id      uuid        NOT NULL,
    label           text        NOT NULL,
    starts          date        NOT NULL,
    ends            date        NULL,
    precision_level text        NOT NULL,
    certainty_type  text        NOT NULL,
    is_predicted    boolean     NOT NULL DEFAULT false,
    status          text        NOT NULL DEFAULT 'scheduled',
    place           jsonb       NULL,
    history         jsonb       NOT NULL DEFAULT '[]',
    created_at      timestamptz NOT NULL,
    updated_at      timestamptz NOT NULL,

    CONSTRAINT pk_subject_occurrences PRIMARY KEY (id),
    CONSTRAINT fk_subject_occurrences_subject FOREIGN KEY (subject_id) REFERENCES scfd.subjects (id) ON DELETE CASCADE,
    CONSTRAINT ck_subject_occurrences_label CHECK (char_length(label) BETWEEN 1 AND 40),
    CONSTRAINT ck_subject_occurrences_dates CHECK (ends IS NULL OR ends >= starts),
    CONSTRAINT ck_subject_occurrences_precision CHECK (precision_level IN ('year', 'month', 'day', 'hour', 'minute', 'second')),
    CONSTRAINT ck_subject_occurrences_certainty CHECK (certainty_type IN ('stated', 'estimated')),
    CONSTRAINT ck_subject_occurrences_is_predicted CHECK (NOT is_predicted OR certainty_type = 'estimated'),
    CONSTRAINT ck_subject_occurrences_status CHECK (status IN ('scheduled', 'cancelled', 'postponed', 'held', 'unknown')),
    CONSTRAINT ck_subject_occurrences_place CHECK (place IS NULL OR jsonb_typeof(place) = 'object'),
    CONSTRAINT ck_subject_occurrences_history CHECK (jsonb_typeof(history) = 'array')
);

CREATE INDEX IF NOT EXISTS ix_subject_occurrences_subject ON scfd.subject_occurrences (subject_id, starts);

-- A post's binding to a subject: its role, what an update changed and, for a listing, the post's own offer. A digest
-- post has one row per subject it lists. content_hash and use_case name the extraction answer the row came from.
CREATE TABLE IF NOT EXISTS scfd.subject_relations (
    post_id       uuid         NOT NULL,
    subject_id    uuid         NOT NULL,
    occurrence_id uuid         NULL,
    role_type     text         NOT NULL,
    updates       text[]       NOT NULL DEFAULT '{}',
    offer         jsonb        NULL,
    confidence    numeric(4,3) NOT NULL,
    content_hash  bytea        NOT NULL,
    use_case      text         NOT NULL,
    created_at    timestamptz  NOT NULL,
    updated_at    timestamptz  NOT NULL,

    CONSTRAINT pk_subject_relations PRIMARY KEY (post_id, subject_id),
    CONSTRAINT fk_subject_relations_post FOREIGN KEY (post_id) REFERENCES scfd.posts (id) ON DELETE CASCADE,
    CONSTRAINT fk_subject_relations_subject FOREIGN KEY (subject_id) REFERENCES scfd.subjects (id) ON DELETE CASCADE,
    CONSTRAINT fk_subject_relations_occurrence FOREIGN KEY (occurrence_id) REFERENCES scfd.subject_occurrences (id) ON DELETE SET NULL,
    CONSTRAINT ck_subject_relations_role CHECK (role_type IN ('announcement', 'update', 'report', 'mention', 'unsure')),
    CONSTRAINT ck_subject_relations_updates CHECK (role_type = 'update' OR cardinality(updates) = 0),
    CONSTRAINT ck_subject_relations_offer CHECK (offer IS NULL OR jsonb_typeof(offer) = 'object'),
    CONSTRAINT ck_subject_relations_confidence CHECK (confidence BETWEEN 0 AND 1),
    CONSTRAINT ck_subject_relations_hash CHECK (octet_length(content_hash) = 32),
    CONSTRAINT ck_subject_relations_use_case CHECK (use_case IN ('extract-event', 'extract-listing'))
);

CREATE INDEX IF NOT EXISTS ix_subject_relations_subject ON scfd.subject_relations (subject_id, created_at);
CREATE INDEX IF NOT EXISTS ix_subject_relations_occurrence ON scfd.subject_relations (occurrence_id) WHERE occurrence_id IS NOT NULL;
CREATE INDEX IF NOT EXISTS ix_subject_relations_offer ON scfd.subject_relations ((offer->>'contentSourceId'), (offer->>'externalKey'))
    WHERE offer IS NOT NULL;

-- A pair an operator split: never matched or merged again.
CREATE TABLE IF NOT EXISTS scfd.subject_keep_apart (
    left_subject_id  uuid        NOT NULL,
    right_subject_id uuid        NOT NULL,
    created_at       timestamptz NOT NULL,

    CONSTRAINT pk_subject_keep_apart PRIMARY KEY (left_subject_id, right_subject_id),
    CONSTRAINT fk_subject_keep_apart_left FOREIGN KEY (left_subject_id) REFERENCES scfd.subjects (id) ON DELETE CASCADE,
    CONSTRAINT fk_subject_keep_apart_right FOREIGN KEY (right_subject_id) REFERENCES scfd.subjects (id) ON DELETE CASCADE,
    CONSTRAINT ck_subject_keep_apart_order CHECK (left_subject_id < right_subject_id)
);

-- A match too weak or too ambiguous to bind, kept for review with its best candidate until a later answer binds.
CREATE TABLE IF NOT EXISTS scfd.subject_flags (
    post_id      uuid         NOT NULL,
    content_hash bytea        NOT NULL,
    use_case     text         NOT NULL,
    field        text         NOT NULL,
    reason       text         NOT NULL,
    candidate_id uuid         NULL,
    confidence   numeric(4,3) NULL,
    created_at   timestamptz  NOT NULL,
    resolved_at  timestamptz  NULL,

    CONSTRAINT pk_subject_flags PRIMARY KEY (post_id, content_hash, use_case, field),
    CONSTRAINT fk_subject_flags_post FOREIGN KEY (post_id) REFERENCES scfd.posts (id) ON DELETE CASCADE,
    CONSTRAINT fk_subject_flags_candidate FOREIGN KEY (candidate_id) REFERENCES scfd.subjects (id) ON DELETE SET NULL,
    CONSTRAINT ck_subject_flags_hash CHECK (octet_length(content_hash) = 32),
    CONSTRAINT ck_subject_flags_use_case CHECK (use_case IN ('extract-event', 'extract-listing')),
    CONSTRAINT ck_subject_flags_field CHECK (field IN ('match', 'name')),
    CONSTRAINT ck_subject_flags_confidence CHECK (confidence IS NULL OR confidence BETWEEN 0 AND 1)
);

CREATE INDEX IF NOT EXISTS ix_subject_flags_open ON scfd.subject_flags (created_at) WHERE resolved_at IS NULL;

-- The change feed: one row per change, written with it. A reader pages by (tx, id) below the oldest open transaction,
-- so a row committed late is never skipped.
CREATE TABLE IF NOT EXISTS scfd.subject_events (
    id            bigint      GENERATED ALWAYS AS IDENTITY,
    tx            xid8        NOT NULL DEFAULT pg_current_xact_id(),
    event_id      uuid        NOT NULL,
    type          text        NOT NULL,
    subject_id    uuid        NOT NULL,
    subject_type  text        NOT NULL,
    domain        text        NULL,
    occurrence_id uuid        NULL,
    post_id       uuid        NULL,
    payload       jsonb       NOT NULL DEFAULT '{}',
    occurred_at   timestamptz NOT NULL,

    CONSTRAINT pk_subject_events PRIMARY KEY (id),
    CONSTRAINT ux_subject_events_event_id UNIQUE (event_id),
    CONSTRAINT fk_subject_events_subject FOREIGN KEY (subject_id) REFERENCES scfd.subjects (id) ON DELETE CASCADE,
    CONSTRAINT ck_subject_events_type CHECK (type IN (
        'subject.created', 'subject.updated', 'subject.merged', 'subject.split', 'occurrence.added', 'occurrence.updated',
        'occurrence.confirmed', 'occurrence.predicted', 'occurrence.removed')),
    CONSTRAINT ck_subject_events_subject_type CHECK (subject_type IN ('event', 'listing')),
    CONSTRAINT ck_subject_events_payload CHECK (jsonb_typeof(payload) = 'object')
);

CREATE INDEX IF NOT EXISTS ix_subject_events_cursor ON scfd.subject_events (tx, id);
CREATE INDEX IF NOT EXISTS ix_subject_events_subject ON scfd.subject_events (subject_id, id);
