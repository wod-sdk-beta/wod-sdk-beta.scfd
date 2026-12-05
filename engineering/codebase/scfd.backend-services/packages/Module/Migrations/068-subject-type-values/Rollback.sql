-- Restores only what 068 changed: each value scfd.subject_type_rewrites recorded takes its old text again, at its path in
-- its row, and the table is dropped. Every other value stays, those written since 068 included. A recorded value is
-- skipped when its row is gone, its tag row was written again, or it no longer reads subjectType. A rerun finds no table
-- and changes nothing.

DO $$
DECLARE
    item record;
    table_name text;
    column_name text;
    row_match text;
BEGIN
    IF to_regclass('scfd.subject_type_rewrites') IS NULL THEN
        RETURN;
    END IF;

    -- one value at a time, since a row can hold several
    FOR item IN SELECT target, row_key, path, old_value, row_stamp FROM scfd.subject_type_rewrites LOOP
        table_name := split_part(item.target, '.', 1);
        column_name := split_part(item.target, '.', 2);

        IF table_name = 'post_tags' THEN
            UPDATE scfd.post_tags SET flags = jsonb_set(flags, item.path, to_jsonb(item.old_value), false)
            WHERE post_id = item.row_key[1]::uuid AND content_hash = decode(item.row_key[2], 'hex')
                AND created_at = item.row_stamp AND flags #>> item.path = 'subjectType';
            CONTINUE;
        END IF;

        IF to_regclass(format('ai.%I', table_name)) IS NULL THEN
            CONTINUE;
        END IF;

        row_match := CASE table_name
            WHEN 'ai_eval_sets' THEN 'key::text = $1[1]'
            WHEN 'ai_eval_batch_items' THEN 'batch_id::text = $1[1] AND item_id::text = $1[2]'
            WHEN 'ai_eval_scores' THEN 'run_id::text = $1[1] AND item_id::text = $1[2]'
            ELSE 'id::text = $1[1]' END;

        IF column_name NOT IN ('expected', 'answer') THEN
            EXECUTE format($q$
                UPDATE ai.%1$I SET %2$I[($2[1])::integer + 1] = $3
                WHERE %3$s AND %2$I[($2[1])::integer + 1] = 'subjectType' || substr($3, 11)
                $q$, table_name, column_name, row_match) USING item.row_key, item.path, item.old_value;
        ELSIF cardinality(item.path) = 1 THEN
            EXECUTE format($q$
                UPDATE ai.%1$I SET %2$I = (%2$I - 'subjectType') || jsonb_build_object($3, %2$I -> 'subjectType')
                WHERE %3$s AND %2$I ? 'subjectType' AND NOT %2$I ? $3
                $q$, table_name, column_name, row_match) USING item.row_key, item.path, item.old_value;
        ELSE
            EXECUTE format($q$
                UPDATE ai.%1$I SET %2$I = jsonb_set(%2$I, $2, to_jsonb($3), false)
                WHERE %3$s AND %2$I #>> $2 = 'subjectType'
                $q$, table_name, column_name, row_match) USING item.row_key, item.path, item.old_value;
        END IF;
    END LOOP;
END
$$;

DROP TABLE IF EXISTS scfd.subject_type_rewrites;
