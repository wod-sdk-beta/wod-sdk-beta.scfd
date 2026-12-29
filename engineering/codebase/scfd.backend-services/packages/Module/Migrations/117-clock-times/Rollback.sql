-- Restores 096's function and 023's column. A cutoff no host has set yet takes the server's time, as 023 gave it, or the first
-- post's: a release that ran on after 117 may have collected posts, and queued no image of them.
UPDATE scfd.source_image_policy SET collect_after = LEAST(now(), (SELECT min(first_seen_at) FROM scfd.post_links))
    WHERE collect_after IS NULL;
ALTER TABLE scfd.source_image_policy ALTER COLUMN collect_after SET DEFAULT now(), ALTER COLUMN collect_after SET NOT NULL;

CREATE OR REPLACE FUNCTION scfd.ensure_capture_partitions(months_ahead integer) RETURNS integer
LANGUAGE plpgsql SET lock_timeout = '5s' AS $$
DECLARE
    first_month date := date_trunc('month', now() AT TIME ZONE 'UTC')::date;
    month_start date;
    partition_name text;
    created     integer := 0;
BEGIN
    IF NOT pg_try_advisory_xact_lock(hashtextextended('scfd:capture-partitions', 0)) THEN
        RETURN 0;
    END IF;
    FOR offset_months IN 0..months_ahead LOOP
        month_start := (first_month + make_interval(months => offset_months))::date;
        partition_name := format('captures_y%sm%s', to_char(month_start, 'YYYY'), to_char(month_start, 'MM'));
        IF to_regclass(format('scfd.%I', partition_name)) IS NULL THEN
            BEGIN
                EXECUTE format('CREATE TABLE scfd.%I PARTITION OF scfd.captures FOR VALUES FROM (%L) TO (%L)',
                    partition_name,
                    month_start::timestamp AT TIME ZONE 'UTC',
                    (month_start + interval '1 month')::timestamp AT TIME ZONE 'UTC');
                created := created + 1;
            EXCEPTION
                WHEN check_violation THEN
                    RAISE WARNING 'captures_default already holds captures of %, so the month gets no partition of its own',
                        to_char(month_start, 'YYYY-MM');
                -- The build needs captures for itself, so it gives up before a long read holds every writer back, and
                -- stops: one more try for each month left would hold the writers back that many times over.
                WHEN lock_not_available THEN
                    RAISE WARNING 'captures stayed in use, so the partitions from % on wait for the next call',
                        to_char(month_start, 'YYYY-MM');
                    EXIT;
            END;
        END IF;
    END LOOP;
    RETURN created;
END
$$;
DROP FUNCTION IF EXISTS scfd.ensure_capture_partitions(integer, timestamptz);
