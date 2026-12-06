-- lint-allow: expand-only a rename with no external users: the release that runs it reads only the new names
-- 070-stored-predicate-and-update-names: the stored booleans read as predicates and what said change says update
-- (decided 2026-12-06; docs: packages/Module/Migrations/migrations.md § Schema).
--
--   - scfd.post_revisions.changed is updated_fields, with the constraint named after it
--   - scfd.subject_events.type subject.changed and occurrence.changed are subject.updated and occurrence.updated
--   - stored documents take the contracts' new keys and keep every other key and value:
--       post envelopes (scfd.posts.base, scfd.link_readings.fields, scfd.subscription_event.payload.base)
--                                      language.mixed, prices[].negotiable, dates[].yearInferred,
--                                      extras.listing.offers[].negotiable, .features[].present, .publisher.verified,
--                                      and the listing's evidence[].path and unknownValues[].path that name those
--       scfd.runs.frozen               adapter.steps[].requires.queueAtHostPace
--       scfd.work_item.plan_ref        requirements.queueAtHostPace
--       scfd.subject_events.payload    changes
--   - a model's answer keys stay, scfd.post_tags.domains[].primary among them
--   - scfd.stored_name_rewrites first records each rename: the table and column, the row, the path inside the value, the
--     new name and, for a renamed value, the old one; that is all the rollback restores
--   - only an old name is recorded and renamed, so a rerun finds nothing left to do and keeps the records

DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM information_schema.columns
        WHERE table_schema = 'scfd' AND table_name = 'post_revisions' AND column_name = 'changed') THEN
        ALTER TABLE scfd.post_revisions RENAME COLUMN changed TO updated_fields;
    END IF;

    IF EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = 'scfd.post_revisions'::regclass
            AND conname = 'post_revisions_changed_not_null') THEN
        ALTER TABLE scfd.post_revisions RENAME CONSTRAINT post_revisions_changed_not_null TO post_revisions_updated_fields_not_null;
    END IF;
END
$$;

CREATE TABLE IF NOT EXISTS scfd.stored_name_rewrites (
    target   varchar(64) NOT NULL,
    row_id   uuid        NOT NULL,
    path     text[]      NOT NULL,
    new_name text        NOT NULL,
    old_name text        NULL,
    CONSTRAINT pk_stored_name_rewrites PRIMARY KEY (target, row_id, path)
);

-- renamed keys: the old key's path and the new key
WITH envelopes AS (
    SELECT 'posts.base' AS target, id AS row_id, ARRAY[]::text[] AS parent, base AS document
    FROM scfd.posts
    UNION ALL
    SELECT 'link_readings.fields', link_id, ARRAY[]::text[], fields
    FROM scfd.link_readings
    UNION ALL
    SELECT 'subscription_event.payload', event_id, ARRAY['base'], payload -> 'base'
    FROM scfd.subscription_event
),
documents AS (
    SELECT target, row_id, parent || wanted.at AS parent, document #> wanted.at AS holder, wanted.old_key, wanted.new_key
    FROM envelopes
    CROSS JOIN (VALUES (ARRAY['language'], 'mixed', 'isMixed'),
        (ARRAY['extras', 'listing', 'publisher'], 'verified', 'isVerified')) AS wanted(at, old_key, new_key)
    UNION ALL
    SELECT target, row_id, parent || wanted.at || (entry.position - 1)::text, entry.item, wanted.old_key, wanted.new_key
    FROM envelopes
    CROSS JOIN (VALUES (ARRAY['prices'], 'negotiable', 'isNegotiable'),
        (ARRAY['dates'], 'yearInferred', 'isYearInferred'),
        (ARRAY['extras', 'listing', 'offers'], 'negotiable', 'isNegotiable'),
        (ARRAY['extras', 'listing', 'features'], 'present', 'isPresent')) AS wanted(at, old_key, new_key)
    CROSS JOIN LATERAL jsonb_array_elements(
            CASE WHEN jsonb_typeof(document #> wanted.at) = 'array' THEN document #> wanted.at END)
        WITH ORDINALITY AS entry(item, position)
    UNION ALL
    SELECT 'runs.frozen', id, ARRAY['adapter', 'steps', (entry.position - 1)::text, 'requires'], entry.item -> 'requires',
        'queueAtHostPace', 'shouldQueueAtHostPace'
    FROM scfd.runs
    CROSS JOIN LATERAL jsonb_array_elements(
            CASE WHEN jsonb_typeof(frozen #> '{adapter,steps}') = 'array' THEN frozen #> '{adapter,steps}' END)
        WITH ORDINALITY AS entry(item, position)
    UNION ALL
    SELECT 'work_item.plan_ref', id, ARRAY['requirements'], plan_ref -> 'requirements', 'queueAtHostPace', 'shouldQueueAtHostPace'
    FROM scfd.work_item
    UNION ALL
    SELECT 'subject_events.payload', event_id, ARRAY[]::text[], payload, 'changes', 'updates'
    FROM scfd.subject_events
)
INSERT INTO scfd.stored_name_rewrites (target, row_id, path, new_name)
SELECT target, row_id, parent || old_key, new_key
FROM documents
WHERE jsonb_typeof(holder) = 'object' AND holder ? old_key AND NOT holder ? new_key
ON CONFLICT (target, row_id, path) DO NOTHING;

-- renamed values: a listing's pointers to a renamed field
WITH envelopes AS (
    SELECT 'posts.base' AS target, id AS row_id, ARRAY[]::text[] AS parent, base AS document
    FROM scfd.posts
    UNION ALL
    SELECT 'link_readings.fields', link_id, ARRAY[]::text[], fields
    FROM scfd.link_readings
    UNION ALL
    SELECT 'subscription_event.payload', event_id, ARRAY['base'], payload -> 'base'
    FROM scfd.subscription_event
)
INSERT INTO scfd.stored_name_rewrites (target, row_id, path, new_name, old_name)
SELECT target, row_id, parent || ARRAY['extras', 'listing', list.name, (entry.position - 1)::text, 'path'],
    CASE WHEN entry.item ->> 'path' = '/publisher/verified' THEN '/publisher/isVerified'
        ELSE regexp_replace(entry.item ->> 'path', '/negotiable$', '/isNegotiable') END,
    entry.item ->> 'path'
FROM envelopes
CROSS JOIN (VALUES ('evidence'), ('unknownValues')) AS list(name)
CROSS JOIN LATERAL jsonb_array_elements(
        CASE WHEN jsonb_typeof(document #> ARRAY['extras', 'listing', list.name]) = 'array'
            THEN document #> ARRAY['extras', 'listing', list.name] END)
    WITH ORDINALITY AS entry(item, position)
WHERE entry.item ->> 'path' = '/publisher/verified' OR entry.item ->> 'path' ~ '^/offers/[0-9]+/negotiable$'
ON CONFLICT (target, row_id, path) DO NOTHING;

INSERT INTO scfd.stored_name_rewrites (target, row_id, path, new_name, old_name)
SELECT 'subject_events.type', event_id, ARRAY[]::text[], replace(type, '.changed', '.updated'), type
FROM scfd.subject_events
WHERE type IN ('subject.changed', 'occurrence.changed')
ON CONFLICT (target, row_id, path) DO NOTHING;

-- one name at a time, since a document can hold several
DO $$
DECLARE
    item record;
    id_column text;
BEGIN
    FOR item IN SELECT * FROM scfd.stored_name_rewrites WHERE target <> 'subject_events.type' LOOP
        id_column := CASE WHEN item.target IN ('posts.base', 'runs.frozen', 'work_item.plan_ref') THEN 'id'
            WHEN item.target = 'link_readings.fields' THEN 'link_id' ELSE 'event_id' END;
        IF item.old_name IS NULL THEN
            EXECUTE format('UPDATE scfd.%1$I SET %2$I = jsonb_set(%2$I #- $2, $3, %2$I #> $2, true) '
                'WHERE %3$I = $1 AND %2$I #> $2 IS NOT NULL AND %2$I #> $3 IS NULL',
                split_part(item.target, '.', 1), split_part(item.target, '.', 2), id_column)
                USING item.row_id, item.path, trim_array(item.path, 1) || item.new_name;
        ELSE
            EXECUTE format('UPDATE scfd.%1$I SET %2$I = jsonb_set(%2$I, $2, to_jsonb($4), false) '
                'WHERE %3$I = $1 AND %2$I #>> $2 = $3',
                split_part(item.target, '.', 1), split_part(item.target, '.', 2), id_column)
                USING item.row_id, item.path, item.old_name, item.new_name;
        END IF;
    END LOOP;
END
$$;

ALTER TABLE scfd.subject_events DROP CONSTRAINT IF EXISTS ck_subject_events_type;
UPDATE scfd.subject_events AS event SET type = record.new_name
FROM scfd.stored_name_rewrites AS record
WHERE record.target = 'subject_events.type' AND event.event_id = record.row_id AND event.type = record.old_name;
ALTER TABLE scfd.subject_events ADD CONSTRAINT ck_subject_events_type CHECK (type IN ('subject.created', 'subject.updated', 'subject.merged',
        'subject.split', 'occurrence.added', 'occurrence.updated', 'occurrence.confirmed', 'occurrence.predicted', 'occurrence.removed')) NOT VALID;
ALTER TABLE scfd.subject_events VALIDATE CONSTRAINT ck_subject_events_type;
