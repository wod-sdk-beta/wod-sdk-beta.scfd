-- lint-allow: expand-only a value move: stored tag flags and tagging evals take the name subjectType, and no code reads entityType
-- 068-subject-type-values: 041 renamed entities to subjects but left the old name entityType in stored tag flags, so the
-- flag counts split into two groups, and in the post-tags eval records, so no answer matches an expected entityType
-- (decided 2026-12-06; docs: packages/Module/Migrations/migrations.md § Schema).
--
--   - scfd.post_tags.flags[].field takes subjectType
--   - in the schema ai, only for the use case post-tags: an expected or scored answer renames its entityType key and its
--     flags[].field values; score fields, severe misses and misses rename the entry entityType and the prefix entityType:
--   - the AI module sits beside SCFD only when the host turns it on; a table or column it lacks is skipped
--   - scfd.subject_type_rewrites first records each value to change: the table and column, the row's key, the path inside
--     the value and the old text, which is all the rollback restores; row_stamp is a tag row's created_at
--   - only old values are recorded and rewritten, so a rerun finds nothing left to do and keeps the records

CREATE TABLE IF NOT EXISTS scfd.subject_type_rewrites (
    target    varchar(64) NOT NULL,
    row_key   text[]      NOT NULL,
    path      text[]      NOT NULL,
    old_value text        NOT NULL,
    row_stamp timestamptz NULL,
    CONSTRAINT pk_subject_type_rewrites PRIMARY KEY (target, row_key, path)
);

INSERT INTO scfd.subject_type_rewrites (target, row_key, path, old_value, row_stamp)
SELECT 'post_tags.flags', ARRAY[tags.post_id::text, encode(tags.content_hash, 'hex')], ARRAY[(entry.position - 1)::text, 'field'],
    'entityType', tags.created_at
FROM scfd.post_tags tags
CROSS JOIN LATERAL jsonb_array_elements(tags.flags) WITH ORDINALITY AS entry(flag, position)
WHERE entry.flag ->> 'field' = 'entityType'
ON CONFLICT (target, row_key, path) DO NOTHING;

UPDATE scfd.post_tags
SET flags = (
    SELECT jsonb_agg(CASE WHEN flag ->> 'field' = 'entityType' THEN jsonb_set(flag, '{field}', '"subjectType"') ELSE flag END
        ORDER BY position)
    FROM jsonb_array_elements(flags) WITH ORDINALITY AS entry(flag, position))
WHERE flags @> '[{"field": "entityType"}]';

DO $$
DECLARE
    item record;
BEGIN
    IF to_regclass('ai.ai_eval_sets') IS NULL OR to_regclass('ai.ai_eval_runs') IS NULL THEN
        RETURN;
    END IF;

    FOR item IN
        SELECT * FROM (VALUES
            ('ai_eval_sets', 'score_fields', 'ARRAY[key::text]', $q$use_case = 'post-tags'$q$),
            ('ai_eval_sets', 'severe_misses', 'ARRAY[key::text]', $q$use_case = 'post-tags'$q$),
            ('ai_eval_items', 'expected', 'ARRAY[id::text]',
                $q$set_key IN (SELECT key FROM ai.ai_eval_sets WHERE use_case = 'post-tags')$q$),
            ('ai_eval_batches', 'score_fields', 'ARRAY[id::text]',
                $q$set_key IN (SELECT key FROM ai.ai_eval_sets WHERE use_case = 'post-tags')$q$),
            ('ai_eval_batches', 'severe_misses', 'ARRAY[id::text]',
                $q$set_key IN (SELECT key FROM ai.ai_eval_sets WHERE use_case = 'post-tags')$q$),
            ('ai_eval_batch_items', 'expected', 'ARRAY[batch_id::text, item_id::text]',
                $q$item_id IN (SELECT i.id FROM ai.ai_eval_items i JOIN ai.ai_eval_sets s ON s.key = i.set_key WHERE s.use_case = 'post-tags')$q$),
            ('ai_eval_scores', 'expected', 'ARRAY[run_id::text, item_id::text]',
                $q$run_id IN (SELECT id FROM ai.ai_eval_runs WHERE use_case = 'post-tags')$q$),
            ('ai_eval_scores', 'answer', 'ARRAY[run_id::text, item_id::text]',
                $q$run_id IN (SELECT id FROM ai.ai_eval_runs WHERE use_case = 'post-tags')$q$),
            ('ai_eval_scores', 'misses', 'ARRAY[run_id::text, item_id::text]',
                $q$run_id IN (SELECT id FROM ai.ai_eval_runs WHERE use_case = 'post-tags')$q$)
        ) AS targets(table_name, column_name, row_key, scope)
    LOOP
        IF NOT EXISTS (SELECT 1 FROM information_schema.columns
            WHERE table_schema = 'ai' AND table_name = item.table_name AND column_name = item.column_name) THEN
            CONTINUE;
        END IF;

        IF item.column_name IN ('expected', 'answer') THEN
            -- a flag's path does not depend on the key's name, so each change records and rewrites on its own
            EXECUTE format($q$
                INSERT INTO scfd.subject_type_rewrites (target, row_key, path, old_value)
                SELECT %1$L, %2$s, ARRAY['flags', (entry.position - 1)::text, 'field'], 'entityType'
                FROM ai.%3$I
                CROSS JOIN LATERAL jsonb_array_elements(CASE WHEN jsonb_typeof(%4$I -> 'flags') = 'array' THEN %4$I -> 'flags' END)
                    WITH ORDINALITY AS entry(flag, position)
                WHERE %5$s AND entry.flag ->> 'field' = 'entityType'
                ON CONFLICT (target, row_key, path) DO NOTHING
                $q$, item.table_name || '.' || item.column_name, item.row_key, item.table_name, item.column_name, item.scope);

            EXECUTE format($q$
                UPDATE ai.%1$I SET %2$I = jsonb_set(%2$I, '{flags}', (
                    SELECT jsonb_agg(CASE WHEN flag ->> 'field' = 'entityType' THEN jsonb_set(flag, '{field}', '"subjectType"') ELSE flag END
                        ORDER BY position)
                    FROM jsonb_array_elements(%2$I -> 'flags') WITH ORDINALITY AS entry(flag, position)))
                WHERE %3$s AND %2$I @> '{"flags": [{"field": "entityType"}]}'
                $q$, item.table_name, item.column_name, item.scope);

            EXECUTE format($q$
                INSERT INTO scfd.subject_type_rewrites (target, row_key, path, old_value)
                SELECT %1$L, %2$s, ARRAY['entityType'], 'entityType'
                FROM ai.%3$I
                WHERE %5$s AND %4$I ? 'entityType' AND NOT %4$I ? 'subjectType'
                ON CONFLICT (target, row_key, path) DO NOTHING
                $q$, item.table_name || '.' || item.column_name, item.row_key, item.table_name, item.column_name, item.scope);

            EXECUTE format($q$
                UPDATE ai.%1$I SET %2$I = (%2$I - 'entityType') || jsonb_build_object('subjectType', %2$I -> 'entityType')
                WHERE %3$s AND %2$I ? 'entityType' AND NOT %2$I ? 'subjectType'
                $q$, item.table_name, item.column_name, item.scope);
        ELSE
            EXECUTE format($q$
                INSERT INTO scfd.subject_type_rewrites (target, row_key, path, old_value)
                SELECT %1$L, %2$s, ARRAY[(entry.position - 1)::text], entry.element
                FROM ai.%3$I
                CROSS JOIN LATERAL unnest(%4$I) WITH ORDINALITY AS entry(element, position)
                WHERE %5$s AND (entry.element = 'entityType' OR starts_with(entry.element, 'entityType:'))
                ON CONFLICT (target, row_key, path) DO NOTHING
                $q$, item.table_name || '.' || item.column_name, item.row_key, item.table_name, item.column_name, item.scope);

            EXECUTE format($q$
                UPDATE ai.%1$I SET %2$I = ARRAY(
                    SELECT CASE WHEN element = 'entityType' OR starts_with(element, 'entityType:')
                        THEN 'subjectType' || substr(element, 11) ELSE element END
                    FROM unnest(%2$I) WITH ORDINALITY AS entry(element, position) ORDER BY position)
                WHERE %3$s AND EXISTS (SELECT 1 FROM unnest(%2$I) AS element
                    WHERE element = 'entityType' OR starts_with(element, 'entityType:'))
                $q$, item.table_name, item.column_name, item.scope);
        END IF;
    END LOOP;
END
$$;
