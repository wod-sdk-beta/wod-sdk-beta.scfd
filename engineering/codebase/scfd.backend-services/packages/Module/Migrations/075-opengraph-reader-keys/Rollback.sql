-- Restores only what 075 changed: each key scfd.opengraph_key_rewrites recorded takes its old name again, at its path in
-- its row, and the table is dropped. A key written since 075 stays. A recorded key is skipped when its row is gone or its
-- document no longer holds it. A rerun finds no table and changes nothing.

DO $$
DECLARE
    item record;
    id_column text;
BEGIN
    IF to_regclass('scfd.opengraph_key_rewrites') IS NULL THEN
        RETURN;
    END IF;

    FOR item IN SELECT * FROM scfd.opengraph_key_rewrites LOOP
        id_column := CASE item.target WHEN 'posts.base' THEN 'id' WHEN 'link_readings.fields' THEN 'link_id' ELSE 'event_id' END;
        EXECUTE format('UPDATE scfd.%1$I SET %2$I = jsonb_set(%2$I #- $3, $2, %2$I #> $3, true) '
            'WHERE %3$I = $1 AND %2$I #> $3 IS NOT NULL AND %2$I #> $2 IS NULL',
            split_part(item.target, '.', 1), split_part(item.target, '.', 2), id_column)
            USING item.row_id, item.path, trim_array(item.path, 1) || item.new_name;
    END LOOP;
END
$$;

DROP TABLE IF EXISTS scfd.opengraph_key_rewrites;
