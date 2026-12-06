-- Restores only what 071 changed: each key scfd.nested_name_rewrites recorded takes its old name again, at its path in
-- its row, and the table is dropped; subject_relations takes its changes column and constraint names back. A key written
-- since 071 stays. A recorded key is skipped when its row is gone or its document no longer holds it. A rerun finds no
-- table and no new column, and changes nothing.

DO $$
DECLARE
    item record;
    row_filter text;
BEGIN
    IF to_regclass('scfd.nested_name_rewrites') IS NULL THEN
        RETURN;
    END IF;

    FOR item IN SELECT * FROM scfd.nested_name_rewrites LOOP
        row_filter := CASE item.target WHEN 'posts.base' THEN 'id = $1' WHEN 'link_readings.fields' THEN 'link_id = $1'
            WHEN 'subscription_event.payload' THEN 'event_id = $1' ELSE 'capture_id = $1 AND processor = $4' END;
        EXECUTE format('UPDATE scfd.%1$I SET %2$I = jsonb_set(%2$I #- $3, $2, %2$I #> $3, true) '
            'WHERE %3$s AND %2$I #> $3 IS NOT NULL AND %2$I #> $2 IS NULL',
            split_part(item.target, '.', 1), split_part(item.target, '.', 2), row_filter)
            USING item.row_id, item.path, trim_array(item.path, 1) || item.new_name, item.row_part;
    END LOOP;
END
$$;

DROP TABLE IF EXISTS scfd.nested_name_rewrites;

DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM information_schema.columns
        WHERE table_schema = 'scfd' AND table_name = 'subject_relations' AND column_name = 'updates') THEN
        ALTER TABLE scfd.subject_relations RENAME COLUMN updates TO changes;
    END IF;

    IF EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = 'scfd.subject_relations'::regclass
            AND conname = 'subject_relations_updates_not_null') THEN
        ALTER TABLE scfd.subject_relations RENAME CONSTRAINT subject_relations_updates_not_null TO subject_relations_changes_not_null;
    END IF;

    IF EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = 'scfd.subject_relations'::regclass
            AND conname = 'ck_subject_relations_updates') THEN
        ALTER TABLE scfd.subject_relations RENAME CONSTRAINT ck_subject_relations_updates TO ck_subject_relations_changes;
    END IF;
END
$$;
