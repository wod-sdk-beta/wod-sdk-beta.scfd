-- Puts SCFD back in public under the harvest_ names. Each object takes its old name inside scfd first, so it never meets
-- a product's own table in public; the schema goes only when nothing else lives in it.

-- Functions: take the old name, move back, then restore the bodies that name another object by name.
DO $$
DECLARE
    signature text;
BEGIN
    FOREACH signature IN ARRAY ARRAY[
        'ensure_capture_partitions(integer)', 'search_metadata(jsonb)', 'search_text(jsonb, text)', 'search_terms(jsonb)',
        'search_date_boundary(text, boolean)', 'search_event_spans(jsonb, jsonb)']
    LOOP
        IF to_regprocedure('scfd.' || signature) IS NOT NULL THEN
            EXECUTE format('ALTER FUNCTION scfd.%s RENAME TO %I', signature, 'harvest_' || split_part(signature, '(', 1));
        END IF;
        IF to_regprocedure('scfd.harvest_' || signature) IS NOT NULL THEN
            EXECUTE format('ALTER FUNCTION scfd.harvest_%s SET SCHEMA public', signature);
        END IF;
    END LOOP;
END
$$;

CREATE OR REPLACE FUNCTION harvest_ensure_capture_partitions(months_ahead integer) RETURNS integer
LANGUAGE plpgsql AS $$
DECLARE
    first_month date := date_trunc('month', now() AT TIME ZONE 'UTC')::date;
    month_start date;
    partition_name text;
    created     integer := 0;
BEGIN
    FOR offset_months IN 0..months_ahead LOOP
        month_start := (first_month + make_interval(months => offset_months))::date;
        partition_name := format('harvest_captures_y%sm%s', to_char(month_start, 'YYYY'), to_char(month_start, 'MM'));
        IF to_regclass(partition_name) IS NULL THEN
            EXECUTE format('CREATE TABLE %I PARTITION OF harvest_captures FOR VALUES FROM (%L) TO (%L)',
                partition_name,
                month_start::timestamp AT TIME ZONE 'UTC',
                (month_start + interval '1 month')::timestamp AT TIME ZONE 'UTC');
            created := created + 1;
        END IF;
    END LOOP;
    RETURN created;
END
$$;

CREATE OR REPLACE FUNCTION harvest_search_event_spans(source_dates jsonb, occurrences jsonb)
RETURNS TABLE (starts date, ends date)
LANGUAGE sql IMMUTABLE PARALLEL SAFE AS $$
    WITH dates AS MATERIALIZED (
        SELECT item->>'role' AS role,
            harvest_search_date_boundary(item->>'value', false) AS first_day,
            harvest_search_date_boundary(item->>'value', true) AS last_day,
            harvest_search_date_boundary(item->>'end', true) AS explicit_end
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
        SELECT harvest_search_date_boundary(item->>'starts', false) AS first_day,
            harvest_search_date_boundary(item->>'starts', true) AS last_day,
            harvest_search_date_boundary(item->>'ends', true) AS explicit_end
        FROM jsonb_array_elements(CASE WHEN jsonb_typeof(occurrences) = 'array' THEN occurrences ELSE '[]'::jsonb END) item
        WHERE coalesce(item->>'certainty', 'stated') = 'stated'
    ) extraction
    WHERE first_day IS NOT NULL AND NOT EXISTS (SELECT 1 FROM source_starts);
$$;

-- Identity sequences take their old names; they move back with their tables.
ALTER SEQUENCE IF EXISTS scfd.subscription_event_id_seq RENAME TO harvest_subscription_event_id_seq;
ALTER SEQUENCE IF EXISTS scfd.entity_events_id_seq RENAME TO harvest_entity_events_id_seq;

-- Capture partitions, the months made since 032 included.
DO $$
DECLARE
    child record;
BEGIN
    IF to_regclass('scfd.captures') IS NULL THEN
        RETURN;
    END IF;
    FOR child IN
        SELECT c.relname AS new_name
        FROM pg_inherits i
        JOIN pg_class c ON c.oid = i.inhrelid
        JOIN pg_namespace n ON n.oid = c.relnamespace
        WHERE i.inhparent = 'scfd.captures'::regclass AND n.nspname = 'scfd' AND c.relname LIKE 'captures\_%'
    LOOP
        EXECUTE format('ALTER TABLE scfd.%I RENAME TO %I', child.new_name, 'harvest_' || child.new_name);
        EXECUTE format('ALTER TABLE scfd.%I SET SCHEMA public', 'harvest_' || child.new_name);
    END LOOP;
END
$$;

-- Tables, wherever a rerun left them.
DO $$
DECLARE
    new_name text;
BEGIN
    FOREACH new_name IN ARRAY ARRAY[
        'tenants', 'api_keys', 'containers', 'retention_policies', 'check_policies', 'host_policies', 'sources',
        'source_scopes', 'pipelines', 'schedules', 'runs', 'work_item', 'host_state', 'host_lane', 'usage', 'enumerations',
        'captures', 'posts', 'post_texts', 'post_links', 'link_schedule', 'link_readings', 'link_events', 'link_check_log',
        'subscriptions', 'subscription_event', 'fetch_validators', 'post_merges', 'post_keep_apart', 'source_groups',
        'post_revisions', 'source_assets', 'discoveries', 'discovery_scopes', 'catalog_pages', 'processing_results',
        'step_attempts', 'taxonomy_nodes', 'post_tags', 'post_work', 'post_extractions', 'entities', 'entity_occurrences',
        'entity_relations', 'entity_keep_apart', 'entity_flags', 'entity_events', 'processing_runs', 'subscription_selectors',
        'catalog_sources', 'post_duplicates', 'source_image_policy', 'post_embeddings', 'search_snapshots', 'search_matches']
    LOOP
        IF to_regclass(format('scfd.%I', new_name)) IS NOT NULL THEN
            EXECUTE format('ALTER TABLE scfd.%I RENAME TO %I', new_name, 'harvest_' || new_name);
        END IF;
        IF to_regclass(format('scfd.%I', 'harvest_' || new_name)) IS NOT NULL THEN
            EXECUTE format('ALTER TABLE scfd.%I SET SCHEMA public', 'harvest_' || new_name);
        END IF;
    END LOOP;
END
$$;

DO $$
BEGIN
    IF to_regnamespace('scfd') IS NOT NULL
       AND NOT EXISTS (SELECT 1 FROM pg_class WHERE relnamespace = to_regnamespace('scfd'))
       AND NOT EXISTS (SELECT 1 FROM pg_proc WHERE pronamespace = to_regnamespace('scfd'))
       AND NOT EXISTS (SELECT 1 FROM pg_type WHERE typnamespace = to_regnamespace('scfd')) THEN
        DROP SCHEMA scfd;
    END IF;
END
$$;
