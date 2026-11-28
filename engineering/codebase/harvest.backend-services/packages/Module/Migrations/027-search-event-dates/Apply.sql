-- Partial dates cover their stated calendar precision. ISO timestamps retain their original calendar day.
CREATE OR REPLACE FUNCTION harvest_search_date_boundary(value text, upper_bound boolean) RETURNS date
LANGUAGE sql IMMUTABLE PARALLEL SAFE AS $$
    WITH candidate AS (
        SELECT btrim(value) AS original
    ), normalized AS (
        SELECT length(original) AS precision_length, CASE
            WHEN original ~ '^[0-9]{4}$' THEN original || '-01-01'
            WHEN original ~ '^[0-9]{4}-[0-9]{2}$' THEN original || '-01'
            WHEN original ~ '^[0-9]{4}-[0-9]{2}-[0-9]{2}($|[T ][0-9]{2}:[0-9]{2})' THEN left(original, 10)
        END AS iso
        FROM candidate
    ), valid AS (
        SELECT precision_length, CASE WHEN pg_input_is_valid(iso, 'date') THEN iso::date END AS first_day
        FROM normalized
    )
    SELECT CASE
        WHEN upper_bound AND precision_length = 4 THEN (first_day + interval '1 year' - interval '1 day')::date
        WHEN upper_bound AND precision_length = 7 THEN (first_day + interval '1 month' - interval '1 day')::date
        ELSE first_day
    END
    FROM valid;
$$;

-- Source-stated intervals take precedence. Pair a separate end only with an unambiguous start.
-- A current validated extraction supplies stated occurrences when the source has no resolved start.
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
