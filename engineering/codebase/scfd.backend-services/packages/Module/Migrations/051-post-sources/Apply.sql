-- lint-allow: expand-only a rename with no external users: the release that runs it reads only the new names
-- 051-post-sources: a source is a post source. Renames scfd.sources to scfd.post_sources, every column that points at
-- it to post_source_id (processing_runs.source_ids to post_source_ids), and the constraints and indexes named after
-- them. source_assets and catalog_sources keep their table names, and stored JSON keeps its keys. A rerun finds
-- nothing left to do.

DO $$
BEGIN
    IF to_regclass('scfd.sources') IS NOT NULL THEN
        ALTER TABLE scfd.sources RENAME TO post_sources;
    END IF;
END
$$;

-- a rename on the partitioned captures reaches its partitions, the column's and the not-null constraint's alike
DO $$
DECLARE
    item record;
BEGIN
    FOR item IN
        SELECT * FROM (VALUES
            ('captures', 'source_id', 'post_source_id'),
            ('discoveries', 'source_id', 'post_source_id'),
            ('enumerations', 'source_id', 'post_source_id'),
            ('pipelines', 'source_id', 'post_source_id'),
            ('post_links', 'source_id', 'post_source_id'),
            ('source_assets', 'source_id', 'post_source_id'),
            ('processing_runs', 'source_ids', 'post_source_ids')
        ) AS wanted(table_name, old_name, new_name)
    LOOP
        IF EXISTS (SELECT 1 FROM pg_attribute WHERE attrelid = format('scfd.%I', item.table_name)::regclass
                AND attname = item.old_name AND NOT attisdropped) THEN
            EXECUTE format('ALTER TABLE scfd.%I RENAME COLUMN %I TO %I', item.table_name, item.old_name, item.new_name);
        END IF;
    END LOOP;
END
$$;

-- the table's own names: an index first, which renames the constraint it backs; then the checks, keys and not-nulls.
-- post_sources holds the old word, so a name that already has the new one is skipped.
DO $$
DECLARE
    item record;
BEGIN
    FOR item IN
        SELECT c.relname AS name FROM pg_index i JOIN pg_class c ON c.oid = i.indexrelid
        WHERE i.indrelid = 'scfd.post_sources'::regclass AND strpos(c.relname, 'sources') > 0 AND strpos(c.relname, 'post_sources') = 0
    LOOP
        EXECUTE format('ALTER INDEX scfd.%I RENAME TO %I', item.name, replace(item.name, 'sources', 'post_sources'));
    END LOOP;

    FOR item IN
        SELECT con.conname AS name FROM pg_constraint con
        WHERE con.conrelid = 'scfd.post_sources'::regclass AND strpos(con.conname, 'sources') > 0 AND strpos(con.conname, 'post_sources') = 0
    LOOP
        EXECUTE format('ALTER TABLE scfd.post_sources RENAME CONSTRAINT %I TO %I', item.name, replace(item.name, 'sources', 'post_sources'));
    END LOOP;
END
$$;

-- the referencing tables' names
DO $$
DECLARE
    item record;
BEGIN
    FOR item IN
        SELECT * FROM (VALUES
            ('discoveries', 'discoveries_source_id_external_key_key', 'discoveries_post_source_id_external_key_key'),
            ('source_assets', 'source_assets_source_id_kind_origin_url_key', 'source_assets_post_source_id_kind_origin_url_key'),
            ('discoveries', 'discoveries_source_id_fkey', 'discoveries_post_source_id_fkey'),
            ('source_assets', 'source_assets_source_id_fkey', 'source_assets_post_source_id_fkey'),
            ('enumerations', 'fk_enumerations_source', 'fk_enumerations_post_source'),
            ('pipelines', 'fk_pipelines_source', 'fk_pipelines_post_source'),
            ('post_links', 'fk_post_links_source', 'fk_post_links_post_source'),
            ('captures', 'captures_source_id_not_null', 'captures_post_source_id_not_null'),
            ('discoveries', 'discoveries_source_id_not_null', 'discoveries_post_source_id_not_null'),
            ('enumerations', 'enumerations_source_id_not_null', 'enumerations_post_source_id_not_null'),
            ('pipelines', 'pipelines_source_id_not_null', 'pipelines_post_source_id_not_null'),
            ('post_links', 'post_links_source_id_not_null', 'post_links_post_source_id_not_null'),
            ('source_assets', 'source_assets_source_id_not_null', 'source_assets_post_source_id_not_null'),
            ('processing_runs', 'processing_runs_source_ids_not_null', 'processing_runs_post_source_ids_not_null')
        ) AS wanted(table_name, old_name, new_name)
    LOOP
        IF EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = format('scfd.%I', item.table_name)::regclass AND conname = item.old_name) THEN
            EXECUTE format('ALTER TABLE scfd.%I RENAME CONSTRAINT %I TO %I', item.table_name, item.old_name, item.new_name);
        END IF;
    END LOOP;

    IF to_regclass('scfd.ix_enumerations_source') IS NOT NULL THEN
        ALTER INDEX scfd.ix_enumerations_source RENAME TO ix_enumerations_post_source;
    END IF;
END
$$;
