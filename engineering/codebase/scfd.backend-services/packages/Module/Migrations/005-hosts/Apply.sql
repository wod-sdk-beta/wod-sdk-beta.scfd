-- 005-hosts: what every pipeline shares about a web host. Politeness lives here, not in a run.
CREATE TABLE IF NOT EXISTS scfd.host_state (
    host_key             text        NOT NULL,
    -- What the robots.txt of each origin (scheme, host, port) answered.
    robots               jsonb       NOT NULL DEFAULT '{}',
    crawl_delay_s        integer     NULL,
    min_delay_ms         integer     NOT NULL DEFAULT 2000,
    adaptive_delay_ms    integer     NOT NULL DEFAULT 2000,
    next_allowed_at      timestamptz NOT NULL DEFAULT now(),
    retry_after_until    timestamptz NULL,
    consecutive_failures integer     NOT NULL DEFAULT 0,
    paused_until         timestamptz NULL,
    pause_reason         text        NULL,
    pause_challenge_type text        NULL,
    updated_at           timestamptz NOT NULL DEFAULT now(),

    CONSTRAINT pk_host_state PRIMARY KEY (host_key)
);

-- One step can need a different way out from the rest of its host, so each lane fails and recovers alone.
CREATE TABLE IF NOT EXISTS scfd.host_lane (
    host_key             text        NOT NULL,
    lane                 text        NOT NULL,
    consecutive_failures integer     NOT NULL DEFAULT 0,
    last_challenge_type  text        NULL,
    paused_until         timestamptz NULL,
    recovered_at         timestamptz NULL,
    updated_at           timestamptz NOT NULL DEFAULT now(),

    CONSTRAINT pk_host_lane PRIMARY KEY (host_key, lane),
    CONSTRAINT fk_host_lane_host FOREIGN KEY (host_key) REFERENCES scfd.host_state (host_key) ON DELETE CASCADE
);

-- The last public answer of an address with its validators: a 304 is replayed from it after a crash.
CREATE TABLE IF NOT EXISTS scfd.fetch_validators (
    url           text        NOT NULL,
    etag          text        NULL,
    last_modified timestamptz NULL,
    content_type  text        NULL,
    body          bytea       NULL,
    updated_at    timestamptz NOT NULL,

    CONSTRAINT pk_fetch_validators PRIMARY KEY (url)
);
