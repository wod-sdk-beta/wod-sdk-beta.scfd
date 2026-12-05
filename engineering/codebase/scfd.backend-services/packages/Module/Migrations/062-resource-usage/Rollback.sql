-- 062-resource-usage rollback: restores scfd.usage, its column meter and the former constraint and index names.

DO $$
BEGIN
    IF to_regclass('scfd.resource_usage') IS NOT NULL THEN
        ALTER TABLE scfd.resource_usage RENAME TO usage;
    END IF;
END
$$;

DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM pg_attribute WHERE attrelid = 'scfd.usage'::regclass AND attname = 'resource'
            AND NOT attisdropped) THEN
        ALTER TABLE scfd.usage RENAME COLUMN resource TO meter;
    END IF;
END
$$;

-- an index first, which renames the constraint it backs; then the checks and not-nulls
ALTER INDEX IF EXISTS scfd.pk_resource_usage RENAME TO pk_usage;
ALTER INDEX IF EXISTS scfd.ix_resource_usage_pipeline RENAME TO ix_usage_pipeline;
ALTER INDEX IF EXISTS scfd.ix_resource_usage_tenant RENAME TO ix_usage_tenant;
ALTER INDEX IF EXISTS scfd.ix_resource_usage_run RENAME TO ix_usage_run;

DO $$
DECLARE
    item record;
BEGIN
    FOR item IN
        SELECT * FROM (VALUES
            ('ck_resource_usage_resource', 'ck_usage_meter'),
            ('ck_resource_usage_source', 'ck_usage_source'),
            ('resource_usage_id_not_null', 'usage_id_not_null'),
            ('resource_usage_at_not_null', 'usage_at_not_null'),
            ('resource_usage_resource_not_null', 'usage_meter_not_null'),
            ('resource_usage_units_not_null', 'usage_units_not_null'),
            ('resource_usage_source_not_null', 'usage_source_not_null')
        ) AS wanted(old_name, new_name)
    LOOP
        IF EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = 'scfd.usage'::regclass AND conname = item.old_name) THEN
            EXECUTE format('ALTER TABLE scfd.usage RENAME CONSTRAINT %I TO %I', item.old_name, item.new_name);
        END IF;
    END LOOP;
END
$$;
