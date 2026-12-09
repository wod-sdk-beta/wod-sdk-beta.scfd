-- Restores the column and enum type names 080 replaced; the rows stand. A rerun finds nothing left to do.
-- The statements run in the reverse order of Apply.sql: the span function first, then the type renames, then the column
-- renames, each list last to first.

-- Restores the span function reading the old JSON keys, as Apply.sql replaced it last.
-- Source-stated intervals take precedence. Pair a separate end only with an unambiguous start.
-- A current validated extraction supplies stated occurrences when the source has no resolved start.
CREATE OR REPLACE FUNCTION scfd.search_event_spans(source_dates jsonb, occurrences jsonb)
RETURNS TABLE (starts date, ends date)
LANGUAGE sql IMMUTABLE PARALLEL SAFE AS $$
    WITH dates AS MATERIALIZED (
        SELECT item->>'role' AS role,
            scfd.search_date_boundary(item->>'value', false) AS first_day,
            scfd.search_date_boundary(item->>'value', true) AS last_day,
            scfd.search_date_boundary(item->>'end', true) AS explicit_end
        FROM jsonb_array_elements(CASE WHEN jsonb_typeof(source_dates) = 'array' THEN source_dates ELSE '[]'::jsonb END) item
        WHERE item->>'role' IN ('start', 'end') AND coalesce(item->>'certainty', 'stated') = 'stated'
    ), source_starts AS MATERIALIZED (
        SELECT * FROM dates WHERE role = 'start' AND first_day IS NOT NULL
    ), paired_end AS (
        SELECT max(last_day) AS last_day FROM dates
        WHERE role = 'end' AND last_day IS NOT NULL
        HAVING count(*) = 1 AND (SELECT count(*) FROM source_starts) = 1
    )
    SELECT first_day,
        coalesce(CASE WHEN explicit_end >= first_day THEN explicit_end END,
                 (SELECT last_day FROM paired_end WHERE last_day >= first_day), last_day)
    FROM source_starts
    UNION ALL
    SELECT first_day, coalesce(CASE WHEN explicit_end >= first_day THEN explicit_end END, last_day)
    FROM (
        SELECT scfd.search_date_boundary(item->>'starts', false) AS first_day,
            scfd.search_date_boundary(item->>'starts', true) AS last_day,
            scfd.search_date_boundary(item->>'ends', true) AS explicit_end
        FROM jsonb_array_elements(CASE WHEN jsonb_typeof(occurrences) = 'array' THEN occurrences ELSE '[]'::jsonb END) item
        WHERE coalesce(item->>'certainty', 'stated') = 'stated'
    ) extraction
    WHERE first_day IS NOT NULL AND NOT EXISTS (SELECT 1 FROM source_starts);
$$;

DO $$
DECLARE
    item record;
BEGIN
    FOR item IN
        SELECT * FROM (VALUES
            ('post_source_status', 'post_source_state'),
            ('robots_policy_type', 'post_source_robots_policy')
        ) AS renamed(from_name, to_name)
    LOOP
        IF EXISTS (SELECT 1 FROM pg_type t JOIN pg_namespace n ON n.oid = t.typnamespace
                   WHERE n.nspname = 'scfd' AND t.typname = item.from_name)
           AND NOT EXISTS (SELECT 1 FROM pg_type t JOIN pg_namespace n ON n.oid = t.typnamespace
                           WHERE n.nspname = 'scfd' AND t.typname = item.to_name) THEN
            EXECUTE format('ALTER TYPE scfd.%I RENAME TO %I', item.from_name, item.to_name);
        END IF;
    END LOOP;

    FOR item IN
        SELECT * FROM (VALUES
            ('post_sources', 'status', 'state'),
            ('post_sources', 'robots_policy_type', 'robots_policy'),
            ('post_sources', 'model_processing_mode_type', 'model_processing'),
            ('tenants', 'status', 'state'),
            ('schedules', 'mode_type', 'mode'),
            ('schedules', 'type', 'kind'),
            ('pipelines', 'ai_mode_type', 'ai_mode'),
            ('pipelines', 'pause_reason_type', 'pause_reason'),
            ('pipelines', 'status', 'state'),
            ('subject_relations', 'role_type', 'role'),
            ('subjects', 'cadence_type', 'cadence'),
            ('subject_occurrences', 'certainty_type', 'certainty'),
            ('subject_occurrences', 'precision_level', 'precision'),
            ('host_lane', 'last_challenge_type', 'last_challenge_kind'),
            ('runs', 'completion_reason_type', 'completion_reason'),
            ('runs', 'fetch_outcome_type', 'fetch_outcome'),
            ('runs', 'trigger_type', 'trigger'),
            ('runs', 'type', 'kind'),
            ('post_tags', 'timeframe_type', 'timeframe'),
            ('post_links', 'role_type', 'role'),
            ('post_links', 'status', 'state'),
            ('posts', 'status', 'state'),
            ('subscriptions', 'status', 'state'),
            ('subscriptions', 'backfill_mode_type', 'backfill'),
            ('subscriptions', 'mode_type', 'mode'),
            ('subscriptions', 'type', 'kind')
        ) AS renamed(table_name, from_name, to_name)
    LOOP
        IF EXISTS (SELECT 1 FROM information_schema.columns
                   WHERE table_schema = 'scfd' AND table_name = item.table_name AND column_name = item.from_name)
           AND NOT EXISTS (SELECT 1 FROM information_schema.columns
                           WHERE table_schema = 'scfd' AND table_name = item.table_name AND column_name = item.to_name) THEN
            EXECUTE format('ALTER TABLE scfd.%I RENAME COLUMN %I TO %I', item.table_name, item.from_name, item.to_name);
        END IF;
    END LOOP;
END $$;
