-- lint-allow: expand-only a rename with no external users: the release that runs it reads only the new names
-- 080-enum-member-names: an enum-typed member and its column share one name, the C# member's: `kind` is `type`,
-- `state` is `status`, `mode` is `mode_type`, `role` is `role_type`, and a native enum type is named after its C# enum
-- (`post_source_robots_policy` is `robots_policy_type`, `post_source_state` is `post_source_status`). Renames the
-- columns of scfd.subscriptions, posts, post_links, runs, host_lane, subject_occurrences, subjects, subject_relations,
-- pipelines, schedules, tenants, post_tags and post_sources, and the two native enum types; constraints and indexes keep their names
-- and follow the column. The rows stand, but a stored document keeps the JSON keys it was written with (the member names
-- on the wire changed too), so a store holding documents resets them. A rerun finds nothing left to do
-- (docs: packages/Module/Migrations/migrations.md § Schema).

DO $$
DECLARE
    item record;
BEGIN
    FOR item IN
        SELECT * FROM (VALUES
            ('subscriptions', 'kind', 'type'),
            ('subscriptions', 'mode', 'mode_type'),
            ('subscriptions', 'backfill', 'backfill_mode_type'),
            ('subscriptions', 'state', 'status'),
            ('posts', 'state', 'status'),
            ('post_links', 'state', 'status'),
            ('post_links', 'role', 'role_type'),
            ('post_tags', 'timeframe', 'timeframe_type'),
            ('runs', 'kind', 'type'),
            ('runs', 'trigger', 'trigger_type'),
            ('runs', 'fetch_outcome', 'fetch_outcome_type'),
            ('runs', 'completion_reason', 'completion_reason_type'),
            ('host_lane', 'last_challenge_kind', 'last_challenge_type'),
            ('subject_occurrences', 'precision', 'precision_level'),
            ('subject_occurrences', 'certainty', 'certainty_type'),
            ('subjects', 'cadence', 'cadence_type'),
            ('subject_relations', 'role', 'role_type'),
            ('pipelines', 'state', 'status'),
            ('pipelines', 'pause_reason', 'pause_reason_type'),
            ('pipelines', 'ai_mode', 'ai_mode_type'),
            ('schedules', 'kind', 'type'),
            ('schedules', 'mode', 'mode_type'),
            ('tenants', 'state', 'status'),
            ('post_sources', 'model_processing', 'model_processing_mode_type'),
            ('post_sources', 'robots_policy', 'robots_policy_type'),
            ('post_sources', 'state', 'status')
        ) AS renamed(table_name, from_name, to_name)
    LOOP
        IF EXISTS (SELECT 1 FROM information_schema.columns
                   WHERE table_schema = 'scfd' AND table_name = item.table_name AND column_name = item.from_name)
           AND NOT EXISTS (SELECT 1 FROM information_schema.columns
                           WHERE table_schema = 'scfd' AND table_name = item.table_name AND column_name = item.to_name) THEN
            EXECUTE format('ALTER TABLE scfd.%I RENAME COLUMN %I TO %I', item.table_name, item.from_name, item.to_name);
        END IF;
    END LOOP;

    FOR item IN
        SELECT * FROM (VALUES
            ('post_source_robots_policy', 'robots_policy_type'),
            ('post_source_state', 'post_source_status')
        ) AS renamed(from_name, to_name)
    LOOP
        IF EXISTS (SELECT 1 FROM pg_type t JOIN pg_namespace n ON n.oid = t.typnamespace
                   WHERE n.nspname = 'scfd' AND t.typname = item.from_name)
           AND NOT EXISTS (SELECT 1 FROM pg_type t JOIN pg_namespace n ON n.oid = t.typnamespace
                           WHERE n.nspname = 'scfd' AND t.typname = item.to_name) THEN
            EXECUTE format('ALTER TYPE scfd.%I RENAME TO %I', item.from_name, item.to_name);
        END IF;
    END LOOP;
END $$;

-- The event spans read the stored dates and the extraction's occurrences by their JSON keys, which carry the member names now.
-- Source-stated intervals take precedence. Pair a separate end only with an unambiguous start.
-- A current validated extraction supplies stated occurrences when the source has no resolved start.
CREATE OR REPLACE FUNCTION scfd.search_event_spans(source_dates jsonb, occurrences jsonb)
RETURNS TABLE (starts date, ends date)
LANGUAGE sql IMMUTABLE PARALLEL SAFE AS $$
    WITH dates AS MATERIALIZED (
        SELECT item->>'roleType' AS role,
            scfd.search_date_boundary(item->>'value', false) AS first_day,
            scfd.search_date_boundary(item->>'value', true) AS last_day,
            scfd.search_date_boundary(item->>'end', true) AS explicit_end
        FROM jsonb_array_elements(CASE WHEN jsonb_typeof(source_dates) = 'array' THEN source_dates ELSE '[]'::jsonb END) item
        WHERE item->>'roleType' IN ('start', 'end') AND coalesce(item->>'certaintyType', 'stated') = 'stated'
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
        WHERE coalesce(item->>'certaintyType', 'stated') = 'stated'
    ) extraction
    WHERE first_day IS NOT NULL AND NOT EXISTS (SELECT 1 FROM source_starts);
$$;
