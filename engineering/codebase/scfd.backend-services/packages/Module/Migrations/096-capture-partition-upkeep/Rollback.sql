-- Restores the function 032 made: one caller, and a month captures_default already holds fails the call.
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
