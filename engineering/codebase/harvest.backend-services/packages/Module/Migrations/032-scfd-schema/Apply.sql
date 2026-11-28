-- lint-allow: expand-only a schema move renames every SCFD table at once; the release that runs it reads scfd.* only
-- 032-scfd-schema: SCFD's tables, capture partitions, identity sequences and functions move from public.harvest_* into
-- the Postgres schema scfd with plain names (scfd.subscriptions, scfd.posts). SCFD can be embedded in a product's database
-- and REMI shares SCFD's Postgres, so a schema keeps SCFD apart there instead of a name prefix (decision 2026-11-28; docs:
-- packages/Module/Migrations/migrations.md § Schema).
--
--   - ALTER … SET SCHEMA carries each table's indexes, constraints and owned sequences; constraint and index names keep
--     their harvest_ prefix (pk_harvest_*, ix_harvest_*, ck_harvest_*)
--   - the migrator's own history (harvest_migration_history, harvest_migration_history_events) stays in public: the
--     migrator reads it before it runs this file
--   - every step is guarded by where the object sits now, so a rerun after an interrupted run finishes the rest
--   - the two functions whose bodies name another object by name are redefined over the scfd names; the search
--     functions written with a RETURN body hold their references by oid and move as they are

CREATE SCHEMA IF NOT EXISTS scfd;

-- Tables: move, then drop the prefix, so the name never meets a product's own table in public.
DO $$
DECLARE
    old_name text;
BEGIN
    FOREACH old_name IN ARRAY ARRAY[
        'harvest_tenants', 'harvest_api_keys', 'harvest_containers', 'harvest_retention_policies', 'harvest_check_policies',
        'harvest_host_policies', 'harvest_sources', 'harvest_source_scopes', 'harvest_pipelines', 'harvest_schedules',
        'harvest_runs', 'harvest_work_item', 'harvest_host_state', 'harvest_host_lane', 'harvest_usage', 'harvest_enumerations',
        'harvest_captures', 'harvest_posts', 'harvest_post_texts', 'harvest_post_links', 'harvest_link_schedule',
        'harvest_link_readings', 'harvest_link_events', 'harvest_link_check_log', 'harvest_subscriptions',
        'harvest_subscription_event', 'harvest_fetch_validators', 'harvest_post_merges', 'harvest_post_keep_apart',
        'harvest_source_groups', 'harvest_post_revisions', 'harvest_source_assets', 'harvest_discoveries',
        'harvest_discovery_scopes', 'harvest_catalog_pages', 'harvest_processing_results', 'harvest_step_attempts',
        'harvest_taxonomy_nodes', 'harvest_post_tags', 'harvest_post_work', 'harvest_post_extractions', 'harvest_entities',
        'harvest_entity_occurrences', 'harvest_entity_relations', 'harvest_entity_keep_apart', 'harvest_entity_flags',
        'harvest_entity_events', 'harvest_processing_runs', 'harvest_subscription_selectors', 'harvest_catalog_sources',
        'harvest_post_duplicates', 'harvest_source_image_policy', 'harvest_post_embeddings', 'harvest_search_snapshots',
        'harvest_search_matches']
    LOOP
        IF to_regclass(format('public.%I', old_name)) IS NOT NULL THEN
            EXECUTE format('ALTER TABLE public.%I SET SCHEMA scfd', old_name);
        END IF;
        IF to_regclass(format('scfd.%I', old_name)) IS NOT NULL THEN
            EXECUTE format('ALTER TABLE scfd.%I RENAME TO %I', old_name, substr(old_name, 9));
        END IF;
    END LOOP;
END
$$;

-- Capture partitions: the default and every month the maintenance job made, wherever a rerun left them.
DO $$
DECLARE
    child record;
BEGIN
    FOR child IN
        SELECT n.nspname AS schema_name, c.relname AS old_name
        FROM pg_inherits i
        JOIN pg_class c ON c.oid = i.inhrelid
        JOIN pg_namespace n ON n.oid = c.relnamespace
        WHERE i.inhparent = 'scfd.captures'::regclass AND c.relname LIKE 'harvest\_captures\_%'
    LOOP
        IF child.schema_name <> 'scfd' THEN
            EXECUTE format('ALTER TABLE %I.%I SET SCHEMA scfd', child.schema_name, child.old_name);
        END IF;
        EXECUTE format('ALTER TABLE scfd.%I RENAME TO %I', child.old_name, substr(child.old_name, 9));
    END LOOP;
END
$$;

-- Identity sequences moved with their tables; only their names change.
ALTER SEQUENCE IF EXISTS scfd.harvest_subscription_event_id_seq RENAME TO subscription_event_id_seq;
ALTER SEQUENCE IF EXISTS scfd.harvest_entity_events_id_seq RENAME TO entity_events_id_seq;

-- Functions: move, then drop the prefix.
DO $$
DECLARE
    signature text;
BEGIN
    FOREACH signature IN ARRAY ARRAY[
        'harvest_ensure_capture_partitions(integer)', 'harvest_search_metadata(jsonb)', 'harvest_search_text(jsonb, text)',
        'harvest_search_terms(jsonb)', 'harvest_search_date_boundary(text, boolean)', 'harvest_search_event_spans(jsonb, jsonb)']
    LOOP
        IF to_regprocedure('public.' || signature) IS NOT NULL THEN
            EXECUTE format('ALTER FUNCTION public.%s SET SCHEMA scfd', signature);
        END IF;
        IF to_regprocedure('scfd.' || signature) IS NOT NULL THEN
            EXECUTE format('ALTER FUNCTION scfd.%s RENAME TO %I', signature, substr(split_part(signature, '(', 1), 9));
        END IF;
    END LOOP;
END
$$;

-- Creates the monthly partitions from the current UTC month through `months_ahead` months on; idempotent, so the
-- maintenance job reruns it. A month whose rows already sit in the default partition must be moved out first.
CREATE OR REPLACE FUNCTION scfd.ensure_capture_partitions(months_ahead integer) RETURNS integer
LANGUAGE plpgsql AS $$
DECLARE
    first_month date := date_trunc('month', now() AT TIME ZONE 'UTC')::date;
    month_start date;
    partition_name text;
    created     integer := 0;
BEGIN
    FOR offset_months IN 0..months_ahead LOOP
        month_start := (first_month + make_interval(months => offset_months))::date;
        partition_name := format('captures_y%sm%s', to_char(month_start, 'YYYY'), to_char(month_start, 'MM'));
        IF to_regclass(format('scfd.%I', partition_name)) IS NULL THEN
            EXECUTE format('CREATE TABLE scfd.%I PARTITION OF scfd.captures FOR VALUES FROM (%L) TO (%L)',
                partition_name,
                month_start::timestamp AT TIME ZONE 'UTC',
                (month_start + interval '1 month')::timestamp AT TIME ZONE 'UTC');
            created := created + 1;
        END IF;
    END LOOP;
    RETURN created;
END
$$;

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
