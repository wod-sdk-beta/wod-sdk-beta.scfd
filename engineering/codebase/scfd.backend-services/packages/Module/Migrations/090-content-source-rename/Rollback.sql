-- lint-allow: expand-only the rollback restores 089's names; the release before 090 reads those only
-- lint-allow: constraint-not-valid each foreign key is added NOT VALID and validated in its own statement; the values are kept
-- lint-allow: index-concurrently post_sources holds tens of rows, so its primary key builds in no noticeable time
-- lint-allow: published-tables every reference stays in the same SCFD set, which keeps history in public and its tables in scfd since 032
-- 090-content-source-rename rollback: restores 089's names; the settings rows drop their own id and key by the content
-- source id again. A rerun finds the old names and changes nothing.

-- A key is matched with its quotes and colon, so a string value that holds the same word stays.
CREATE OR REPLACE FUNCTION pg_temp.scfd_keys(doc jsonb) RETURNS jsonb LANGUAGE sql IMMUTABLE AS $$
    SELECT regexp_replace(regexp_replace(doc::text,
        '"content(Source|Publisher)(\w*)":', '"post\1\2":', 'g'),
        '"(\w+)Content(Source|Publisher)(\w*)":', '"\1Post\2\3":', 'g')::jsonb
$$;

UPDATE scfd.subscriptions
SET selector = pg_temp.scfd_keys(selector), context = pg_temp.scfd_keys(context)
WHERE selector::text ~ 'content|Content' OR context::text ~ 'content|Content';

UPDATE scfd.subscription_selectors
SET selector = pg_temp.scfd_keys(selector)
WHERE selector::text ~ 'content|Content';

UPDATE scfd.subscription_event
SET matched = pg_temp.scfd_keys(matched), payload = pg_temp.scfd_keys(payload)
WHERE matched::text ~ 'content|Content' OR payload::text ~ 'content|Content';

UPDATE scfd.subscription_event
SET matched = jsonb_set(matched, '{clauses}', (
    SELECT coalesce(jsonb_agg(CASE clause #>> '{}'
            WHEN 'contentSources' THEN to_jsonb('postSources'::text)
            WHEN 'no-content-source' THEN to_jsonb('no-post-source'::text)
            ELSE clause END ORDER BY position), '[]'::jsonb)
    FROM jsonb_array_elements(matched -> 'clauses') WITH ORDINALITY AS entry(clause, position)))
WHERE jsonb_typeof(matched -> 'clauses') = 'array'
    AND (matched -> 'clauses' ? 'contentSources' OR matched -> 'clauses' ? 'no-content-source');

UPDATE scfd.runs
SET frozen = pg_temp.scfd_keys(frozen)
WHERE frozen::text ~ 'content|Content';

UPDATE scfd.search_snapshots
SET criteria = pg_temp.scfd_keys(criteria)
WHERE criteria::text ~ 'content|Content';

UPDATE scfd.subject_relations
SET offer = pg_temp.scfd_keys(offer)
WHERE offer::text ~ 'content|Content';

CREATE OR REPLACE FUNCTION scfd.notify_run_changed() RETURNS trigger
    LANGUAGE plpgsql
    AS $$
BEGIN
    PERFORM pg_notify('scfd_run_changed', json_build_object(
        'runId', NEW.id,
        'pipelineId', NEW.pipeline_id,
        'postSourceId', (SELECT post_source_id FROM scfd.pipelines WHERE id = NEW.pipeline_id),
        'status', NEW.status)::text);
    RETURN NULL;
END
$$;

DO $$
DECLARE
    item record;
BEGIN
    IF to_regtype('scfd.content_source_status') IS NOT NULL THEN
        ALTER TYPE scfd.content_source_status RENAME TO post_source_status;
    END IF;
    IF to_regtype('scfd.content_source_read_method') IS NOT NULL THEN
        ALTER TYPE scfd.content_source_read_method RENAME TO post_source_read_method;
    END IF;

    IF to_regclass('scfd.ix_content_source_settings_catalog_key') IS NOT NULL THEN
        ALTER INDEX scfd.ix_content_source_settings_catalog_key RENAME TO ix_post_sources_catalog_key;
    END IF;
    IF to_regclass('scfd.ix_enumerations_content_source') IS NOT NULL THEN
        ALTER INDEX scfd.ix_enumerations_content_source RENAME TO ix_enumerations_post_source;
    END IF;

    IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                   WHERE table_schema = 'scfd' AND table_name = 'content_source_settings' AND column_name = 'content_source_id') THEN
        RETURN;
    END IF;

    ALTER TABLE scfd.discoveries DROP CONSTRAINT discoveries_content_source_id_fkey;
    ALTER TABLE scfd.enumerations DROP CONSTRAINT fk_enumerations_content_source;
    ALTER TABLE scfd.pipelines DROP CONSTRAINT fk_pipelines_content_source;
    ALTER TABLE scfd.post_links DROP CONSTRAINT fk_post_links_content_source;
    ALTER TABLE scfd.source_assets DROP CONSTRAINT source_assets_content_source_id_fkey;
    ALTER TABLE scfd.content_source_settings DROP CONSTRAINT fk_content_source_settings_content_source;
    ALTER TABLE scfd.content_source_settings DROP CONSTRAINT ux_content_source_settings_content_source;
    ALTER TABLE scfd.content_source_settings DROP CONSTRAINT pk_content_source_settings;
    ALTER TABLE scfd.content_source_settings DROP COLUMN id;
    ALTER TABLE scfd.content_source_settings RENAME COLUMN content_source_id TO id;

    -- The settings constraints take the table's old name back, the others the column's.
    FOR item IN
        SELECT c.conrelid::regclass AS relation, c.conname AS old_name,
            CASE
                WHEN c.conname = 'content_source_settings_content_source_id_not_null' THEN 'post_sources_id_not_null'
                WHEN c.conrelid = 'scfd.content_source_settings'::regclass THEN replace(c.conname, 'content_source_settings', 'post_sources')
                ELSE replace(c.conname, 'content_source', 'post_source')
            END AS new_name
        FROM pg_constraint c
        WHERE c.connamespace = 'scfd'::regnamespace AND c.coninhcount = 0
            AND c.conrelid IN ('scfd.content_source_settings'::regclass, 'scfd.captures'::regclass, 'scfd.discoveries'::regclass,
                'scfd.enumerations'::regclass, 'scfd.pipelines'::regclass, 'scfd.post_links'::regclass,
                'scfd.source_assets'::regclass, 'scfd.processing_runs'::regclass)
            AND c.conname LIKE '%content\_source%'
    LOOP
        EXECUTE format('ALTER TABLE %s RENAME CONSTRAINT %I TO %I', item.relation, item.old_name, item.new_name);
    END LOOP;

    ALTER TABLE scfd.content_source_settings ADD CONSTRAINT pk_post_sources PRIMARY KEY (id);
    ALTER TABLE scfd.content_source_settings ADD CONSTRAINT fk_post_sources_content_source
        FOREIGN KEY (id) REFERENCES scfd.content_sources (id) NOT VALID;

    ALTER TABLE scfd.captures RENAME COLUMN content_source_id TO post_source_id;
    ALTER TABLE scfd.discoveries RENAME COLUMN content_source_id TO post_source_id;
    ALTER TABLE scfd.enumerations RENAME COLUMN content_source_id TO post_source_id;
    ALTER TABLE scfd.pipelines RENAME COLUMN content_source_id TO post_source_id;
    ALTER TABLE scfd.post_links RENAME COLUMN content_source_id TO post_source_id;
    ALTER TABLE scfd.source_assets RENAME COLUMN content_source_id TO post_source_id;
    ALTER TABLE scfd.processing_runs RENAME COLUMN content_source_ids TO post_source_ids;

    ALTER TABLE scfd.content_source_settings RENAME TO post_sources;

    ALTER TABLE scfd.discoveries ADD CONSTRAINT discoveries_post_source_id_fkey
        FOREIGN KEY (post_source_id) REFERENCES scfd.post_sources (id) NOT VALID;
    ALTER TABLE scfd.enumerations ADD CONSTRAINT fk_enumerations_post_source
        FOREIGN KEY (post_source_id) REFERENCES scfd.post_sources (id) NOT VALID;
    ALTER TABLE scfd.pipelines ADD CONSTRAINT fk_pipelines_post_source
        FOREIGN KEY (post_source_id) REFERENCES scfd.post_sources (id) NOT VALID;
    ALTER TABLE scfd.post_links ADD CONSTRAINT fk_post_links_post_source
        FOREIGN KEY (post_source_id) REFERENCES scfd.post_sources (id) NOT VALID;
    ALTER TABLE scfd.source_assets ADD CONSTRAINT source_assets_post_source_id_fkey
        FOREIGN KEY (post_source_id) REFERENCES scfd.post_sources (id) ON DELETE CASCADE NOT VALID;
END
$$;

DO $$
BEGIN
    IF to_regclass('scfd.post_sources') IS NOT NULL THEN
        ALTER TABLE scfd.post_sources VALIDATE CONSTRAINT fk_post_sources_content_source;
        ALTER TABLE scfd.discoveries VALIDATE CONSTRAINT discoveries_post_source_id_fkey;
        ALTER TABLE scfd.enumerations VALIDATE CONSTRAINT fk_enumerations_post_source;
        ALTER TABLE scfd.pipelines VALIDATE CONSTRAINT fk_pipelines_post_source;
        ALTER TABLE scfd.post_links VALIDATE CONSTRAINT fk_post_links_post_source;
        ALTER TABLE scfd.source_assets VALIDATE CONSTRAINT source_assets_post_source_id_fkey;
    END IF;
END
$$;
