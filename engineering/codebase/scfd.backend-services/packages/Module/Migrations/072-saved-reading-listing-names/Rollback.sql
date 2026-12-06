-- Restores only what 072 changed: each name scfd.copied_listing_rewrites recorded takes its old form again, at its path
-- in its result, and the table is dropped. A name written since 072 stays. A recorded name is skipped when its result is
-- gone or no longer holds it. A rerun finds no table and changes nothing.

DO $$
DECLARE
    item record;
BEGIN
    IF to_regclass('scfd.copied_listing_rewrites') IS NULL THEN
        RETURN;
    END IF;

    FOR item IN SELECT * FROM scfd.copied_listing_rewrites LOOP
        IF item.old_name IS NULL THEN
            UPDATE scfd.processing_results
            SET result = jsonb_set(result #- (trim_array(item.path, 1) || item.new_name), item.path,
                result #> (trim_array(item.path, 1) || item.new_name), true)
            WHERE capture_id = item.capture_id AND processor = item.processor
                AND result #> (trim_array(item.path, 1) || item.new_name) IS NOT NULL AND result #> item.path IS NULL;
        ELSE
            UPDATE scfd.processing_results SET result = jsonb_set(result, item.path, to_jsonb(item.old_name), false)
            WHERE capture_id = item.capture_id AND processor = item.processor AND result #>> item.path = item.new_name;
        END IF;
    END LOOP;
END
$$;

DROP TABLE IF EXISTS scfd.copied_listing_rewrites;
