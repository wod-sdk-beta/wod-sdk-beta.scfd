-- Restores only what 070 changed: each name scfd.stored_name_rewrites recorded takes its old form again, at its path
-- in its row, and the table is dropped; post_revisions takes its changed column back. A name written since 070 stays. A
-- recorded name is skipped when its row is gone or its document no longer holds it. A rerun finds no table and no new
-- column, and changes nothing. The type CHECK takes the old values again; while an event written since 070 holds a new
-- one, it is left unvalidated.

DO $$
DECLARE
    item record;
    id_column text;
BEGIN
    IF to_regclass('scfd.stored_name_rewrites') IS NULL THEN
        RETURN;
    END IF;

    FOR item IN SELECT * FROM scfd.stored_name_rewrites WHERE target <> 'subject_events.type' LOOP
        id_column := CASE WHEN item.target IN ('posts.base', 'runs.frozen', 'work_item.plan_ref') THEN 'id'
            WHEN item.target = 'link_readings.fields' THEN 'link_id' ELSE 'event_id' END;
        IF item.old_name IS NULL THEN
            EXECUTE format('UPDATE scfd.%1$I SET %2$I = jsonb_set(%2$I #- $3, $2, %2$I #> $3, true) '
                'WHERE %3$I = $1 AND %2$I #> $3 IS NOT NULL AND %2$I #> $2 IS NULL',
                split_part(item.target, '.', 1), split_part(item.target, '.', 2), id_column)
                USING item.row_id, item.path, trim_array(item.path, 1) || item.new_name;
        ELSE
            EXECUTE format('UPDATE scfd.%1$I SET %2$I = jsonb_set(%2$I, $2, to_jsonb($3), false) '
                'WHERE %3$I = $1 AND %2$I #>> $2 = $4',
                split_part(item.target, '.', 1), split_part(item.target, '.', 2), id_column)
                USING item.row_id, item.path, item.old_name, item.new_name;
        END IF;
    END LOOP;

    ALTER TABLE scfd.subject_events DROP CONSTRAINT IF EXISTS ck_subject_events_type;
    UPDATE scfd.subject_events AS event SET type = record.old_name
    FROM scfd.stored_name_rewrites AS record
    WHERE record.target = 'subject_events.type' AND event.event_id = record.row_id AND event.type = record.new_name;
    ALTER TABLE scfd.subject_events ADD CONSTRAINT ck_subject_events_type CHECK (type IN ('subject.created', 'subject.changed', 'subject.merged',
        'subject.split', 'occurrence.added', 'occurrence.changed', 'occurrence.confirmed', 'occurrence.predicted', 'occurrence.removed')) NOT VALID;
    IF NOT EXISTS (SELECT 1 FROM scfd.subject_events WHERE type IN ('subject.updated', 'occurrence.updated')) THEN
        ALTER TABLE scfd.subject_events VALIDATE CONSTRAINT ck_subject_events_type;
    END IF;
END
$$;

DROP TABLE IF EXISTS scfd.stored_name_rewrites;

DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM information_schema.columns
        WHERE table_schema = 'scfd' AND table_name = 'post_revisions' AND column_name = 'updated_fields') THEN
        ALTER TABLE scfd.post_revisions RENAME COLUMN updated_fields TO changed;
    END IF;

    IF EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = 'scfd.post_revisions'::regclass
            AND conname = 'post_revisions_updated_fields_not_null') THEN
        ALTER TABLE scfd.post_revisions RENAME CONSTRAINT post_revisions_updated_fields_not_null TO post_revisions_changed_not_null;
    END IF;
END
$$;
