-- lint-allow: expand-only a rename with no external users: the release that runs it reads only the new names
-- 071-post-update-and-result-names: what 070 left. A subject post's changes are its updates, and the booleans of an
-- event's extras and of a processor's result read as predicates (decided 2026-12-06; docs:
-- packages/Module/Migrations/migrations.md § Schema).
--
--   - scfd.subject_relations.changes is updates, with the check and the not-null constraint named after it
--   - stored documents take the writers' new keys and keep every other key and value:
--       post envelopes (scfd.posts.base, scfd.link_readings.fields, scfd.subscription_event.payload.base)
--                                      extras.event.language.mixed, extras.event.offers[].negotiable
--       scfd.processing_results.result of schema rental-terms@2
--                                      fromCache, inputTruncated, inferences[].priced
--   - a model's answer keys stay, scfd.post_extractions.answer relation.changes among them
--   - scfd.nested_name_rewrites first records each rename: the table and column, the row (a processing result's processor
--     in row_part), the old key's path inside the value and the new name; that is all the rollback restores
--   - only an old name is recorded and renamed, so a rerun finds nothing left to do and keeps the records

DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM information_schema.columns
        WHERE table_schema = 'scfd' AND table_name = 'subject_relations' AND column_name = 'changes') THEN
        ALTER TABLE scfd.subject_relations RENAME COLUMN changes TO updates;
    END IF;

    IF EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = 'scfd.subject_relations'::regclass
            AND conname = 'subject_relations_changes_not_null') THEN
        ALTER TABLE scfd.subject_relations RENAME CONSTRAINT subject_relations_changes_not_null TO subject_relations_updates_not_null;
    END IF;

    IF EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = 'scfd.subject_relations'::regclass
            AND conname = 'ck_subject_relations_changes') THEN
        ALTER TABLE scfd.subject_relations RENAME CONSTRAINT ck_subject_relations_changes TO ck_subject_relations_updates;
    END IF;
END
$$;

CREATE TABLE IF NOT EXISTS scfd.nested_name_rewrites (
    target   varchar(64) NOT NULL,
    row_id   uuid        NOT NULL,
    row_part text        NOT NULL DEFAULT '',
    path     text[]      NOT NULL,
    new_name text        NOT NULL,
    CONSTRAINT pk_nested_name_rewrites PRIMARY KEY (target, row_id, row_part, path)
);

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
results AS (
    SELECT capture_id AS row_id, processor AS row_part, result AS document
    FROM scfd.processing_results
    WHERE result ->> 'schema' = 'rental-terms@2'
),
documents AS (
    SELECT target, row_id, '' AS row_part, parent || ARRAY['extras', 'event', 'language'] AS parent,
        document #> ARRAY['extras', 'event', 'language'] AS holder, 'mixed' AS old_key, 'isMixed' AS new_key
    FROM envelopes
    UNION ALL
    SELECT target, row_id, '', parent || ARRAY['extras', 'event', 'offers', (entry.position - 1)::text], entry.item,
        'negotiable', 'isNegotiable'
    FROM envelopes
    CROSS JOIN LATERAL jsonb_array_elements(
            CASE WHEN jsonb_typeof(document #> ARRAY['extras', 'event', 'offers']) = 'array'
                THEN document #> ARRAY['extras', 'event', 'offers'] END)
        WITH ORDINALITY AS entry(item, position)
    UNION ALL
    SELECT 'processing_results.result', row_id, row_part, ARRAY[]::text[], document, wanted.old_key, wanted.new_key
    FROM results
    CROSS JOIN (VALUES ('fromCache', 'isFromCache'), ('inputTruncated', 'isInputTruncated')) AS wanted(old_key, new_key)
    UNION ALL
    SELECT 'processing_results.result', row_id, row_part, ARRAY['inferences', (entry.position - 1)::text], entry.item,
        'priced', 'isPriced'
    FROM results
    CROSS JOIN LATERAL jsonb_array_elements(
            CASE WHEN jsonb_typeof(document -> 'inferences') = 'array' THEN document -> 'inferences' END)
        WITH ORDINALITY AS entry(item, position)
)
INSERT INTO scfd.nested_name_rewrites (target, row_id, row_part, path, new_name)
SELECT target, row_id, row_part, parent || old_key, new_key
FROM documents
WHERE jsonb_typeof(holder) = 'object' AND holder ? old_key AND NOT holder ? new_key
ON CONFLICT (target, row_id, row_part, path) DO NOTHING;

-- one name at a time, since a document can hold several
DO $$
DECLARE
    item record;
    row_filter text;
BEGIN
    FOR item IN SELECT * FROM scfd.nested_name_rewrites LOOP
        row_filter := CASE item.target WHEN 'posts.base' THEN 'id = $1' WHEN 'link_readings.fields' THEN 'link_id = $1'
            WHEN 'subscription_event.payload' THEN 'event_id = $1' ELSE 'capture_id = $1 AND processor = $4' END;
        EXECUTE format('UPDATE scfd.%1$I SET %2$I = jsonb_set(%2$I #- $2, $3, %2$I #> $2, true) '
            'WHERE %3$s AND %2$I #> $2 IS NOT NULL AND %2$I #> $3 IS NULL',
            split_part(item.target, '.', 1), split_part(item.target, '.', 2), row_filter)
            USING item.row_id, item.path, trim_array(item.path, 1) || item.new_name, item.row_part;
    END LOOP;
END
$$;
