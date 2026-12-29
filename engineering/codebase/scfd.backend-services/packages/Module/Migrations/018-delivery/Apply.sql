-- 018-delivery: what each tenant follows, and the log of events it reads.

-- A channel subscription follows one pipeline; a selector one follows tags and sources over all posts. Tenants read the
-- log themselves: the webhook and endpoint columns here, and the delivery ones of subscription_event, wait for a sender.
CREATE TABLE IF NOT EXISTS scfd.subscriptions (
    id                 uuid        NOT NULL,
    tenant_id          uuid        NOT NULL,
    type               text        NOT NULL,
    name               text        NULL,
    pipeline_id        uuid        NULL,
    selector           jsonb       NULL,
    selector_version   integer     NULL,
    filter_key         text        NULL,
    rules              jsonb       NOT NULL DEFAULT '[]',
    schema             text        NULL,
    is_ai_wanted       boolean     NOT NULL DEFAULT false,
    max_staleness      interval    NULL,
    backfill_mode_type text        NOT NULL DEFAULT 'live',
    backfill_since     timestamptz NULL,
    mode_type          text        NOT NULL,
    webhook_url        text        NULL,
    webhook_secret     text        NULL,
    context            jsonb       NOT NULL DEFAULT '{}',
    status             text        NOT NULL DEFAULT 'active',
    endpoint_state     text        NOT NULL DEFAULT 'healthy',
    created_at         timestamptz NOT NULL,
    last_read_at       timestamptz NULL,
    -- The furthest event a pull of the tenant returned, a pair of subscription_event's (tx, id); zeros before the first.
    last_read_tx       xid8        NOT NULL DEFAULT '0',
    last_read_id       bigint      NOT NULL DEFAULT 0,

    CONSTRAINT pk_subscriptions PRIMARY KEY (id),
    CONSTRAINT fk_subscriptions_tenant FOREIGN KEY (tenant_id) REFERENCES scfd.tenants (id),
    CONSTRAINT fk_subscriptions_pipeline FOREIGN KEY (pipeline_id) REFERENCES scfd.pipelines (id),
    CONSTRAINT ck_subscriptions_type CHECK (type IN ('channel', 'tag', 'keyword', 'selector')),
    CONSTRAINT ck_subscriptions_channel CHECK ((type = 'channel') = (pipeline_id IS NOT NULL)),
    CONSTRAINT ck_subscriptions_selector CHECK (
        (type = 'selector') = (selector IS NOT NULL)
        AND (selector IS NULL) = (selector_version IS NULL)
        AND (selector_version IS NULL OR selector_version > 0)
        AND (type <> 'selector' OR name IS NOT NULL AND filter_key IS NULL)),
    CONSTRAINT ck_subscriptions_selector_object CHECK (selector IS NULL OR jsonb_typeof(selector) = 'object'),
    CONSTRAINT ck_subscriptions_name CHECK (name IS NULL OR name ~ '^[a-z0-9][a-z0-9-]{0,63}$'),
    CONSTRAINT ck_subscriptions_filter_key CHECK (filter_key IS NULL OR length(filter_key) BETWEEN 1 AND 200),
    CONSTRAINT ck_subscriptions_backfill CHECK (
        (backfill_mode_type = 'since') = (backfill_since IS NOT NULL) AND backfill_mode_type IN ('live', 'none', 'since')),
    CONSTRAINT ck_subscriptions_mode CHECK (mode_type IN ('webhook', 'pull', 'both')),
    CONSTRAINT ck_subscriptions_webhook CHECK (mode_type = 'pull' OR webhook_url IS NOT NULL),
    CONSTRAINT ck_subscriptions_status CHECK (status IN ('active', 'suspended', 'archived')),
    CONSTRAINT ck_subscriptions_endpoint CHECK (endpoint_state IN ('healthy', 'degraded', 'suspended'))
);

CREATE UNIQUE INDEX IF NOT EXISTS ux_subscriptions_tenant_name ON scfd.subscriptions (tenant_id, name)
    WHERE name IS NOT NULL AND status <> 'archived';
CREATE INDEX IF NOT EXISTS ix_subscriptions_tenant ON scfd.subscriptions (tenant_id);
CREATE INDEX IF NOT EXISTS ix_subscriptions_pipeline ON scfd.subscriptions (pipeline_id) WHERE pipeline_id IS NOT NULL;

-- Every version of a subscription's selector, with the window its change judged again and what that wrote.
CREATE TABLE IF NOT EXISTS scfd.subscription_selectors (
    subscription_id uuid        NOT NULL,
    version         integer     NOT NULL,
    selector        jsonb       NOT NULL,
    window_since    timestamptz NULL,
    counts          jsonb       NOT NULL DEFAULT '{}',
    updated_by      text        NULL,
    created_at      timestamptz NOT NULL,

    CONSTRAINT pk_subscription_selectors PRIMARY KEY (subscription_id, version),
    CONSTRAINT fk_subscription_selectors_subscription FOREIGN KEY (subscription_id) REFERENCES scfd.subscriptions (id) ON DELETE CASCADE,
    CONSTRAINT ck_subscription_selectors_version CHECK (version > 0),
    CONSTRAINT ck_subscription_selectors_counts CHECK (jsonb_typeof(counts) = 'object'),
    CONSTRAINT ck_subscription_selectors_updated_by CHECK (updated_by IS NULL OR char_length(updated_by) <= 200)
);

-- One log per subscription, read by the cursor (tx, id) below the oldest open transaction, so a row committed late is
-- never skipped. payload is the post as it was at the event, since the post may have moved on before the next read.
CREATE TABLE IF NOT EXISTS scfd.subscription_event (
    id              bigint      GENERATED ALWAYS AS IDENTITY,
    tx              xid8        NOT NULL DEFAULT pg_current_xact_id(),
    subscription_id uuid        NOT NULL,
    -- The same across retries; item_id is the same across subscriptions.
    event_id        uuid        NOT NULL,
    item_id         text        NOT NULL,
    type            text        NOT NULL,
    reason          text        NULL,
    post_id         uuid        NULL,
    post_key        text        NULL,
    revision        integer     NULL,
    link_id         uuid        NULL,
    capture_id      uuid        NULL,
    run_id          uuid        NULL,
    payload         jsonb       NULL,
    -- The verdict of a selector subscription.
    matched         jsonb       NULL,
    delivery_state  text        NOT NULL DEFAULT 'pending',
    attempts        integer     NOT NULL DEFAULT 0,
    next_attempt_at timestamptz NULL,
    last_status     smallint    NULL,
    last_error      text        NULL,
    occurred_at     timestamptz NOT NULL,
    delivered_at    timestamptz NULL,

    CONSTRAINT pk_subscription_event PRIMARY KEY (id),
    CONSTRAINT ux_subscription_event_event_id UNIQUE (event_id),
    CONSTRAINT fk_subscription_event_subscription FOREIGN KEY (subscription_id) REFERENCES scfd.subscriptions (id) ON DELETE CASCADE,
    CONSTRAINT ck_subscription_event_type CHECK (type IN (
        'post.new', 'post.changed', 'post.extracted', 'link.state', 'pipeline.run', 'pipeline.health', 'post.merged',
        'post.unmerged', 'post.purged', 'post.relisted', 'post.unmatched')),
    CONSTRAINT ck_subscription_event_reason CHECK (reason IS NULL OR reason IN ('ingest', 'backfill', 'resync')),
    CONSTRAINT ck_subscription_event_matched CHECK (matched IS NULL OR jsonb_typeof(matched) = 'object'),
    CONSTRAINT ck_subscription_event_delivery CHECK (delivery_state IN (
        'pending', 'sending', 'retrying', 'delivered', 'dead', 'skipped'))
);

-- A repeat of the same item and type writes nothing.
CREATE UNIQUE INDEX IF NOT EXISTS ux_subscription_event_item_type ON scfd.subscription_event (subscription_id, item_id, type);
CREATE INDEX IF NOT EXISTS ix_subscription_event_cursor ON scfd.subscription_event (subscription_id, tx, id);
CREATE INDEX IF NOT EXISTS ix_subscription_event_post ON scfd.subscription_event (subscription_id, post_key, id)
    WHERE post_key IS NOT NULL;
CREATE INDEX IF NOT EXISTS ix_subscription_event_post_history ON scfd.subscription_event (subscription_id, post_id, id DESC)
    WHERE post_id IS NOT NULL;
