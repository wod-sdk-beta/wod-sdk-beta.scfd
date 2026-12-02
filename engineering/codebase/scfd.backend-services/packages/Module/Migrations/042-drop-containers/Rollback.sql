-- 042-drop-containers rollback: recreates scfd.containers with one private container, gives every table its container_id back
-- set to that container, and restores the keys, foreign keys and indexes that named it.
--
--   - the container belongs to the oldest tenant; with no tenant but with rows in any of those tables the container is
--     the pool container (no owner), so a store that never had a tenant rolls back too
--   - Residency and ExternalRef are not restored (null); EmbeddingsEnabled restores as false, the default every
--     provisioner used; usage rows that name no run, work item, pipeline or subscription stay without a container

CREATE TABLE IF NOT EXISTS scfd.containers (
    id                 uuid        NOT NULL,
    kind               text        NOT NULL,
    tenant_id          uuid        NULL,
    external_ref       text        NULL,
    residency          text        NULL,
    embeddings_enabled boolean     NOT NULL DEFAULT false,
    state              text        NOT NULL DEFAULT 'active',
    created_at         timestamptz NOT NULL,
    CONSTRAINT pk_containers PRIMARY KEY (id),
    CONSTRAINT ck_containers_kind CHECK (kind IN ('pool', 'private')),
    CONSTRAINT ck_containers_owner CHECK ((kind = 'pool') = (tenant_id IS NULL)),
    CONSTRAINT ck_containers_state CHECK (state IN ('active', 'archived')),
    CONSTRAINT fk_containers_tenant FOREIGN KEY (tenant_id) REFERENCES scfd.tenants (id)
);
CREATE UNIQUE INDEX IF NOT EXISTS ux_containers_external_ref ON scfd.containers (tenant_id, external_ref) WHERE external_ref IS NOT NULL;
CREATE UNIQUE INDEX IF NOT EXISTS ux_containers_pool ON scfd.containers (kind) WHERE kind = 'pool';

INSERT INTO scfd.containers (id, kind, tenant_id, embeddings_enabled, state, created_at)
SELECT gen_random_uuid(), 'private', oldest.id, false, 'active', now()
FROM (SELECT id FROM scfd.tenants ORDER BY created_at, id LIMIT 1) AS oldest
WHERE NOT EXISTS (SELECT 1 FROM scfd.containers);

-- no tenant: the rows go to the pool container, created only when some table holds rows
DO $$
DECLARE
    t text;
    holds_rows boolean := false;
BEGIN
    IF EXISTS (SELECT 1 FROM scfd.containers) THEN
        RETURN;
    END IF;
    FOREACH t IN ARRAY ARRAY['captures', 'discoveries', 'discovery_scopes', 'enumerations', 'link_check_log', 'link_events', 'link_readings', 'link_schedule', 'pipelines', 'post_duplicates', 'post_embeddings', 'post_extractions', 'post_keep_apart', 'post_links', 'post_merges', 'post_revisions', 'post_tags', 'post_texts', 'post_work', 'posts', 'processing_results', 'runs', 'schedules', 'search_snapshots', 'source_groups', 'source_scopes', 'sources', 'subject_events', 'subject_flags', 'subject_keep_apart', 'subject_relations', 'subjects', 'subscriptions', 'work_item'] LOOP
        EXECUTE format('SELECT EXISTS (SELECT 1 FROM scfd.%I)', t) INTO holds_rows;
        EXIT WHEN holds_rows;
    END LOOP;
    IF holds_rows THEN
        INSERT INTO scfd.containers (id, kind, tenant_id, embeddings_enabled, state, created_at)
        VALUES (gen_random_uuid(), 'pool', NULL, false, 'active', now());
    END IF;
END
$$;

-- the column, filled with the container
ALTER TABLE scfd.captures ADD COLUMN IF NOT EXISTS container_id uuid;
ALTER TABLE scfd.discoveries ADD COLUMN IF NOT EXISTS container_id uuid;
ALTER TABLE scfd.discovery_scopes ADD COLUMN IF NOT EXISTS container_id uuid;
ALTER TABLE scfd.enumerations ADD COLUMN IF NOT EXISTS container_id uuid;
ALTER TABLE scfd.link_check_log ADD COLUMN IF NOT EXISTS container_id uuid;
ALTER TABLE scfd.link_events ADD COLUMN IF NOT EXISTS container_id uuid;
ALTER TABLE scfd.link_readings ADD COLUMN IF NOT EXISTS container_id uuid;
ALTER TABLE scfd.link_schedule ADD COLUMN IF NOT EXISTS container_id uuid;
ALTER TABLE scfd.pipelines ADD COLUMN IF NOT EXISTS container_id uuid;
ALTER TABLE scfd.post_duplicates ADD COLUMN IF NOT EXISTS container_id uuid;
ALTER TABLE scfd.post_embeddings ADD COLUMN IF NOT EXISTS container_id uuid;
ALTER TABLE scfd.post_extractions ADD COLUMN IF NOT EXISTS container_id uuid;
ALTER TABLE scfd.post_keep_apart ADD COLUMN IF NOT EXISTS container_id uuid;
ALTER TABLE scfd.post_links ADD COLUMN IF NOT EXISTS container_id uuid;
ALTER TABLE scfd.post_merges ADD COLUMN IF NOT EXISTS container_id uuid;
ALTER TABLE scfd.post_revisions ADD COLUMN IF NOT EXISTS container_id uuid;
ALTER TABLE scfd.post_tags ADD COLUMN IF NOT EXISTS container_id uuid;
ALTER TABLE scfd.post_texts ADD COLUMN IF NOT EXISTS container_id uuid;
ALTER TABLE scfd.post_work ADD COLUMN IF NOT EXISTS container_id uuid;
ALTER TABLE scfd.posts ADD COLUMN IF NOT EXISTS container_id uuid;
ALTER TABLE scfd.processing_results ADD COLUMN IF NOT EXISTS container_id uuid;
ALTER TABLE scfd.runs ADD COLUMN IF NOT EXISTS container_id uuid;
ALTER TABLE scfd.schedules ADD COLUMN IF NOT EXISTS container_id uuid;
ALTER TABLE scfd.search_snapshots ADD COLUMN IF NOT EXISTS container_id uuid;
ALTER TABLE scfd.source_groups ADD COLUMN IF NOT EXISTS container_id uuid;
ALTER TABLE scfd.source_scopes ADD COLUMN IF NOT EXISTS container_id uuid;
ALTER TABLE scfd.sources ADD COLUMN IF NOT EXISTS container_id uuid;
ALTER TABLE scfd.subject_events ADD COLUMN IF NOT EXISTS container_id uuid;
ALTER TABLE scfd.subject_flags ADD COLUMN IF NOT EXISTS container_id uuid;
ALTER TABLE scfd.subject_keep_apart ADD COLUMN IF NOT EXISTS container_id uuid;
ALTER TABLE scfd.subject_relations ADD COLUMN IF NOT EXISTS container_id uuid;
ALTER TABLE scfd.subjects ADD COLUMN IF NOT EXISTS container_id uuid;
ALTER TABLE scfd.subscriptions ADD COLUMN IF NOT EXISTS container_id uuid;
ALTER TABLE scfd.usage ADD COLUMN IF NOT EXISTS container_id uuid;
ALTER TABLE scfd.work_item ADD COLUMN IF NOT EXISTS container_id uuid;

UPDATE scfd.captures SET container_id = (SELECT id FROM scfd.containers) WHERE container_id IS NULL;
UPDATE scfd.discoveries SET container_id = (SELECT id FROM scfd.containers) WHERE container_id IS NULL;
UPDATE scfd.discovery_scopes SET container_id = (SELECT id FROM scfd.containers) WHERE container_id IS NULL;
UPDATE scfd.enumerations SET container_id = (SELECT id FROM scfd.containers) WHERE container_id IS NULL;
UPDATE scfd.link_check_log SET container_id = (SELECT id FROM scfd.containers) WHERE container_id IS NULL;
UPDATE scfd.link_events SET container_id = (SELECT id FROM scfd.containers) WHERE container_id IS NULL;
UPDATE scfd.link_readings SET container_id = (SELECT id FROM scfd.containers) WHERE container_id IS NULL;
UPDATE scfd.link_schedule SET container_id = (SELECT id FROM scfd.containers) WHERE container_id IS NULL;
UPDATE scfd.pipelines SET container_id = (SELECT id FROM scfd.containers) WHERE container_id IS NULL;
UPDATE scfd.post_duplicates SET container_id = (SELECT id FROM scfd.containers) WHERE container_id IS NULL;
UPDATE scfd.post_embeddings SET container_id = (SELECT id FROM scfd.containers) WHERE container_id IS NULL;
UPDATE scfd.post_extractions SET container_id = (SELECT id FROM scfd.containers) WHERE container_id IS NULL;
UPDATE scfd.post_keep_apart SET container_id = (SELECT id FROM scfd.containers) WHERE container_id IS NULL;
UPDATE scfd.post_links SET container_id = (SELECT id FROM scfd.containers) WHERE container_id IS NULL;
UPDATE scfd.post_merges SET container_id = (SELECT id FROM scfd.containers) WHERE container_id IS NULL;
UPDATE scfd.post_revisions SET container_id = (SELECT id FROM scfd.containers) WHERE container_id IS NULL;
UPDATE scfd.post_tags SET container_id = (SELECT id FROM scfd.containers) WHERE container_id IS NULL;
UPDATE scfd.post_texts SET container_id = (SELECT id FROM scfd.containers) WHERE container_id IS NULL;
UPDATE scfd.post_work SET container_id = (SELECT id FROM scfd.containers) WHERE container_id IS NULL;
UPDATE scfd.posts SET container_id = (SELECT id FROM scfd.containers) WHERE container_id IS NULL;
UPDATE scfd.processing_results SET container_id = (SELECT id FROM scfd.containers) WHERE container_id IS NULL;
UPDATE scfd.runs SET container_id = (SELECT id FROM scfd.containers) WHERE container_id IS NULL;
UPDATE scfd.schedules SET container_id = (SELECT id FROM scfd.containers) WHERE container_id IS NULL;
UPDATE scfd.search_snapshots SET container_id = (SELECT id FROM scfd.containers) WHERE container_id IS NULL;
UPDATE scfd.source_groups SET container_id = (SELECT id FROM scfd.containers) WHERE container_id IS NULL;
UPDATE scfd.source_scopes SET container_id = (SELECT id FROM scfd.containers) WHERE container_id IS NULL;
UPDATE scfd.sources SET container_id = (SELECT id FROM scfd.containers) WHERE container_id IS NULL;
UPDATE scfd.subject_events SET container_id = (SELECT id FROM scfd.containers) WHERE container_id IS NULL;
UPDATE scfd.subject_flags SET container_id = (SELECT id FROM scfd.containers) WHERE container_id IS NULL;
UPDATE scfd.subject_keep_apart SET container_id = (SELECT id FROM scfd.containers) WHERE container_id IS NULL;
UPDATE scfd.subject_relations SET container_id = (SELECT id FROM scfd.containers) WHERE container_id IS NULL;
UPDATE scfd.subjects SET container_id = (SELECT id FROM scfd.containers) WHERE container_id IS NULL;
UPDATE scfd.subscriptions SET container_id = (SELECT id FROM scfd.containers) WHERE container_id IS NULL;
UPDATE scfd.usage SET container_id = (SELECT id FROM scfd.containers) WHERE container_id IS NULL AND (run_id IS NOT NULL OR work_item_id IS NOT NULL OR pipeline_id IS NOT NULL OR subscription_id IS NOT NULL);
UPDATE scfd.work_item SET container_id = (SELECT id FROM scfd.containers) WHERE container_id IS NULL;

ALTER TABLE scfd.captures ALTER COLUMN container_id SET NOT NULL;
ALTER TABLE scfd.discoveries ALTER COLUMN container_id SET NOT NULL;
ALTER TABLE scfd.discovery_scopes ALTER COLUMN container_id SET NOT NULL;
ALTER TABLE scfd.enumerations ALTER COLUMN container_id SET NOT NULL;
ALTER TABLE scfd.link_check_log ALTER COLUMN container_id SET NOT NULL;
ALTER TABLE scfd.link_events ALTER COLUMN container_id SET NOT NULL;
ALTER TABLE scfd.link_readings ALTER COLUMN container_id SET NOT NULL;
ALTER TABLE scfd.link_schedule ALTER COLUMN container_id SET NOT NULL;
ALTER TABLE scfd.pipelines ALTER COLUMN container_id SET NOT NULL;
ALTER TABLE scfd.post_duplicates ALTER COLUMN container_id SET NOT NULL;
ALTER TABLE scfd.post_embeddings ALTER COLUMN container_id SET NOT NULL;
ALTER TABLE scfd.post_extractions ALTER COLUMN container_id SET NOT NULL;
ALTER TABLE scfd.post_keep_apart ALTER COLUMN container_id SET NOT NULL;
ALTER TABLE scfd.post_links ALTER COLUMN container_id SET NOT NULL;
ALTER TABLE scfd.post_merges ALTER COLUMN container_id SET NOT NULL;
ALTER TABLE scfd.post_revisions ALTER COLUMN container_id SET NOT NULL;
ALTER TABLE scfd.post_tags ALTER COLUMN container_id SET NOT NULL;
ALTER TABLE scfd.post_texts ALTER COLUMN container_id SET NOT NULL;
ALTER TABLE scfd.post_work ALTER COLUMN container_id SET NOT NULL;
ALTER TABLE scfd.posts ALTER COLUMN container_id SET NOT NULL;
ALTER TABLE scfd.processing_results ALTER COLUMN container_id SET NOT NULL;
ALTER TABLE scfd.runs ALTER COLUMN container_id SET NOT NULL;
ALTER TABLE scfd.schedules ALTER COLUMN container_id SET NOT NULL;
ALTER TABLE scfd.search_snapshots ALTER COLUMN container_id SET NOT NULL;
ALTER TABLE scfd.source_groups ALTER COLUMN container_id SET NOT NULL;
ALTER TABLE scfd.source_scopes ALTER COLUMN container_id SET NOT NULL;
ALTER TABLE scfd.sources ALTER COLUMN container_id SET NOT NULL;
ALTER TABLE scfd.subject_events ALTER COLUMN container_id SET NOT NULL;
ALTER TABLE scfd.subject_flags ALTER COLUMN container_id SET NOT NULL;
ALTER TABLE scfd.subject_keep_apart ALTER COLUMN container_id SET NOT NULL;
ALTER TABLE scfd.subject_relations ALTER COLUMN container_id SET NOT NULL;
ALTER TABLE scfd.subjects ALTER COLUMN container_id SET NOT NULL;
ALTER TABLE scfd.subscriptions ALTER COLUMN container_id SET NOT NULL;
ALTER TABLE scfd.work_item ALTER COLUMN container_id SET NOT NULL;

-- the plain keys, foreign keys and indexes go; the container's come back
ALTER TABLE scfd.work_item DROP CONSTRAINT IF EXISTS fk_work_item_run;
ALTER TABLE scfd.work_item DROP CONSTRAINT IF EXISTS fk_work_item_pipeline;
ALTER TABLE scfd.subscriptions DROP CONSTRAINT IF EXISTS fk_subscriptions_pipeline;
ALTER TABLE scfd.subjects DROP CONSTRAINT IF EXISTS fk_subjects_merged_into;
ALTER TABLE scfd.subject_relations DROP CONSTRAINT IF EXISTS fk_subject_relations_subject;
ALTER TABLE scfd.subject_relations DROP CONSTRAINT IF EXISTS fk_subject_relations_post;
ALTER TABLE scfd.subject_keep_apart DROP CONSTRAINT IF EXISTS fk_subject_keep_apart_right;
ALTER TABLE scfd.subject_keep_apart DROP CONSTRAINT IF EXISTS fk_subject_keep_apart_left;
ALTER TABLE scfd.subject_flags DROP CONSTRAINT IF EXISTS fk_subject_flags_post;
ALTER TABLE scfd.subject_events DROP CONSTRAINT IF EXISTS fk_subject_events_subject;
ALTER TABLE scfd.sources DROP CONSTRAINT IF EXISTS fk_sources_group;
ALTER TABLE scfd.source_scopes DROP CONSTRAINT IF EXISTS fk_source_scopes_source;
ALTER TABLE scfd.schedules DROP CONSTRAINT IF EXISTS fk_schedules_pipeline;
ALTER TABLE scfd.runs DROP CONSTRAINT IF EXISTS fk_runs_pipeline;
ALTER TABLE scfd.processing_results DROP CONSTRAINT IF EXISTS processing_results_run_id_fkey;
ALTER TABLE scfd.processing_results DROP CONSTRAINT IF EXISTS processing_results_link_id_fkey;
ALTER TABLE scfd.posts DROP CONSTRAINT IF EXISTS fk_posts_merged_into;
ALTER TABLE scfd.post_work DROP CONSTRAINT IF EXISTS fk_post_work_post;
ALTER TABLE scfd.post_texts DROP CONSTRAINT IF EXISTS fk_post_texts_post;
ALTER TABLE scfd.post_tags DROP CONSTRAINT IF EXISTS fk_post_tags_post;
ALTER TABLE scfd.post_revisions DROP CONSTRAINT IF EXISTS fk_post_revisions_post;
ALTER TABLE scfd.post_merges DROP CONSTRAINT IF EXISTS post_merges_survivor_id_fkey;
ALTER TABLE scfd.post_merges DROP CONSTRAINT IF EXISTS post_merges_loser_id_fkey;
ALTER TABLE scfd.post_links DROP CONSTRAINT IF EXISTS fk_post_links_source;
ALTER TABLE scfd.post_links DROP CONSTRAINT IF EXISTS fk_post_links_post;
ALTER TABLE scfd.post_links DROP CONSTRAINT IF EXISTS fk_post_links_parent;
ALTER TABLE scfd.post_keep_apart DROP CONSTRAINT IF EXISTS post_keep_apart_right_post_id_fkey;
ALTER TABLE scfd.post_keep_apart DROP CONSTRAINT IF EXISTS post_keep_apart_left_post_id_fkey;
ALTER TABLE scfd.post_extractions DROP CONSTRAINT IF EXISTS fk_post_extractions_post;
ALTER TABLE scfd.post_embeddings DROP CONSTRAINT IF EXISTS post_embeddings_post_id_fkey;
ALTER TABLE scfd.post_duplicates DROP CONSTRAINT IF EXISTS fk_duplicates_reference;
ALTER TABLE scfd.post_duplicates DROP CONSTRAINT IF EXISTS fk_duplicates_copy;
ALTER TABLE scfd.pipelines DROP CONSTRAINT IF EXISTS fk_pipelines_source;
ALTER TABLE scfd.link_schedule DROP CONSTRAINT IF EXISTS fk_link_schedule_link;
ALTER TABLE scfd.link_readings DROP CONSTRAINT IF EXISTS fk_link_readings_link;
ALTER TABLE scfd.link_events DROP CONSTRAINT IF EXISTS fk_link_events_link;
ALTER TABLE scfd.link_check_log DROP CONSTRAINT IF EXISTS fk_link_check_log_link;
ALTER TABLE scfd.enumerations DROP CONSTRAINT IF EXISTS fk_enumerations_source;
ALTER TABLE scfd.enumerations DROP CONSTRAINT IF EXISTS fk_enumerations_run;
ALTER TABLE scfd.discovery_scopes DROP CONSTRAINT IF EXISTS discovery_scopes_pipeline_id_fkey;
ALTER TABLE scfd.discovery_scopes DROP CONSTRAINT IF EXISTS discovery_scopes_discovery_id_fkey;
ALTER TABLE scfd.discoveries DROP CONSTRAINT IF EXISTS discoveries_source_id_fkey;
ALTER TABLE scfd.discoveries DROP CONSTRAINT IF EXISTS discoveries_link_id_fkey;
ALTER TABLE scfd.subject_keep_apart DROP CONSTRAINT IF EXISTS pk_subject_keep_apart;
ALTER TABLE scfd.post_keep_apart DROP CONSTRAINT IF EXISTS post_keep_apart_pkey;
ALTER TABLE scfd.post_embeddings DROP CONSTRAINT IF EXISTS post_embeddings_pkey;
ALTER TABLE scfd.sources DROP CONSTRAINT IF EXISTS ux_sources_handle;
ALTER TABLE scfd.pipelines DROP CONSTRAINT IF EXISTS ux_pipelines_identity;
ALTER TABLE scfd.discoveries DROP CONSTRAINT IF EXISTS discoveries_source_id_external_key_key;
DROP INDEX IF EXISTS scfd.ix_discoveries_due;
DROP INDEX IF EXISTS scfd.ix_discoveries_published;
DROP INDEX IF EXISTS scfd.ix_link_events_at;
DROP INDEX IF EXISTS scfd.ix_duplicates_reference;
DROP INDEX IF EXISTS scfd.ix_links_duplicate_hash;
DROP INDEX IF EXISTS scfd.ix_post_links_origin_key;
DROP INDEX IF EXISTS scfd.ix_post_links_post;
DROP INDEX IF EXISTS scfd.ix_post_links_url_key;
DROP INDEX IF EXISTS scfd.ix_post_texts_norm_hash;
DROP INDEX IF EXISTS scfd.ix_posts_kind;
DROP INDEX IF EXISTS scfd.ix_posts_state;
DROP INDEX IF EXISTS scfd.ux_source_groups_name;
DROP INDEX IF EXISTS scfd.ix_subject_events_cursor;
DROP INDEX IF EXISTS scfd.ix_subject_relations_offer;
DROP INDEX IF EXISTS scfd.ix_subjects_open;

ALTER TABLE scfd.post_embeddings DROP CONSTRAINT IF EXISTS post_embeddings_pkey CASCADE;
ALTER TABLE scfd.post_embeddings ADD CONSTRAINT post_embeddings_pkey PRIMARY KEY (container_id, post_id);
ALTER TABLE scfd.post_keep_apart DROP CONSTRAINT IF EXISTS post_keep_apart_pkey CASCADE;
ALTER TABLE scfd.post_keep_apart ADD CONSTRAINT post_keep_apart_pkey PRIMARY KEY (container_id, left_post_id, right_post_id);
ALTER TABLE scfd.subject_keep_apart DROP CONSTRAINT IF EXISTS pk_subject_keep_apart CASCADE;
ALTER TABLE scfd.subject_keep_apart ADD CONSTRAINT pk_subject_keep_apart PRIMARY KEY (container_id, left_subject_id, right_subject_id);
ALTER TABLE scfd.discoveries DROP CONSTRAINT IF EXISTS discoveries_container_id_id_key CASCADE;
ALTER TABLE scfd.discoveries ADD CONSTRAINT discoveries_container_id_id_key UNIQUE (container_id, id);
ALTER TABLE scfd.discoveries DROP CONSTRAINT IF EXISTS discoveries_container_id_source_id_external_key_key CASCADE;
ALTER TABLE scfd.discoveries ADD CONSTRAINT discoveries_container_id_source_id_external_key_key UNIQUE (container_id, source_id, external_key);
ALTER TABLE scfd.pipelines DROP CONSTRAINT IF EXISTS ux_pipelines_container_id CASCADE;
ALTER TABLE scfd.pipelines ADD CONSTRAINT ux_pipelines_container_id UNIQUE (container_id, id);
ALTER TABLE scfd.pipelines DROP CONSTRAINT IF EXISTS ux_pipelines_identity CASCADE;
ALTER TABLE scfd.pipelines ADD CONSTRAINT ux_pipelines_identity UNIQUE (container_id, source_id, scope_key);
ALTER TABLE scfd.post_links DROP CONSTRAINT IF EXISTS ux_post_links_container_id CASCADE;
ALTER TABLE scfd.post_links ADD CONSTRAINT ux_post_links_container_id UNIQUE (container_id, id);
ALTER TABLE scfd.posts DROP CONSTRAINT IF EXISTS ux_posts_container_id CASCADE;
ALTER TABLE scfd.posts ADD CONSTRAINT ux_posts_container_id UNIQUE (container_id, id);
ALTER TABLE scfd.runs DROP CONSTRAINT IF EXISTS ux_runs_container_id CASCADE;
ALTER TABLE scfd.runs ADD CONSTRAINT ux_runs_container_id UNIQUE (container_id, id);
ALTER TABLE scfd.source_groups DROP CONSTRAINT IF EXISTS ux_source_groups_container_id CASCADE;
ALTER TABLE scfd.source_groups ADD CONSTRAINT ux_source_groups_container_id UNIQUE (container_id, id);
ALTER TABLE scfd.sources DROP CONSTRAINT IF EXISTS ux_sources_container_id CASCADE;
ALTER TABLE scfd.sources ADD CONSTRAINT ux_sources_container_id UNIQUE (container_id, id);
ALTER TABLE scfd.sources DROP CONSTRAINT IF EXISTS ux_sources_handle CASCADE;
ALTER TABLE scfd.sources ADD CONSTRAINT ux_sources_handle UNIQUE (container_id, family, handle);
ALTER TABLE scfd.subjects DROP CONSTRAINT IF EXISTS ux_subjects_container_id CASCADE;
ALTER TABLE scfd.subjects ADD CONSTRAINT ux_subjects_container_id UNIQUE (container_id, id);
ALTER TABLE scfd.discoveries DROP CONSTRAINT IF EXISTS discoveries_container_id_link_id_fkey;
ALTER TABLE scfd.discoveries ADD CONSTRAINT discoveries_container_id_link_id_fkey FOREIGN KEY (container_id, link_id) REFERENCES scfd.post_links(container_id, id);
ALTER TABLE scfd.discoveries DROP CONSTRAINT IF EXISTS discoveries_container_id_source_id_fkey;
ALTER TABLE scfd.discoveries ADD CONSTRAINT discoveries_container_id_source_id_fkey FOREIGN KEY (container_id, source_id) REFERENCES scfd.sources(container_id, id);
ALTER TABLE scfd.discovery_scopes DROP CONSTRAINT IF EXISTS discovery_scopes_container_id_discovery_id_fkey;
ALTER TABLE scfd.discovery_scopes ADD CONSTRAINT discovery_scopes_container_id_discovery_id_fkey FOREIGN KEY (container_id, discovery_id) REFERENCES scfd.discoveries(container_id, id) ON DELETE CASCADE;
ALTER TABLE scfd.discovery_scopes DROP CONSTRAINT IF EXISTS discovery_scopes_container_id_pipeline_id_fkey;
ALTER TABLE scfd.discovery_scopes ADD CONSTRAINT discovery_scopes_container_id_pipeline_id_fkey FOREIGN KEY (container_id, pipeline_id) REFERENCES scfd.pipelines(container_id, id) ON DELETE CASCADE;
ALTER TABLE scfd.enumerations DROP CONSTRAINT IF EXISTS fk_enumerations_run;
ALTER TABLE scfd.enumerations ADD CONSTRAINT fk_enumerations_run FOREIGN KEY (container_id, run_id) REFERENCES scfd.runs(container_id, id);
ALTER TABLE scfd.enumerations DROP CONSTRAINT IF EXISTS fk_enumerations_source;
ALTER TABLE scfd.enumerations ADD CONSTRAINT fk_enumerations_source FOREIGN KEY (container_id, source_id) REFERENCES scfd.sources(container_id, id);
ALTER TABLE scfd.link_check_log DROP CONSTRAINT IF EXISTS fk_link_check_log_link;
ALTER TABLE scfd.link_check_log ADD CONSTRAINT fk_link_check_log_link FOREIGN KEY (container_id, link_id) REFERENCES scfd.post_links(container_id, id) ON DELETE CASCADE;
ALTER TABLE scfd.link_events DROP CONSTRAINT IF EXISTS fk_link_events_link;
ALTER TABLE scfd.link_events ADD CONSTRAINT fk_link_events_link FOREIGN KEY (container_id, link_id) REFERENCES scfd.post_links(container_id, id) ON DELETE CASCADE;
ALTER TABLE scfd.link_readings DROP CONSTRAINT IF EXISTS fk_link_readings_link;
ALTER TABLE scfd.link_readings ADD CONSTRAINT fk_link_readings_link FOREIGN KEY (container_id, link_id) REFERENCES scfd.post_links(container_id, id) ON DELETE CASCADE;
ALTER TABLE scfd.link_schedule DROP CONSTRAINT IF EXISTS fk_link_schedule_link;
ALTER TABLE scfd.link_schedule ADD CONSTRAINT fk_link_schedule_link FOREIGN KEY (container_id, link_id) REFERENCES scfd.post_links(container_id, id) ON DELETE CASCADE;
ALTER TABLE scfd.pipelines DROP CONSTRAINT IF EXISTS fk_pipelines_source;
ALTER TABLE scfd.pipelines ADD CONSTRAINT fk_pipelines_source FOREIGN KEY (container_id, source_id) REFERENCES scfd.sources(container_id, id);
ALTER TABLE scfd.post_duplicates DROP CONSTRAINT IF EXISTS fk_duplicates_copy;
ALTER TABLE scfd.post_duplicates ADD CONSTRAINT fk_duplicates_copy FOREIGN KEY (container_id, link_id) REFERENCES scfd.post_links(container_id, id) ON DELETE CASCADE;
ALTER TABLE scfd.post_duplicates DROP CONSTRAINT IF EXISTS fk_duplicates_reference;
ALTER TABLE scfd.post_duplicates ADD CONSTRAINT fk_duplicates_reference FOREIGN KEY (container_id, reference_link_id) REFERENCES scfd.post_links(container_id, id) ON DELETE CASCADE;
ALTER TABLE scfd.post_embeddings DROP CONSTRAINT IF EXISTS post_embeddings_container_id_post_id_fkey;
ALTER TABLE scfd.post_embeddings ADD CONSTRAINT post_embeddings_container_id_post_id_fkey FOREIGN KEY (container_id, post_id) REFERENCES scfd.posts(container_id, id) ON DELETE CASCADE;
ALTER TABLE scfd.post_extractions DROP CONSTRAINT IF EXISTS fk_post_extractions_post;
ALTER TABLE scfd.post_extractions ADD CONSTRAINT fk_post_extractions_post FOREIGN KEY (container_id, post_id) REFERENCES scfd.posts(container_id, id) ON DELETE CASCADE;
ALTER TABLE scfd.post_keep_apart DROP CONSTRAINT IF EXISTS post_keep_apart_container_id_left_post_id_fkey;
ALTER TABLE scfd.post_keep_apart ADD CONSTRAINT post_keep_apart_container_id_left_post_id_fkey FOREIGN KEY (container_id, left_post_id) REFERENCES scfd.posts(container_id, id);
ALTER TABLE scfd.post_keep_apart DROP CONSTRAINT IF EXISTS post_keep_apart_container_id_right_post_id_fkey;
ALTER TABLE scfd.post_keep_apart ADD CONSTRAINT post_keep_apart_container_id_right_post_id_fkey FOREIGN KEY (container_id, right_post_id) REFERENCES scfd.posts(container_id, id);
ALTER TABLE scfd.post_links DROP CONSTRAINT IF EXISTS fk_post_links_parent;
ALTER TABLE scfd.post_links ADD CONSTRAINT fk_post_links_parent FOREIGN KEY (container_id, parent_link_id) REFERENCES scfd.post_links(container_id, id);
ALTER TABLE scfd.post_links DROP CONSTRAINT IF EXISTS fk_post_links_post;
ALTER TABLE scfd.post_links ADD CONSTRAINT fk_post_links_post FOREIGN KEY (container_id, post_id) REFERENCES scfd.posts(container_id, id);
ALTER TABLE scfd.post_links DROP CONSTRAINT IF EXISTS fk_post_links_source;
ALTER TABLE scfd.post_links ADD CONSTRAINT fk_post_links_source FOREIGN KEY (container_id, source_id) REFERENCES scfd.sources(container_id, id);
ALTER TABLE scfd.post_merges DROP CONSTRAINT IF EXISTS post_merges_container_id_fkey;
ALTER TABLE scfd.post_merges ADD CONSTRAINT post_merges_container_id_fkey FOREIGN KEY (container_id) REFERENCES scfd.containers(id);
ALTER TABLE scfd.post_merges DROP CONSTRAINT IF EXISTS post_merges_container_id_loser_id_fkey;
ALTER TABLE scfd.post_merges ADD CONSTRAINT post_merges_container_id_loser_id_fkey FOREIGN KEY (container_id, loser_id) REFERENCES scfd.posts(container_id, id);
ALTER TABLE scfd.post_merges DROP CONSTRAINT IF EXISTS post_merges_container_id_survivor_id_fkey;
ALTER TABLE scfd.post_merges ADD CONSTRAINT post_merges_container_id_survivor_id_fkey FOREIGN KEY (container_id, survivor_id) REFERENCES scfd.posts(container_id, id);
ALTER TABLE scfd.post_revisions DROP CONSTRAINT IF EXISTS fk_post_revisions_post;
ALTER TABLE scfd.post_revisions ADD CONSTRAINT fk_post_revisions_post FOREIGN KEY (container_id, post_id) REFERENCES scfd.posts(container_id, id) ON DELETE CASCADE;
ALTER TABLE scfd.post_tags DROP CONSTRAINT IF EXISTS fk_post_tags_post;
ALTER TABLE scfd.post_tags ADD CONSTRAINT fk_post_tags_post FOREIGN KEY (container_id, post_id) REFERENCES scfd.posts(container_id, id) ON DELETE CASCADE;
ALTER TABLE scfd.post_texts DROP CONSTRAINT IF EXISTS fk_post_texts_post;
ALTER TABLE scfd.post_texts ADD CONSTRAINT fk_post_texts_post FOREIGN KEY (container_id, post_id) REFERENCES scfd.posts(container_id, id) ON DELETE CASCADE;
ALTER TABLE scfd.post_work DROP CONSTRAINT IF EXISTS fk_post_work_post;
ALTER TABLE scfd.post_work ADD CONSTRAINT fk_post_work_post FOREIGN KEY (container_id, post_id) REFERENCES scfd.posts(container_id, id) ON DELETE CASCADE;
ALTER TABLE scfd.posts DROP CONSTRAINT IF EXISTS fk_posts_container;
ALTER TABLE scfd.posts ADD CONSTRAINT fk_posts_container FOREIGN KEY (container_id) REFERENCES scfd.containers(id);
ALTER TABLE scfd.posts DROP CONSTRAINT IF EXISTS fk_posts_merged_into;
ALTER TABLE scfd.posts ADD CONSTRAINT fk_posts_merged_into FOREIGN KEY (container_id, merged_into) REFERENCES scfd.posts(container_id, id);
ALTER TABLE scfd.processing_results DROP CONSTRAINT IF EXISTS processing_results_container_id_link_id_fkey;
ALTER TABLE scfd.processing_results ADD CONSTRAINT processing_results_container_id_link_id_fkey FOREIGN KEY (container_id, link_id) REFERENCES scfd.post_links(container_id, id);
ALTER TABLE scfd.processing_results DROP CONSTRAINT IF EXISTS processing_results_container_id_run_id_fkey;
ALTER TABLE scfd.processing_results ADD CONSTRAINT processing_results_container_id_run_id_fkey FOREIGN KEY (container_id, run_id) REFERENCES scfd.runs(container_id, id) ON DELETE CASCADE;
ALTER TABLE scfd.runs DROP CONSTRAINT IF EXISTS fk_runs_pipeline;
ALTER TABLE scfd.runs ADD CONSTRAINT fk_runs_pipeline FOREIGN KEY (container_id, pipeline_id) REFERENCES scfd.pipelines(container_id, id);
ALTER TABLE scfd.schedules DROP CONSTRAINT IF EXISTS fk_schedules_pipeline;
ALTER TABLE scfd.schedules ADD CONSTRAINT fk_schedules_pipeline FOREIGN KEY (container_id, pipeline_id) REFERENCES scfd.pipelines(container_id, id) ON DELETE CASCADE;
ALTER TABLE scfd.search_snapshots DROP CONSTRAINT IF EXISTS search_snapshots_container_id_fkey;
ALTER TABLE scfd.search_snapshots ADD CONSTRAINT search_snapshots_container_id_fkey FOREIGN KEY (container_id) REFERENCES scfd.containers(id) ON DELETE CASCADE;
ALTER TABLE scfd.source_groups DROP CONSTRAINT IF EXISTS fk_source_groups_container;
ALTER TABLE scfd.source_groups ADD CONSTRAINT fk_source_groups_container FOREIGN KEY (container_id) REFERENCES scfd.containers(id);
ALTER TABLE scfd.source_scopes DROP CONSTRAINT IF EXISTS fk_source_scopes_source;
ALTER TABLE scfd.source_scopes ADD CONSTRAINT fk_source_scopes_source FOREIGN KEY (container_id, source_id) REFERENCES scfd.sources(container_id, id) ON DELETE CASCADE;
ALTER TABLE scfd.sources DROP CONSTRAINT IF EXISTS fk_sources_container;
ALTER TABLE scfd.sources ADD CONSTRAINT fk_sources_container FOREIGN KEY (container_id) REFERENCES scfd.containers(id);
ALTER TABLE scfd.sources DROP CONSTRAINT IF EXISTS fk_sources_group;
ALTER TABLE scfd.sources ADD CONSTRAINT fk_sources_group FOREIGN KEY (container_id, group_id) REFERENCES scfd.source_groups(container_id, id);
ALTER TABLE scfd.subject_events DROP CONSTRAINT IF EXISTS fk_subject_events_subject;
ALTER TABLE scfd.subject_events ADD CONSTRAINT fk_subject_events_subject FOREIGN KEY (container_id, subject_id) REFERENCES scfd.subjects(container_id, id) ON DELETE CASCADE;
ALTER TABLE scfd.subject_flags DROP CONSTRAINT IF EXISTS fk_subject_flags_post;
ALTER TABLE scfd.subject_flags ADD CONSTRAINT fk_subject_flags_post FOREIGN KEY (container_id, post_id) REFERENCES scfd.posts(container_id, id) ON DELETE CASCADE;
ALTER TABLE scfd.subject_keep_apart DROP CONSTRAINT IF EXISTS fk_subject_keep_apart_left;
ALTER TABLE scfd.subject_keep_apart ADD CONSTRAINT fk_subject_keep_apart_left FOREIGN KEY (container_id, left_subject_id) REFERENCES scfd.subjects(container_id, id) ON DELETE CASCADE;
ALTER TABLE scfd.subject_keep_apart DROP CONSTRAINT IF EXISTS fk_subject_keep_apart_right;
ALTER TABLE scfd.subject_keep_apart ADD CONSTRAINT fk_subject_keep_apart_right FOREIGN KEY (container_id, right_subject_id) REFERENCES scfd.subjects(container_id, id) ON DELETE CASCADE;
ALTER TABLE scfd.subject_relations DROP CONSTRAINT IF EXISTS fk_subject_relations_post;
ALTER TABLE scfd.subject_relations ADD CONSTRAINT fk_subject_relations_post FOREIGN KEY (container_id, post_id) REFERENCES scfd.posts(container_id, id) ON DELETE CASCADE;
ALTER TABLE scfd.subject_relations DROP CONSTRAINT IF EXISTS fk_subject_relations_subject;
ALTER TABLE scfd.subject_relations ADD CONSTRAINT fk_subject_relations_subject FOREIGN KEY (container_id, subject_id) REFERENCES scfd.subjects(container_id, id) ON DELETE CASCADE;
ALTER TABLE scfd.subjects DROP CONSTRAINT IF EXISTS fk_subjects_container;
ALTER TABLE scfd.subjects ADD CONSTRAINT fk_subjects_container FOREIGN KEY (container_id) REFERENCES scfd.containers(id);
ALTER TABLE scfd.subjects DROP CONSTRAINT IF EXISTS fk_subjects_merged_into;
ALTER TABLE scfd.subjects ADD CONSTRAINT fk_subjects_merged_into FOREIGN KEY (container_id, merged_into) REFERENCES scfd.subjects(container_id, id);
ALTER TABLE scfd.subscriptions DROP CONSTRAINT IF EXISTS fk_subscriptions_container;
ALTER TABLE scfd.subscriptions ADD CONSTRAINT fk_subscriptions_container FOREIGN KEY (container_id) REFERENCES scfd.containers(id);
ALTER TABLE scfd.subscriptions DROP CONSTRAINT IF EXISTS fk_subscriptions_pipeline;
ALTER TABLE scfd.subscriptions ADD CONSTRAINT fk_subscriptions_pipeline FOREIGN KEY (container_id, pipeline_id) REFERENCES scfd.pipelines(container_id, id);
ALTER TABLE scfd.work_item DROP CONSTRAINT IF EXISTS fk_work_item_pipeline;
ALTER TABLE scfd.work_item ADD CONSTRAINT fk_work_item_pipeline FOREIGN KEY (container_id, pipeline_id) REFERENCES scfd.pipelines(container_id, id);
ALTER TABLE scfd.work_item DROP CONSTRAINT IF EXISTS fk_work_item_run;
ALTER TABLE scfd.work_item ADD CONSTRAINT fk_work_item_run FOREIGN KEY (container_id, run_id) REFERENCES scfd.runs(container_id, id) ON DELETE CASCADE;
CREATE INDEX IF NOT EXISTS ix_discoveries_due ON scfd.discoveries USING btree (container_id, source_id, next_detail_at, id) WHERE (detail_state = ANY (ARRAY['pending'::text, 'failed'::text]));
CREATE INDEX IF NOT EXISTS ix_discoveries_published ON scfd.discoveries USING btree (container_id, published_at DESC, id) WHERE (published_at IS NOT NULL);
CREATE INDEX IF NOT EXISTS ix_link_events_container ON scfd.link_events USING btree (container_id, at);
CREATE INDEX IF NOT EXISTS ix_duplicates_reference ON scfd.post_duplicates USING btree (container_id, reference_link_id);
CREATE INDEX IF NOT EXISTS ix_links_duplicate_hash ON scfd.post_links USING btree (container_id, latest_content_hash) WHERE ((retired_at IS NULL) AND (latest_content_hash IS NOT NULL));
CREATE INDEX IF NOT EXISTS ix_post_links_origin_key ON scfd.post_links USING btree (container_id, origin_key) WHERE (origin_key IS NOT NULL);
CREATE INDEX IF NOT EXISTS ix_post_links_post ON scfd.post_links USING btree (container_id, post_id);
CREATE INDEX IF NOT EXISTS ix_post_links_url_key ON scfd.post_links USING btree (container_id, url_key);
CREATE INDEX IF NOT EXISTS ix_post_texts_norm_hash ON scfd.post_texts USING btree (container_id, text_norm_hash) WHERE (text_norm_hash IS NOT NULL);
CREATE INDEX IF NOT EXISTS ix_posts_kind ON scfd.posts USING btree (container_id, kind, first_seen_at DESC);
CREATE INDEX IF NOT EXISTS ix_posts_state ON scfd.posts USING btree (container_id, state, state_since);
CREATE UNIQUE INDEX IF NOT EXISTS ux_source_groups_name ON scfd.source_groups USING btree (container_id, lower(name));
CREATE INDEX IF NOT EXISTS ix_subject_events_cursor ON scfd.subject_events USING btree (container_id, tx, id);
CREATE INDEX IF NOT EXISTS ix_subject_relations_offer ON scfd.subject_relations USING btree (container_id, ((offer ->> 'sourceId'::text)), ((offer ->> 'externalKey'::text))) WHERE (offer IS NOT NULL);
CREATE INDEX IF NOT EXISTS ix_subjects_open ON scfd.subjects USING btree (container_id, subject_type, last_seen_at DESC) WHERE (merged_into IS NULL);
CREATE INDEX IF NOT EXISTS ix_subscriptions_selectors ON scfd.subscriptions USING btree (container_id) WHERE ((kind = 'selector'::text) AND (state = 'active'::text));
