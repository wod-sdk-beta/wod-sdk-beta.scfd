-- 012-captures: the dated answers of a link, what its newest one read as, and what each processor made of a capture.

-- A capture is never changed and is written only when the content hash changes; its body is cleared when it expires.
-- One partition per month, plus a default one for strays. Partitioned, so no table refers to it by a foreign key.
CREATE TABLE IF NOT EXISTS scfd.captures (
    id                uuid        NOT NULL,
    captured_at       timestamptz NOT NULL,
    content_source_id uuid        NOT NULL,
    link_id           uuid        NULL,
    run_id            uuid        NULL,
    request_url       text        NOT NULL,
    final_url         text        NOT NULL,
    route             text        NULL,
    provider          text        NULL,
    http_status       smallint    NULL,
    outcome           text        NOT NULL DEFAULT 'ok',
    content_type      text        NULL,
    raw_hash          bytea       NOT NULL,
    content_hash      bytea       NOT NULL,
    body_inline       bytea       NULL,
    body_bytes        integer     NOT NULL DEFAULT 0,
    warnings          jsonb       NOT NULL DEFAULT '[]',
    retention_class   text        NOT NULL,
    expires_at        timestamptz NULL,
    scrubbed_at       timestamptz NULL,
    scrub_reason      text        NULL,

    CONSTRAINT pk_captures PRIMARY KEY (captured_at, id),
    CONSTRAINT ck_captures_outcome CHECK (outcome = 'ok'),
    CONSTRAINT ck_captures_hashes CHECK (octet_length(raw_hash) = 32 AND octet_length(content_hash) = 32)
) PARTITION BY RANGE (captured_at);

CREATE TABLE IF NOT EXISTS scfd.captures_default PARTITION OF scfd.captures DEFAULT;

CREATE INDEX IF NOT EXISTS ix_captures_link ON scfd.captures (link_id, captured_at DESC);
-- The scrub reads only the captures that still hold a body.
CREATE INDEX IF NOT EXISTS ix_captures_body_expiry ON scfd.captures (expires_at)
    WHERE scrubbed_at IS NULL AND body_inline IS NOT NULL;

-- Every host may ask for the partitions of the months ahead, at start and daily, by SCFD's clock; one caller at a time
-- does the work. A month whose captures already sit in captures_default stays there, read as before.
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

-- What the newest capture of a link read as, before the post is resolved from all its links. match_key holds what two
-- copies always share: dates, prices, contacts, media types and the digits of the text. Only readings of one key have
-- their words compared, so it must never tell apart two readings ModulePostBroker.ContentSimilarity takes for copies.
CREATE TABLE IF NOT EXISTS scfd.link_readings (
    link_id           uuid        NOT NULL,
    capture_id        uuid        NOT NULL,
    captured_at       timestamptz NOT NULL,
    extractor_version text        NOT NULL,
    locale            text        NULL,
    title             text        NULL,
    body              text        NULL,
    fields            jsonb       NOT NULL DEFAULT '{}',
    tier_map          jsonb       NOT NULL DEFAULT '{}',
    contacts          jsonb       NULL,
    match_key         bytea       NOT NULL GENERATED ALWAYS AS (decode(md5(
        jsonb_path_query_array(fields, '$.dates[*].value')::text || jsonb_path_query_array(fields, '$.prices[*].amount')::text
        || jsonb_path_query_array(fields, '$.contacts[*].value')::text || jsonb_path_query_array(fields, '$.media[*].type')::text
        || btrim(regexp_replace(coalesce(fields->>'title', '') || ' ' || coalesce(fields->>'text', ''), '[^0-9]+', ' ', 'g'))), 'hex')) STORED,
    updated_at        timestamptz NOT NULL,

    CONSTRAINT pk_link_readings PRIMARY KEY (link_id),
    CONSTRAINT fk_link_readings_link FOREIGN KEY (link_id) REFERENCES scfd.post_links (id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS ix_link_readings_match_key ON scfd.link_readings (match_key);

CREATE TABLE IF NOT EXISTS scfd.processing_results (
    capture_id    uuid        NOT NULL,
    processor     text        NOT NULL,
    link_id       uuid        NOT NULL,
    run_id        uuid        NOT NULL,
    result        jsonb       NULL,
    next_ready_at timestamptz NOT NULL,
    processed_at  timestamptz NULL,

    CONSTRAINT pk_processing_results PRIMARY KEY (capture_id, processor),
    CONSTRAINT fk_processing_results_link FOREIGN KEY (link_id) REFERENCES scfd.post_links (id),
    CONSTRAINT fk_processing_results_run FOREIGN KEY (run_id) REFERENCES scfd.runs (id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS ix_processing_results_link ON scfd.processing_results (link_id);
