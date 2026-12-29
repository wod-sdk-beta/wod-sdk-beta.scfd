-- 019-resource-usage: what each counted or paid unit was spent on. No foreign key: a meter outlives what it names.
CREATE TABLE IF NOT EXISTS scfd.resource_usage (
    id            uuid          NOT NULL,
    at            timestamptz   NOT NULL,
    resource      text          NOT NULL,
    units         numeric(18,4) NOT NULL,
    usd_estimated numeric(12,6) NULL,
    source        text          NOT NULL,
    tenant_id     uuid          NULL,
    pipeline_id   uuid          NULL,
    run_id        uuid          NULL,
    work_item_id  uuid          NULL,
    host_key      text          NULL,
    lane          text          NULL,

    CONSTRAINT pk_resource_usage PRIMARY KEY (id),
    CONSTRAINT ck_resource_usage_resource CHECK (resource IN (
        'requests', 'bytes', 'render_seconds', 'provider_results', 'api_units', 'llm_tokens')),
    CONSTRAINT ck_resource_usage_source CHECK (source IN ('provider_reported', 'estimate'))
);

CREATE INDEX IF NOT EXISTS ix_resource_usage_pipeline ON scfd.resource_usage (pipeline_id, at);
CREATE INDEX IF NOT EXISTS ix_resource_usage_tenant ON scfd.resource_usage (tenant_id, at);
CREATE INDEX IF NOT EXISTS ix_resource_usage_run ON scfd.resource_usage (run_id);
