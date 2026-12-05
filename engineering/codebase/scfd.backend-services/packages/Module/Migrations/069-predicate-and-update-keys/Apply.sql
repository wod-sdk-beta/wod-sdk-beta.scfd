-- lint-allow: expand-only a rename with no external users: the release that runs it reads only the new names
-- 069-predicate-and-update-keys: the contract booleans read as predicates and a post's last change is its last update
-- (decided 2026-12-06; docs: packages/Module/Migrations/migrations.md § Schema).
--
--   - scfd.posts and scfd.post_links take last_updated_at, with the constraint named after it
--   - stored documents take the contracts' new keys and keep every other key and value:
--       scfd.runs.frozen               pipeline.pinned, pipeline.scope.restrictToPath, pipeline.schedules[].enabled,
--                                      pipeline.schedules[].stage.disabled, pipeline.steps.*.enabled, stage.disabled,
--                                      adapter.steps[].optional, postSource.turnedOn, postSource.aiAllowed
--       scfd.pipelines.scope           restrictToPath
--       scfd.pipelines.step_overrides  *.enabled
--       scfd.schedules.stage_options   disabled
--       scfd.subject_events.payload    occurrence.predicted, previous.predicted
--       scfd.subscription_event.payload  lastChangedAtUtc
--   - scfd.predicate_key_rewrites first records each key to rename: the table and column, the row, the old key's path
--     inside the value and the new key, which is all the rollback restores
--   - only a key under its old name is recorded and renamed, so a rerun finds nothing left to do and keeps the records

DO $$
DECLARE
    item record;
BEGIN
    FOR item IN SELECT * FROM (VALUES ('posts'), ('post_links')) AS wanted(table_name) LOOP
        IF EXISTS (SELECT 1 FROM information_schema.columns
            WHERE table_schema = 'scfd' AND table_name = item.table_name AND column_name = 'last_changed_at') THEN
            EXECUTE format('ALTER TABLE scfd.%I RENAME COLUMN last_changed_at TO last_updated_at', item.table_name);
        END IF;

        IF EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = ('scfd.' || item.table_name)::regclass
                AND conname = item.table_name || '_last_changed_at_not_null') THEN
            EXECUTE format('ALTER TABLE scfd.%I RENAME CONSTRAINT %I TO %I', item.table_name,
                item.table_name || '_last_changed_at_not_null', item.table_name || '_last_updated_at_not_null');
        END IF;
    END LOOP;
END
$$;

CREATE TABLE IF NOT EXISTS scfd.predicate_key_rewrites (
    target  varchar(64) NOT NULL,
    row_id  uuid        NOT NULL,
    path    text[]      NOT NULL,
    new_key varchar(32) NOT NULL,
    CONSTRAINT pk_predicate_key_rewrites PRIMARY KEY (target, row_id, path)
);

WITH documents AS (
    SELECT 'runs.frozen' AS target, id AS row_id, ARRAY['pipeline'] AS parent, frozen -> 'pipeline' AS holder,
        'pinned' AS old_key, 'isPinned' AS new_key
    FROM scfd.runs
    UNION ALL
    SELECT 'runs.frozen', id, ARRAY['postSource'], frozen -> 'postSource', 'turnedOn', 'isTurnedOn'
    FROM scfd.runs
    UNION ALL
    SELECT 'runs.frozen', id, ARRAY['pipeline', 'schedules', (entry.position - 1)::text], entry.schedule, 'enabled', 'isEnabled'
    FROM scfd.runs
    CROSS JOIN LATERAL jsonb_array_elements(
            CASE WHEN jsonb_typeof(frozen #> '{pipeline,schedules}') = 'array' THEN frozen #> '{pipeline,schedules}' END)
        WITH ORDINALITY AS entry(schedule, position)
    UNION ALL
    SELECT 'runs.frozen', id, ARRAY['pipeline', 'steps', step.key], step.value, 'enabled', 'isEnabled'
    FROM scfd.runs
    CROSS JOIN LATERAL jsonb_each(
            CASE WHEN jsonb_typeof(frozen #> '{pipeline,steps}') = 'object' THEN frozen #> '{pipeline,steps}' END) AS step
    UNION ALL
    SELECT 'runs.frozen', id, ARRAY['postSource'], frozen -> 'postSource', 'aiAllowed', 'isAiAllowed'
    FROM scfd.runs
    UNION ALL
    SELECT 'runs.frozen', id, ARRAY['pipeline', 'scope'], frozen #> '{pipeline,scope}', 'restrictToPath', 'isRestrictedToPath'
    FROM scfd.runs
    UNION ALL
    SELECT 'runs.frozen', id, ARRAY['pipeline', 'schedules', (entry.position - 1)::text, 'stage'], entry.schedule -> 'stage',
        'disabled', 'isDisabled'
    FROM scfd.runs
    CROSS JOIN LATERAL jsonb_array_elements(
            CASE WHEN jsonb_typeof(frozen #> '{pipeline,schedules}') = 'array' THEN frozen #> '{pipeline,schedules}' END)
        WITH ORDINALITY AS entry(schedule, position)
    UNION ALL
    SELECT 'runs.frozen', id, ARRAY['stage'], frozen -> 'stage', 'disabled', 'isDisabled'
    FROM scfd.runs
    UNION ALL
    SELECT 'runs.frozen', id, ARRAY['adapter', 'steps', (entry.position - 1)::text], entry.step, 'optional', 'isOptional'
    FROM scfd.runs
    CROSS JOIN LATERAL jsonb_array_elements(
            CASE WHEN jsonb_typeof(frozen #> '{adapter,steps}') = 'array' THEN frozen #> '{adapter,steps}' END)
        WITH ORDINALITY AS entry(step, position)
    UNION ALL
    SELECT 'pipelines.scope', id, ARRAY[]::text[], scope, 'restrictToPath', 'isRestrictedToPath'
    FROM scfd.pipelines
    UNION ALL
    SELECT 'schedules.stage_options', id, ARRAY[]::text[], stage_options, 'disabled', 'isDisabled'
    FROM scfd.schedules
    UNION ALL
    SELECT 'pipelines.step_overrides', id, ARRAY[step.key], step.value, 'enabled', 'isEnabled'
    FROM scfd.pipelines
    CROSS JOIN LATERAL jsonb_each(CASE WHEN jsonb_typeof(step_overrides) = 'object' THEN step_overrides END) AS step
    UNION ALL
    SELECT 'subject_events.payload', event_id, ARRAY[side.name], payload -> side.name, 'predicted', 'isPredicted'
    FROM scfd.subject_events
    CROSS JOIN (VALUES ('occurrence'), ('previous')) AS side(name)
    UNION ALL
    SELECT 'subscription_event.payload', event_id, ARRAY[]::text[], payload, 'lastChangedAtUtc', 'lastUpdatedAtUtc'
    FROM scfd.subscription_event
)
INSERT INTO scfd.predicate_key_rewrites (target, row_id, path, new_key)
SELECT target, row_id, parent || old_key, new_key
FROM documents
WHERE jsonb_typeof(holder) = 'object' AND holder ? old_key AND NOT holder ? new_key
ON CONFLICT (target, row_id, path) DO NOTHING;

-- one key at a time, since a document can hold several
DO $$
DECLARE
    item record;
BEGIN
    FOR item IN
        SELECT split_part(target, '.', 1) AS table_name, split_part(target, '.', 2) AS column_name,
            CASE WHEN target IN ('subject_events.payload', 'subscription_event.payload') THEN 'event_id' ELSE 'id' END AS id_column,
            row_id, path AS old_path, trim_array(path, 1) || new_key::text AS new_path
        FROM scfd.predicate_key_rewrites
    LOOP
        EXECUTE format('UPDATE scfd.%1$I SET %2$I = jsonb_set(%2$I #- $2, $3, %2$I #> $2, true) '
            'WHERE %3$I = $1 AND %2$I #> $2 IS NOT NULL AND %2$I #> $3 IS NULL', item.table_name, item.column_name, item.id_column)
            USING item.row_id, item.old_path, item.new_path;
    END LOOP;
END
$$;
