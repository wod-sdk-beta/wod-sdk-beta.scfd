-- 117-clock-times: SCFD's clock, not the server's, names the months scfd.captures has partitions for and the time a new
-- store collects images from (docs: packages/Module/Migrations/migrations.md § Schema).
CREATE OR REPLACE FUNCTION scfd.ensure_capture_partitions(months_ahead integer, at_time timestamptz) RETURNS integer
LANGUAGE plpgsql SET lock_timeout = '5s' AS $$
DECLARE
    first_month date := date_trunc('month', at_time AT TIME ZONE 'UTC')::date;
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

-- A release before this one passes no time, and it may still run while this one is deployed.
CREATE OR REPLACE FUNCTION scfd.ensure_capture_partitions(months_ahead integer) RETURNS integer
LANGUAGE sql AS $$ SELECT scfd.ensure_capture_partitions(months_ahead, now()) $$;

ALTER TABLE scfd.source_image_policy ALTER COLUMN collect_after DROP DEFAULT, ALTER COLUMN collect_after DROP NOT NULL;
-- 023 stamped the server's time. A store without a link has collected nothing yet, so its first host sets the time again.
UPDATE scfd.source_image_policy SET collect_after = NULL WHERE NOT EXISTS (SELECT 1 FROM scfd.post_links);
