-- 096-capture-partition-upkeep: every host may ask for the partitions of the months ahead, at start and daily.
-- One caller at a time does the work. A month that cannot get its partition now is named in a warning and left out,
-- so the months after it still get theirs. No row moves: a month in captures_default stays there, read as before.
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
                -- The build needs captures for itself, so it gives up before a long read holds every writer back.
                WHEN lock_not_available THEN
                    RAISE WARNING 'captures stayed in use, so the partition of % waits for the next call',
                        to_char(month_start, 'YYYY-MM');
            END;
        END IF;
    END LOOP;
    RETURN created;
END
$$;
