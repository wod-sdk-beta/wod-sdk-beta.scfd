-- 003-content-sources: where posts come from, SCFD's settings for each source, its categories and its catalog switch.
DO $$
BEGIN
    IF to_regtype('scfd.platform_instance_type') IS NULL THEN
        CREATE TYPE scfd.platform_instance_type AS ENUM (
            'other', 'telegram', 'instagram', 'x', 'facebook', 'whats_app', 'you_tube', 'threads', 'tik_tok');
    END IF;
    IF to_regtype('scfd.content_source_read_method') IS NULL THEN
        CREATE TYPE scfd.content_source_read_method AS ENUM ('page', 'sitemap', 'feed', 'api');
    END IF;
    IF to_regtype('scfd.content_source_status') IS NULL THEN
        CREATE TYPE scfd.content_source_status AS ENUM (
            'active', 'unavailable', 'preview_unavailable', 'quota_exhausted', 'retired');
    END IF;
    IF to_regtype('scfd.robots_policy_type') IS NULL THEN
        CREATE TYPE scfd.robots_policy_type AS ENUM ('obey', 'ignore');
    END IF;
END
$$;

-- How long what a platform gave may be kept. A capture takes raw_ttl as its expiry when it is written; the other limits
-- are recorded only, and nothing applies them yet.
CREATE TABLE IF NOT EXISTS scfd.retention_policies (
    key                text     NOT NULL,
    description        text     NOT NULL,
    is_mandatory       boolean  NOT NULL DEFAULT false,
    raw_ttl            interval NULL,
    reading_ttl        interval NULL,
    media_ttl          interval NULL,
    metric_ttl         interval NULL,
    refresh_every      interval NULL,
    delete_request_sla interval NULL,

    CONSTRAINT pk_retention_policies PRIMARY KEY (key)
);

INSERT INTO scfd.retention_policies AS stored
    (key, raw_ttl, reading_ttl, media_ttl, metric_ttl, refresh_every, is_mandatory, delete_request_sla, description) VALUES
    ('standard', '60 days', NULL,      '90 days', '400 days', NULL,      false, NULL,     'web, listings, feeds: raw bodies 60 days after capture; media originals 90 days after gone'),
    ('telegram', '60 days', NULL,      '90 days', '400 days', NULL,      false, NULL,     'public Telegram, any route: as standard'),
    ('youtube',  '0',       '30 days', '0',       '30 days',  '30 days', true,  '7 days', 'YouTube Data API: no raw body, refresh or delete within 30 days'),
    ('meta',     '30 days', '30 days', '30 days', '30 days',  '30 days', false, '7 days', 'Meta API and providers on Instagram and Facebook: refreshed while subscribed'),
    ('x',        '60 days', NULL,      NULL,      NULL,       '1 day',   true,  '1 day',  'X API: compliance events applied daily'),
    ('intake',   '60 days', NULL,      '90 days', NULL,       NULL,      false, '7 days', 'consented submissions: until withdrawal, raw bodies 60 days after capture')
ON CONFLICT (key) DO UPDATE SET raw_ttl = EXCLUDED.raw_ttl, reading_ttl = EXCLUDED.reading_ttl, media_ttl = EXCLUDED.media_ttl,
    metric_ttl = EXCLUDED.metric_ttl, refresh_every = EXCLUDED.refresh_every, is_mandatory = EXCLUDED.is_mandatory,
    delete_request_sla = EXCLUDED.delete_request_sla, description = EXCLUDED.description
WHERE stored IS DISTINCT FROM EXCLUDED;

-- How a link ought to be checked for disappearance: the methods in order, and the cadence. Recorded only: no check reads it yet.
CREATE TABLE IF NOT EXISTS scfd.check_policies (
    id          uuid   NOT NULL,
    key         text   NOT NULL,
    description text   NOT NULL,
    methods     text[] NOT NULL,
    policy      jsonb  NOT NULL,

    CONSTRAINT pk_check_policies PRIMARY KEY (id),
    CONSTRAINT ux_check_policies_key UNIQUE (key)
);

INSERT INTO scfd.check_policies AS stored (id, key, methods, policy, description) VALUES
    ('0199d0a0-0000-7000-8000-000000000001', 'web-direct', '{direct_fetch}',
     '{"confirmChecks": 1, "suspectResolveWithin": "P3D", "relistStableChecks": 2,
       "cadence": [{"ageUnder": "P2D", "every": "PT6H"}, {"ageUnder": "P14D", "every": "P1D"}, {"every": "P7D"}],
       "byEventTime": {"within": "P14D", "every": "P1D", "stopAfterEnd": "P7D"},
       "interest": {"watched": "P1D"}, "stopAfter": {"age": "P365D"},
       "enumeration": {"completeOnly": true, "dropGuardPct": 30}}',
     'a conditional GET of the URL; age and event-time bands'),
    ('0199d0a0-0000-7000-8000-000000000002', 'none', '{}', '{}',
     'no existence check: feeds, intake, owner bots; links abstain from the post rollup')
ON CONFLICT (id) DO UPDATE SET key = EXCLUDED.key, methods = EXCLUDED.methods, policy = EXCLUDED.policy, description = EXCLUDED.description
WHERE stored IS DISTINCT FROM EXCLUDED;

CREATE TABLE IF NOT EXISTS scfd.content_sources (
    id                     uuid                            NOT NULL,
    key                    varchar(64)                     NOT NULL,
    content_publisher_id   uuid                            NOT NULL,
    content_publisher_key  varchar(64)                     NOT NULL,
    name                   varchar(200)                    NOT NULL,
    platform_instance_type scfd.platform_instance_type     NOT NULL,
    url                    varchar(2048)                   NOT NULL,
    read_method            scfd.content_source_read_method NOT NULL,
    created_at             timestamptz                     NOT NULL,
    updated_at             timestamptz                     NOT NULL,

    CONSTRAINT pk_content_sources PRIMARY KEY (id),
    CONSTRAINT ux_content_sources_key UNIQUE (key),
    CONSTRAINT ux_content_sources_address UNIQUE (platform_instance_type, url),
    -- A category refers to the pair, so its copy of the key follows the source's.
    CONSTRAINT ux_content_sources_id_key UNIQUE (id, key),
    CONSTRAINT fk_content_sources_content_publisher FOREIGN KEY (content_publisher_id, content_publisher_key)
        REFERENCES scfd.content_publishers (id, key) ON UPDATE CASCADE,
    CONSTRAINT ck_content_sources_key CHECK (key ~ '^[a-z0-9]+(_[a-z0-9]+)*$'),
    CONSTRAINT ck_content_sources_name CHECK (char_length(name) >= 1)
);

CREATE TABLE IF NOT EXISTS scfd.content_source_settings (
    id                         uuid                       NOT NULL,
    content_source_id          uuid                       NOT NULL,
    catalog_key                varchar(200)               NULL,
    retention_class            text                       NOT NULL,
    robots_policy_type         scfd.robots_policy_type    NOT NULL,
    model_processing_mode_type text                       NOT NULL,
    capability_policy          jsonb                      NOT NULL,
    status                     scfd.content_source_status NOT NULL,
    state_since                timestamptz                NOT NULL,
    created_at                 timestamptz                NOT NULL,
    updated_at                 timestamptz                NOT NULL,

    CONSTRAINT pk_content_source_settings PRIMARY KEY (id),
    CONSTRAINT ux_content_source_settings_content_source UNIQUE (content_source_id),
    CONSTRAINT fk_content_source_settings_content_source FOREIGN KEY (content_source_id) REFERENCES scfd.content_sources (id),
    CONSTRAINT fk_content_source_settings_retention FOREIGN KEY (retention_class) REFERENCES scfd.retention_policies (key),
    CONSTRAINT ck_content_source_settings_model_processing CHECK (model_processing_mode_type IN ('off', 'manual', 'auto'))
);

CREATE INDEX IF NOT EXISTS ix_content_source_settings_catalog_key ON scfd.content_source_settings (catalog_key)
    WHERE catalog_key IS NOT NULL;

-- One row per external category of a source. category_set_key names the enum the member belongs to; a member its
-- declaration gives no route has none.
CREATE TABLE IF NOT EXISTS scfd.content_source_categories (
    id                 uuid        NOT NULL,
    content_source_id  uuid        NOT NULL,
    content_source_key varchar(64) NOT NULL,
    category_set_key   text        NULL,
    external_key       text        NOT NULL,
    route              text        NULL,
    created_at         timestamptz NOT NULL,
    updated_at         timestamptz NOT NULL,

    CONSTRAINT pk_content_source_categories PRIMARY KEY (id),
    CONSTRAINT ux_content_source_categories_source_external UNIQUE (content_source_key, external_key),
    -- Checked at commit, so one sync may swap two routes.
    CONSTRAINT ux_content_source_categories_source_route UNIQUE (content_source_key, route) DEFERRABLE INITIALLY DEFERRED,
    CONSTRAINT fk_content_source_categories_content_source FOREIGN KEY (content_source_id, content_source_key)
        REFERENCES scfd.content_sources (id, key) ON UPDATE CASCADE
);

-- An operator's switch for one catalog entry; an entry without a row is on.
CREATE TABLE IF NOT EXISTS scfd.catalog_sources (
    key          text        NOT NULL,
    is_turned_on boolean     NOT NULL,
    updated_at   timestamptz NOT NULL DEFAULT now(),
    updated_by   text        NOT NULL,

    CONSTRAINT pk_catalog_sources PRIMARY KEY (key),
    CONSTRAINT ck_catalog_sources_key CHECK (char_length(key) BETWEEN 1 AND 200),
    CONSTRAINT ck_catalog_sources_updated_by CHECK (char_length(updated_by) BETWEEN 1 AND 200)
);
