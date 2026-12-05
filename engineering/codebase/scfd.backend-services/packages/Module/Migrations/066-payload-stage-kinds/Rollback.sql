-- Restores only what 066 changed: each value scfd.stage_kind_rewrites recorded takes its old name again, at its path in
-- its event's payload, and the table is dropped. Every other value stays, those of events written since 066 included. A
-- recorded event that is gone is skipped. A rerun finds no table and changes nothing.

DO $$
DECLARE
    item record;
BEGIN
    IF to_regclass('scfd.stage_kind_rewrites') IS NULL THEN
        RETURN;
    END IF;

    -- one value at a time, since an event can hold several
    FOR item IN SELECT event_id, path, old_value FROM scfd.stage_kind_rewrites LOOP
        UPDATE scfd.subscription_event
        SET payload = jsonb_set(payload, item.path, to_jsonb(item.old_value::text), false)
        WHERE event_id = item.event_id;
    END LOOP;
END
$$;

DROP TABLE IF EXISTS scfd.stage_kind_rewrites;
