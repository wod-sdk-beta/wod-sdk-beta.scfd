-- lint-allow: expand-only a rename with no external users: the release that runs it reads and writes the new names only
-- lint-allow: constraint-not-valid each foreign key is added NOT VALID and validated in its own statement; the values are kept
-- lint-allow: index-concurrently content_source_settings holds tens of rows, so its unique constraints build in no noticeable time
-- lint-allow: alter-column-type content_source_settings holds tens of rows, so SET NOT NULL on the new id scans it for no noticeable time
-- lint-allow: published-tables every reference stays in the same SCFD set, which keeps history in public and its tables in scfd since 032
-- 090-content-source-rename: SCFD's post source vocabulary becomes content source (developer, 2026-12-14).
--   - `post_sources` becomes `content_source_settings` with an `id` of its own; `content_source_id` keeps the old id
--     and is one unique foreign key to `content_sources (id)`, so a content source keeps one settings row
--   - every `post_source_id` column becomes `content_source_id` and references `content_sources (id)`, values kept;
--     `processing_runs.post_source_ids` becomes `content_source_ids`
--   - the enum types `post_source_status` and `post_source_read_method` become `content_source_*`
--   - constraint and index names follow the renames, and the run-change notice names `contentSourceId`
--   - every `postSource*`, `postPublisher*`, `{x}PostSource*` and `{x}PostPublisher*` key of the stored JSON the code reads
--     back (the documents 052 renamed) says content, and so do the match clauses `postSources` and `no-post-source`
-- A rerun finds the new names and changes nothing
-- (docs: packages/Module/Migrations/migrations.md § Schema).

DO $$
BEGIN
    IF to_regclass('scfd.post_sources') IS NOT NULL THEN
        ALTER TABLE scfd.post_sources RENAME TO content_source_settings;
    END IF;
END
$$;

DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM information_schema.columns
               WHERE table_schema = 'scfd' AND table_name = 'content_source_settings' AND column_name = 'content_source_id') THEN
        RETURN;
    END IF;

    ALTER TABLE scfd.discoveries DROP CONSTRAINT discoveries_post_source_id_fkey;
    ALTER TABLE scfd.enumerations DROP CONSTRAINT fk_enumerations_post_source;
    ALTER TABLE scfd.pipelines DROP CONSTRAINT fk_pipelines_post_source;
    ALTER TABLE scfd.post_links DROP CONSTRAINT fk_post_links_post_source;
    ALTER TABLE scfd.source_assets DROP CONSTRAINT source_assets_post_source_id_fkey;

    ALTER TABLE scfd.captures RENAME COLUMN post_source_id TO content_source_id;
    ALTER TABLE scfd.discoveries RENAME COLUMN post_source_id TO content_source_id;
    ALTER TABLE scfd.enumerations RENAME COLUMN post_source_id TO content_source_id;
    ALTER TABLE scfd.pipelines RENAME COLUMN post_source_id TO content_source_id;
    ALTER TABLE scfd.post_links RENAME COLUMN post_source_id TO content_source_id;
    ALTER TABLE scfd.source_assets RENAME COLUMN post_source_id TO content_source_id;
    ALTER TABLE scfd.processing_runs RENAME COLUMN post_source_ids TO content_source_ids;

    ALTER TABLE scfd.content_source_settings DROP CONSTRAINT fk_post_sources_content_source;
    ALTER TABLE scfd.content_source_settings DROP CONSTRAINT pk_post_sources;
    ALTER TABLE scfd.content_source_settings RENAME COLUMN id TO content_source_id;
    ALTER TABLE scfd.content_source_settings ADD COLUMN id uuid NULL;
    UPDATE scfd.content_source_settings SET id = uuidv7() WHERE id IS NULL;
    ALTER TABLE scfd.content_source_settings ALTER COLUMN id SET NOT NULL;
    ALTER TABLE scfd.content_source_settings ADD CONSTRAINT pk_content_source_settings PRIMARY KEY (id);
    ALTER TABLE scfd.content_source_settings
        ADD CONSTRAINT ux_content_source_settings_content_source UNIQUE (content_source_id);
    ALTER TABLE scfd.content_source_settings
        ADD CONSTRAINT fk_content_source_settings_content_source FOREIGN KEY (content_source_id)
            REFERENCES scfd.content_sources (id) NOT VALID;

    ALTER TABLE scfd.discoveries ADD CONSTRAINT discoveries_content_source_id_fkey
        FOREIGN KEY (content_source_id) REFERENCES scfd.content_sources (id) NOT VALID;
    ALTER TABLE scfd.enumerations ADD CONSTRAINT fk_enumerations_content_source
        FOREIGN KEY (content_source_id) REFERENCES scfd.content_sources (id) NOT VALID;
    ALTER TABLE scfd.pipelines ADD CONSTRAINT fk_pipelines_content_source
        FOREIGN KEY (content_source_id) REFERENCES scfd.content_sources (id) NOT VALID;
    ALTER TABLE scfd.post_links ADD CONSTRAINT fk_post_links_content_source
        FOREIGN KEY (content_source_id) REFERENCES scfd.content_sources (id) NOT VALID;
    ALTER TABLE scfd.source_assets ADD CONSTRAINT source_assets_content_source_id_fkey
        FOREIGN KEY (content_source_id) REFERENCES scfd.content_sources (id) ON DELETE CASCADE NOT VALID;
END
$$;

ALTER TABLE scfd.content_source_settings VALIDATE CONSTRAINT fk_content_source_settings_content_source;
ALTER TABLE scfd.discoveries VALIDATE CONSTRAINT discoveries_content_source_id_fkey;
ALTER TABLE scfd.enumerations VALIDATE CONSTRAINT fk_enumerations_content_source;
ALTER TABLE scfd.pipelines VALIDATE CONSTRAINT fk_pipelines_content_source;
ALTER TABLE scfd.post_links VALIDATE CONSTRAINT fk_post_links_content_source;
ALTER TABLE scfd.source_assets VALIDATE CONSTRAINT source_assets_content_source_id_fkey;

-- The remaining names follow: a settings constraint takes the table's new name, any other the column's.
DO $$
DECLARE
    item record;
BEGIN
    FOR item IN
        SELECT c.conrelid::regclass AS relation, c.conname AS old_name,
            CASE c.conname
                WHEN 'post_sources_id_not_null' THEN 'content_source_settings_content_source_id_not_null'
                ELSE replace(replace(c.conname, 'post_sources', 'content_source_settings'), 'post_source', 'content_source')
            END AS new_name
        FROM pg_constraint c
        WHERE c.connamespace = 'scfd'::regnamespace AND c.conname LIKE '%post\_source%' AND c.coninhcount = 0
    LOOP
        EXECUTE format('ALTER TABLE %s RENAME CONSTRAINT %I TO %I', item.relation, item.old_name, item.new_name);
    END LOOP;

    IF to_regclass('scfd.ix_post_sources_catalog_key') IS NOT NULL THEN
        ALTER INDEX scfd.ix_post_sources_catalog_key RENAME TO ix_content_source_settings_catalog_key;
    END IF;
    IF to_regclass('scfd.ix_enumerations_post_source') IS NOT NULL THEN
        ALTER INDEX scfd.ix_enumerations_post_source RENAME TO ix_enumerations_content_source;
    END IF;

    IF to_regtype('scfd.post_source_status') IS NOT NULL THEN
        ALTER TYPE scfd.post_source_status RENAME TO content_source_status;
    END IF;
    IF to_regtype('scfd.post_source_read_method') IS NOT NULL THEN
        ALTER TYPE scfd.post_source_read_method RENAME TO content_source_read_method;
    END IF;
END
$$;

CREATE OR REPLACE FUNCTION scfd.notify_run_changed() RETURNS trigger
    LANGUAGE plpgsql
    AS $$
BEGIN
    PERFORM pg_notify('scfd_run_changed', json_build_object(
        'runId', NEW.id,
        'pipelineId', NEW.pipeline_id,
        'contentSourceId', (SELECT content_source_id FROM scfd.pipelines WHERE id = NEW.pipeline_id),
        'status', NEW.status)::text);
    RETURN NULL;
END
$$;

-- A key is matched with its quotes and colon, so a string value that holds the same word stays.
CREATE OR REPLACE FUNCTION pg_temp.scfd_keys(doc jsonb) RETURNS jsonb LANGUAGE sql IMMUTABLE AS $$
    SELECT regexp_replace(regexp_replace(doc::text,
        '"post(Source|Publisher)(\w*)":', '"content\1\2":', 'g'),
        '"(\w+)Post(Source|Publisher)(\w*)":', '"\1Content\2\3":', 'g')::jsonb
$$;

UPDATE scfd.subscriptions
SET selector = pg_temp.scfd_keys(selector), context = pg_temp.scfd_keys(context)
WHERE selector::text ~ 'post|Post' OR context::text ~ 'post|Post';

UPDATE scfd.subscription_selectors
SET selector = pg_temp.scfd_keys(selector)
WHERE selector::text ~ 'post|Post';

UPDATE scfd.subscription_event
SET matched = pg_temp.scfd_keys(matched), payload = pg_temp.scfd_keys(payload)
WHERE matched::text ~ 'post|Post' OR payload::text ~ 'post|Post';

UPDATE scfd.subscription_event
SET matched = jsonb_set(matched, '{clauses}', (
    SELECT coalesce(jsonb_agg(CASE clause #>> '{}'
            WHEN 'postSources' THEN to_jsonb('contentSources'::text)
            WHEN 'no-post-source' THEN to_jsonb('no-content-source'::text)
            ELSE clause END ORDER BY position), '[]'::jsonb)
    FROM jsonb_array_elements(matched -> 'clauses') WITH ORDINALITY AS entry(clause, position)))
WHERE jsonb_typeof(matched -> 'clauses') = 'array'
    AND (matched -> 'clauses' ? 'postSources' OR matched -> 'clauses' ? 'no-post-source');

UPDATE scfd.runs
SET frozen = pg_temp.scfd_keys(frozen)
WHERE frozen::text ~ 'post|Post';

UPDATE scfd.search_snapshots
SET criteria = pg_temp.scfd_keys(criteria)
WHERE criteria::text ~ 'post|Post';

UPDATE scfd.subject_relations
SET offer = pg_temp.scfd_keys(offer)
WHERE offer::text ~ 'post|Post';
