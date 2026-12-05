-- lint-allow: expand-only a rename with no external users: the release that runs it reads only the new names
-- 062-resource-usage: the metering table is resource usage. Renames scfd.usage to scfd.resource_usage, its column meter
-- to resource, and the constraints and indexes named after them. The rows stand. A rerun finds nothing left to do.

DO $$
BEGIN
    IF to_regclass('scfd.usage') IS NOT NULL THEN
        ALTER TABLE scfd.usage RENAME TO resource_usage;
    END IF;
END
$$;

DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM pg_attribute WHERE attrelid = 'scfd.resource_usage'::regclass AND attname = 'meter'
            AND NOT attisdropped) THEN
        ALTER TABLE scfd.resource_usage RENAME COLUMN meter TO resource;
    END IF;
END
$$;

-- an index first, which renames the constraint it backs; then the checks and not-nulls
ALTER INDEX IF EXISTS scfd.pk_usage RENAME TO pk_resource_usage;
ALTER INDEX IF EXISTS scfd.ix_usage_pipeline RENAME TO ix_resource_usage_pipeline;
ALTER INDEX IF EXISTS scfd.ix_usage_tenant RENAME TO ix_resource_usage_tenant;
ALTER INDEX IF EXISTS scfd.ix_usage_run RENAME TO ix_resource_usage_run;

DO $$
DECLARE
    item record;
BEGIN
    FOR item IN
        SELECT * FROM (VALUES
            ('ck_usage_meter', 'ck_resource_usage_resource'),
            ('ck_usage_source', 'ck_resource_usage_source'),
            ('usage_id_not_null', 'resource_usage_id_not_null'),
            ('usage_at_not_null', 'resource_usage_at_not_null'),
            ('usage_meter_not_null', 'resource_usage_resource_not_null'),
            ('usage_units_not_null', 'resource_usage_units_not_null'),
            ('usage_source_not_null', 'resource_usage_source_not_null')
        ) AS wanted(old_name, new_name)
    LOOP
        IF EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = 'scfd.resource_usage'::regclass AND conname = item.old_name) THEN
            EXECUTE format('ALTER TABLE scfd.resource_usage RENAME CONSTRAINT %I TO %I', item.old_name, item.new_name);
        END IF;
    END LOOP;
END
$$;
