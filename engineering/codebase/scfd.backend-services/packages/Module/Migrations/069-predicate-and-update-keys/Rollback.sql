-- Restores only what 069 changed: each key scfd.predicate_key_rewrites recorded takes its old name again, at its path in
-- its row, and the table is dropped; posts and post links take last_changed_at back. A key in a document written since
-- 069 stays. A recorded key is skipped when its row is gone or its document no longer holds it. A rerun finds no table
-- and no new column, and changes nothing.

DO $$
DECLARE
    item record;
BEGIN
    IF to_regclass('scfd.predicate_key_rewrites') IS NULL THEN
        RETURN;
    END IF;

    -- one key at a time, since a document can hold several
    FOR item IN
        SELECT split_part(target, '.', 1) AS table_name, split_part(target, '.', 2) AS column_name,
            CASE WHEN target IN ('subject_events.payload', 'subscription_event.payload') THEN 'event_id' ELSE 'id' END AS id_column,
            row_id, path AS old_path, trim_array(path, 1) || new_key::text AS new_path
        FROM scfd.predicate_key_rewrites
    LOOP
        EXECUTE format('UPDATE scfd.%1$I SET %2$I = jsonb_set(%2$I #- $3, $2, %2$I #> $3, true) '
            'WHERE %3$I = $1 AND %2$I #> $3 IS NOT NULL AND %2$I #> $2 IS NULL', item.table_name, item.column_name, item.id_column)
            USING item.row_id, item.old_path, item.new_path;
    END LOOP;
END
$$;

DROP TABLE IF EXISTS scfd.predicate_key_rewrites;

DO $$
DECLARE
    item record;
BEGIN
    FOR item IN SELECT * FROM (VALUES ('posts'), ('post_links')) AS wanted(table_name) LOOP
        IF EXISTS (SELECT 1 FROM information_schema.columns
            WHERE table_schema = 'scfd' AND table_name = item.table_name AND column_name = 'last_updated_at') THEN
            EXECUTE format('ALTER TABLE scfd.%I RENAME COLUMN last_updated_at TO last_changed_at', item.table_name);
        END IF;

        IF EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = ('scfd.' || item.table_name)::regclass
                AND conname = item.table_name || '_last_updated_at_not_null') THEN
            EXECUTE format('ALTER TABLE scfd.%I RENAME CONSTRAINT %I TO %I', item.table_name,
                item.table_name || '_last_updated_at_not_null', item.table_name || '_last_changed_at_not_null');
        END IF;
    END LOOP;
END
$$;
