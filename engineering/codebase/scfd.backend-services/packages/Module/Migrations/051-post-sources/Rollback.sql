-- Puts the old names back, in the table, the columns, the constraints and the indexes.

DO $$
BEGIN
    IF to_regclass('scfd.post_sources') IS NOT NULL THEN
        ALTER TABLE scfd.post_sources RENAME TO sources;
    END IF;
END
$$;

DO $$
DECLARE
    item record;
BEGIN
    FOR item IN
        SELECT * FROM (VALUES
            ('captures', 'post_source_id', 'source_id'),
            ('discoveries', 'post_source_id', 'source_id'),
            ('enumerations', 'post_source_id', 'source_id'),
            ('pipelines', 'post_source_id', 'source_id'),
            ('post_links', 'post_source_id', 'source_id'),
            ('source_assets', 'post_source_id', 'source_id'),
            ('processing_runs', 'post_source_ids', 'source_ids')
        ) AS wanted(table_name, old_name, new_name)
    LOOP
        IF EXISTS (SELECT 1 FROM pg_attribute WHERE attrelid = format('scfd.%I', item.table_name)::regclass
                AND attname = item.old_name AND NOT attisdropped) THEN
            EXECUTE format('ALTER TABLE scfd.%I RENAME COLUMN %I TO %I', item.table_name, item.old_name, item.new_name);
        END IF;
    END LOOP;
END
$$;

-- an index first, which renames the constraint it backs; then the checks, keys and not-nulls
DO $$
DECLARE
    item record;
BEGIN
    FOR item IN
        SELECT c.relname AS name FROM pg_index i JOIN pg_class c ON c.oid = i.indexrelid
        WHERE i.indrelid = 'scfd.sources'::regclass AND strpos(c.relname, 'post_sources') > 0
    LOOP
        EXECUTE format('ALTER INDEX scfd.%I RENAME TO %I', item.name, replace(item.name, 'post_sources', 'sources'));
    END LOOP;

    FOR item IN
        SELECT con.conname AS name FROM pg_constraint con
        WHERE con.conrelid = 'scfd.sources'::regclass AND strpos(con.conname, 'post_sources') > 0
    LOOP
        EXECUTE format('ALTER TABLE scfd.sources RENAME CONSTRAINT %I TO %I', item.name, replace(item.name, 'post_sources', 'sources'));
    END LOOP;
END
$$;

DO $$
DECLARE
    item record;
BEGIN
    FOR item IN
        SELECT * FROM (VALUES
            ('discoveries', 'discoveries_post_source_id_external_key_key', 'discoveries_source_id_external_key_key'),
            ('source_assets', 'source_assets_post_source_id_kind_origin_url_key', 'source_assets_source_id_kind_origin_url_key'),
            ('discoveries', 'discoveries_post_source_id_fkey', 'discoveries_source_id_fkey'),
            ('source_assets', 'source_assets_post_source_id_fkey', 'source_assets_source_id_fkey'),
            ('enumerations', 'fk_enumerations_post_source', 'fk_enumerations_source'),
            ('pipelines', 'fk_pipelines_post_source', 'fk_pipelines_source'),
            ('post_links', 'fk_post_links_post_source', 'fk_post_links_source'),
            ('captures', 'captures_post_source_id_not_null', 'captures_source_id_not_null'),
            ('discoveries', 'discoveries_post_source_id_not_null', 'discoveries_source_id_not_null'),
            ('enumerations', 'enumerations_post_source_id_not_null', 'enumerations_source_id_not_null'),
            ('pipelines', 'pipelines_post_source_id_not_null', 'pipelines_source_id_not_null'),
            ('post_links', 'post_links_post_source_id_not_null', 'post_links_source_id_not_null'),
            ('source_assets', 'source_assets_post_source_id_not_null', 'source_assets_source_id_not_null'),
            ('processing_runs', 'processing_runs_post_source_ids_not_null', 'processing_runs_source_ids_not_null')
        ) AS wanted(table_name, old_name, new_name)
    LOOP
        IF EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = format('scfd.%I', item.table_name)::regclass AND conname = item.old_name) THEN
            EXECUTE format('ALTER TABLE scfd.%I RENAME CONSTRAINT %I TO %I', item.table_name, item.old_name, item.new_name);
        END IF;
    END LOOP;

    IF to_regclass('scfd.ix_enumerations_post_source') IS NOT NULL THEN
        ALTER INDEX scfd.ix_enumerations_post_source RENAME TO ix_enumerations_source;
    END IF;
END
$$;
