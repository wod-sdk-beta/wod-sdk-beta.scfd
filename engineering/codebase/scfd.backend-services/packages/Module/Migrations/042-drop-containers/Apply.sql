-- lint-allow: expand-only containers leave SCFD: one instance is one shared pool, so the table, every container_id column and every key, foreign key and index that held it go at once, and the release that runs it reads none of them
-- lint-allow: index-concurrently the release holds every table while it rebuilds the keys and indexes that named the container; old code reads container_id and cannot run beside it
-- lint-allow: constraint-not-valid the foreign keys are rebuilt validated: they keep the same rows linked, and the check is the migration's own proof
-- lint-allow: published-tables every table that held a container_id changes in this one cut-over, and the release that runs it reads the new shape only
-- 042-drop-containers: SCFD's data is one shared pool; a subscriber's feed is what its subscription targets (a channel with a filter) and no container partitions it (decision 2026-12-03).
--
--   - fails when scfd.containers holds more than one row: with one container the partition does nothing, with two it would
--     merge two owners' data into one pool
--   - drops scfd.containers and the container_id column of every table that carried it, with the foreign keys, unique
--     keys and indexes that named it; the three primary keys that held it (post_keep_apart, subject_keep_apart,
--     post_embeddings) are rebuilt without it and the other keys, foreign keys and indexes come back on their own columns
--   - the container's Residency, ExternalRef and EmbeddingsEnabled go with it; EmbeddingsEnabled becomes the instance
--     option Scfd:Embeddings:Enabled
--   - tenants stay: subscriptions.tenant_id, search_snapshots.tenant_id, usage.tenant_id and the API keys keep their link

DO $$
DECLARE
    container_count integer;
BEGIN
    IF to_regclass('scfd.containers') IS NOT NULL THEN
        SELECT count(*) INTO container_count FROM scfd.containers;
        IF container_count > 1 THEN
            RAISE EXCEPTION '042-drop-containers needs at most one row in scfd.containers, found %: merge or remove the extra containers first', container_count;
        END IF;
    END IF;
END $$;

-- foreign keys that name container_id or scfd.containers
ALTER TABLE scfd.discoveries DROP CONSTRAINT IF EXISTS discoveries_container_id_link_id_fkey;
ALTER TABLE scfd.discoveries DROP CONSTRAINT IF EXISTS discoveries_container_id_source_id_fkey;
ALTER TABLE scfd.discovery_scopes DROP CONSTRAINT IF EXISTS discovery_scopes_container_id_discovery_id_fkey;
ALTER TABLE scfd.discovery_scopes DROP CONSTRAINT IF EXISTS discovery_scopes_container_id_pipeline_id_fkey;
ALTER TABLE scfd.enumerations DROP CONSTRAINT IF EXISTS fk_enumerations_run;
ALTER TABLE scfd.enumerations DROP CONSTRAINT IF EXISTS fk_enumerations_source;
ALTER TABLE scfd.link_check_log DROP CONSTRAINT IF EXISTS fk_link_check_log_link;
ALTER TABLE scfd.link_events DROP CONSTRAINT IF EXISTS fk_link_events_link;
ALTER TABLE scfd.link_readings DROP CONSTRAINT IF EXISTS fk_link_readings_link;
ALTER TABLE scfd.link_schedule DROP CONSTRAINT IF EXISTS fk_link_schedule_link;
ALTER TABLE scfd.pipelines DROP CONSTRAINT IF EXISTS fk_pipelines_source;
ALTER TABLE scfd.post_duplicates DROP CONSTRAINT IF EXISTS fk_duplicates_copy;
ALTER TABLE scfd.post_duplicates DROP CONSTRAINT IF EXISTS fk_duplicates_reference;
ALTER TABLE scfd.post_embeddings DROP CONSTRAINT IF EXISTS post_embeddings_container_id_post_id_fkey;
ALTER TABLE scfd.post_extractions DROP CONSTRAINT IF EXISTS fk_post_extractions_post;
ALTER TABLE scfd.post_keep_apart DROP CONSTRAINT IF EXISTS post_keep_apart_container_id_left_post_id_fkey;
ALTER TABLE scfd.post_keep_apart DROP CONSTRAINT IF EXISTS post_keep_apart_container_id_right_post_id_fkey;
ALTER TABLE scfd.post_links DROP CONSTRAINT IF EXISTS fk_post_links_parent;
ALTER TABLE scfd.post_links DROP CONSTRAINT IF EXISTS fk_post_links_post;
ALTER TABLE scfd.post_links DROP CONSTRAINT IF EXISTS fk_post_links_source;
ALTER TABLE scfd.post_merges DROP CONSTRAINT IF EXISTS post_merges_container_id_fkey;
ALTER TABLE scfd.post_merges DROP CONSTRAINT IF EXISTS post_merges_container_id_loser_id_fkey;
ALTER TABLE scfd.post_merges DROP CONSTRAINT IF EXISTS post_merges_container_id_survivor_id_fkey;
ALTER TABLE scfd.post_revisions DROP CONSTRAINT IF EXISTS fk_post_revisions_post;
ALTER TABLE scfd.post_tags DROP CONSTRAINT IF EXISTS fk_post_tags_post;
ALTER TABLE scfd.post_texts DROP CONSTRAINT IF EXISTS fk_post_texts_post;
ALTER TABLE scfd.post_work DROP CONSTRAINT IF EXISTS fk_post_work_post;
ALTER TABLE scfd.posts DROP CONSTRAINT IF EXISTS fk_posts_container;
ALTER TABLE scfd.posts DROP CONSTRAINT IF EXISTS fk_posts_merged_into;
ALTER TABLE scfd.processing_results DROP CONSTRAINT IF EXISTS processing_results_container_id_link_id_fkey;
ALTER TABLE scfd.processing_results DROP CONSTRAINT IF EXISTS processing_results_container_id_run_id_fkey;
ALTER TABLE scfd.runs DROP CONSTRAINT IF EXISTS fk_runs_pipeline;
ALTER TABLE scfd.schedules DROP CONSTRAINT IF EXISTS fk_schedules_pipeline;
ALTER TABLE scfd.search_snapshots DROP CONSTRAINT IF EXISTS search_snapshots_container_id_fkey;
ALTER TABLE scfd.source_groups DROP CONSTRAINT IF EXISTS fk_source_groups_container;
ALTER TABLE scfd.source_scopes DROP CONSTRAINT IF EXISTS fk_source_scopes_source;
ALTER TABLE scfd.sources DROP CONSTRAINT IF EXISTS fk_sources_container;
ALTER TABLE scfd.sources DROP CONSTRAINT IF EXISTS fk_sources_group;
ALTER TABLE scfd.subject_events DROP CONSTRAINT IF EXISTS fk_subject_events_subject;
ALTER TABLE scfd.subject_flags DROP CONSTRAINT IF EXISTS fk_subject_flags_post;
ALTER TABLE scfd.subject_keep_apart DROP CONSTRAINT IF EXISTS fk_subject_keep_apart_left;
ALTER TABLE scfd.subject_keep_apart DROP CONSTRAINT IF EXISTS fk_subject_keep_apart_right;
ALTER TABLE scfd.subject_relations DROP CONSTRAINT IF EXISTS fk_subject_relations_post;
ALTER TABLE scfd.subject_relations DROP CONSTRAINT IF EXISTS fk_subject_relations_subject;
ALTER TABLE scfd.subjects DROP CONSTRAINT IF EXISTS fk_subjects_container;
ALTER TABLE scfd.subjects DROP CONSTRAINT IF EXISTS fk_subjects_merged_into;
ALTER TABLE scfd.subscriptions DROP CONSTRAINT IF EXISTS fk_subscriptions_container;
ALTER TABLE scfd.subscriptions DROP CONSTRAINT IF EXISTS fk_subscriptions_pipeline;
ALTER TABLE scfd.work_item DROP CONSTRAINT IF EXISTS fk_work_item_pipeline;
ALTER TABLE scfd.work_item DROP CONSTRAINT IF EXISTS fk_work_item_run;

-- keys and indexes that name container_id
ALTER TABLE scfd.discoveries DROP CONSTRAINT IF EXISTS discoveries_container_id_id_key;
ALTER TABLE scfd.discoveries DROP CONSTRAINT IF EXISTS discoveries_container_id_source_id_external_key_key;
ALTER TABLE scfd.pipelines DROP CONSTRAINT IF EXISTS ux_pipelines_container_id;
ALTER TABLE scfd.pipelines DROP CONSTRAINT IF EXISTS ux_pipelines_identity;
ALTER TABLE scfd.post_links DROP CONSTRAINT IF EXISTS ux_post_links_container_id;
ALTER TABLE scfd.posts DROP CONSTRAINT IF EXISTS ux_posts_container_id;
ALTER TABLE scfd.runs DROP CONSTRAINT IF EXISTS ux_runs_container_id;
ALTER TABLE scfd.source_groups DROP CONSTRAINT IF EXISTS ux_source_groups_container_id;
ALTER TABLE scfd.sources DROP CONSTRAINT IF EXISTS ux_sources_container_id;
ALTER TABLE scfd.sources DROP CONSTRAINT IF EXISTS ux_sources_handle;
ALTER TABLE scfd.subjects DROP CONSTRAINT IF EXISTS ux_subjects_container_id;
ALTER TABLE scfd.post_embeddings DROP CONSTRAINT IF EXISTS post_embeddings_pkey;
ALTER TABLE scfd.post_keep_apart DROP CONSTRAINT IF EXISTS post_keep_apart_pkey;
ALTER TABLE scfd.subject_keep_apart DROP CONSTRAINT IF EXISTS pk_subject_keep_apart;
DROP INDEX IF EXISTS scfd.ix_discoveries_due;
DROP INDEX IF EXISTS scfd.ix_discoveries_published;
DROP INDEX IF EXISTS scfd.ix_link_events_container;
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
DROP INDEX IF EXISTS scfd.ix_subscriptions_selectors;

-- the column
ALTER TABLE scfd.captures DROP COLUMN IF EXISTS container_id;
ALTER TABLE scfd.discoveries DROP COLUMN IF EXISTS container_id;
ALTER TABLE scfd.discovery_scopes DROP COLUMN IF EXISTS container_id;
ALTER TABLE scfd.enumerations DROP COLUMN IF EXISTS container_id;
ALTER TABLE scfd.link_check_log DROP COLUMN IF EXISTS container_id;
ALTER TABLE scfd.link_events DROP COLUMN IF EXISTS container_id;
ALTER TABLE scfd.link_readings DROP COLUMN IF EXISTS container_id;
ALTER TABLE scfd.link_schedule DROP COLUMN IF EXISTS container_id;
ALTER TABLE scfd.pipelines DROP COLUMN IF EXISTS container_id;
ALTER TABLE scfd.post_duplicates DROP COLUMN IF EXISTS container_id;
ALTER TABLE scfd.post_embeddings DROP COLUMN IF EXISTS container_id;
ALTER TABLE scfd.post_extractions DROP COLUMN IF EXISTS container_id;
ALTER TABLE scfd.post_keep_apart DROP COLUMN IF EXISTS container_id;
ALTER TABLE scfd.post_links DROP COLUMN IF EXISTS container_id;
ALTER TABLE scfd.post_merges DROP COLUMN IF EXISTS container_id;
ALTER TABLE scfd.post_revisions DROP COLUMN IF EXISTS container_id;
ALTER TABLE scfd.post_tags DROP COLUMN IF EXISTS container_id;
ALTER TABLE scfd.post_texts DROP COLUMN IF EXISTS container_id;
ALTER TABLE scfd.post_work DROP COLUMN IF EXISTS container_id;
ALTER TABLE scfd.posts DROP COLUMN IF EXISTS container_id;
ALTER TABLE scfd.processing_results DROP COLUMN IF EXISTS container_id;
ALTER TABLE scfd.runs DROP COLUMN IF EXISTS container_id;
ALTER TABLE scfd.schedules DROP COLUMN IF EXISTS container_id;
ALTER TABLE scfd.search_snapshots DROP COLUMN IF EXISTS container_id;
ALTER TABLE scfd.source_groups DROP COLUMN IF EXISTS container_id;
ALTER TABLE scfd.source_scopes DROP COLUMN IF EXISTS container_id;
ALTER TABLE scfd.sources DROP COLUMN IF EXISTS container_id;
ALTER TABLE scfd.subject_events DROP COLUMN IF EXISTS container_id;
ALTER TABLE scfd.subject_flags DROP COLUMN IF EXISTS container_id;
ALTER TABLE scfd.subject_keep_apart DROP COLUMN IF EXISTS container_id;
ALTER TABLE scfd.subject_relations DROP COLUMN IF EXISTS container_id;
ALTER TABLE scfd.subjects DROP COLUMN IF EXISTS container_id;
ALTER TABLE scfd.subscriptions DROP COLUMN IF EXISTS container_id;
ALTER TABLE scfd.usage DROP COLUMN IF EXISTS container_id;
ALTER TABLE scfd.work_item DROP COLUMN IF EXISTS container_id;

-- keys and indexes without it
ALTER TABLE scfd.discoveries DROP CONSTRAINT IF EXISTS discoveries_source_id_external_key_key;
ALTER TABLE scfd.discoveries ADD CONSTRAINT discoveries_source_id_external_key_key UNIQUE (source_id, external_key);
ALTER TABLE scfd.pipelines DROP CONSTRAINT IF EXISTS ux_pipelines_identity;
ALTER TABLE scfd.pipelines ADD CONSTRAINT ux_pipelines_identity UNIQUE (source_id, scope_key);
ALTER TABLE scfd.sources DROP CONSTRAINT IF EXISTS ux_sources_handle;
ALTER TABLE scfd.sources ADD CONSTRAINT ux_sources_handle UNIQUE (family, handle);
ALTER TABLE scfd.post_embeddings DROP CONSTRAINT IF EXISTS post_embeddings_pkey;
ALTER TABLE scfd.post_embeddings ADD CONSTRAINT post_embeddings_pkey PRIMARY KEY (post_id);
ALTER TABLE scfd.post_keep_apart DROP CONSTRAINT IF EXISTS post_keep_apart_pkey;
ALTER TABLE scfd.post_keep_apart ADD CONSTRAINT post_keep_apart_pkey PRIMARY KEY (left_post_id, right_post_id);
ALTER TABLE scfd.subject_keep_apart DROP CONSTRAINT IF EXISTS pk_subject_keep_apart;
ALTER TABLE scfd.subject_keep_apart ADD CONSTRAINT pk_subject_keep_apart PRIMARY KEY (left_subject_id, right_subject_id);
CREATE INDEX IF NOT EXISTS ix_discoveries_due ON scfd.discoveries USING btree (source_id, next_detail_at, id) WHERE (detail_state = ANY (ARRAY['pending'::text, 'failed'::text]));
CREATE INDEX IF NOT EXISTS ix_discoveries_published ON scfd.discoveries USING btree (published_at DESC, id) WHERE (published_at IS NOT NULL);
CREATE INDEX IF NOT EXISTS ix_link_events_at ON scfd.link_events USING btree (at);
CREATE INDEX IF NOT EXISTS ix_duplicates_reference ON scfd.post_duplicates USING btree (reference_link_id);
CREATE INDEX IF NOT EXISTS ix_links_duplicate_hash ON scfd.post_links USING btree (latest_content_hash) WHERE ((retired_at IS NULL) AND (latest_content_hash IS NOT NULL));
CREATE INDEX IF NOT EXISTS ix_post_links_origin_key ON scfd.post_links USING btree (origin_key) WHERE (origin_key IS NOT NULL);
CREATE INDEX IF NOT EXISTS ix_post_links_post ON scfd.post_links USING btree (post_id);
CREATE INDEX IF NOT EXISTS ix_post_links_url_key ON scfd.post_links USING btree (url_key);
CREATE INDEX IF NOT EXISTS ix_post_texts_norm_hash ON scfd.post_texts USING btree (text_norm_hash) WHERE (text_norm_hash IS NOT NULL);
CREATE INDEX IF NOT EXISTS ix_posts_kind ON scfd.posts USING btree (kind, first_seen_at DESC);
CREATE INDEX IF NOT EXISTS ix_posts_state ON scfd.posts USING btree (state, state_since);
CREATE UNIQUE INDEX IF NOT EXISTS ux_source_groups_name ON scfd.source_groups USING btree (lower(name));
CREATE INDEX IF NOT EXISTS ix_subject_events_cursor ON scfd.subject_events USING btree (tx, id);
CREATE INDEX IF NOT EXISTS ix_subject_relations_offer ON scfd.subject_relations USING btree (((offer ->> 'sourceId'::text)), ((offer ->> 'externalKey'::text))) WHERE (offer IS NOT NULL);
CREATE INDEX IF NOT EXISTS ix_subjects_open ON scfd.subjects USING btree (subject_type, last_seen_at DESC) WHERE (merged_into IS NULL);

-- foreign keys on the plain keys
ALTER TABLE scfd.discoveries DROP CONSTRAINT IF EXISTS discoveries_link_id_fkey;
ALTER TABLE scfd.discoveries ADD CONSTRAINT discoveries_link_id_fkey FOREIGN KEY (link_id) REFERENCES scfd.post_links(id);
ALTER TABLE scfd.discoveries DROP CONSTRAINT IF EXISTS discoveries_source_id_fkey;
ALTER TABLE scfd.discoveries ADD CONSTRAINT discoveries_source_id_fkey FOREIGN KEY (source_id) REFERENCES scfd.sources(id);
ALTER TABLE scfd.discovery_scopes DROP CONSTRAINT IF EXISTS discovery_scopes_discovery_id_fkey;
ALTER TABLE scfd.discovery_scopes ADD CONSTRAINT discovery_scopes_discovery_id_fkey FOREIGN KEY (discovery_id) REFERENCES scfd.discoveries(id) ON DELETE CASCADE;
ALTER TABLE scfd.discovery_scopes DROP CONSTRAINT IF EXISTS discovery_scopes_pipeline_id_fkey;
ALTER TABLE scfd.discovery_scopes ADD CONSTRAINT discovery_scopes_pipeline_id_fkey FOREIGN KEY (pipeline_id) REFERENCES scfd.pipelines(id) ON DELETE CASCADE;
ALTER TABLE scfd.enumerations DROP CONSTRAINT IF EXISTS fk_enumerations_run;
ALTER TABLE scfd.enumerations ADD CONSTRAINT fk_enumerations_run FOREIGN KEY (run_id) REFERENCES scfd.runs(id);
ALTER TABLE scfd.enumerations DROP CONSTRAINT IF EXISTS fk_enumerations_source;
ALTER TABLE scfd.enumerations ADD CONSTRAINT fk_enumerations_source FOREIGN KEY (source_id) REFERENCES scfd.sources(id);
ALTER TABLE scfd.link_check_log DROP CONSTRAINT IF EXISTS fk_link_check_log_link;
ALTER TABLE scfd.link_check_log ADD CONSTRAINT fk_link_check_log_link FOREIGN KEY (link_id) REFERENCES scfd.post_links(id) ON DELETE CASCADE;
ALTER TABLE scfd.link_events DROP CONSTRAINT IF EXISTS fk_link_events_link;
ALTER TABLE scfd.link_events ADD CONSTRAINT fk_link_events_link FOREIGN KEY (link_id) REFERENCES scfd.post_links(id) ON DELETE CASCADE;
ALTER TABLE scfd.link_readings DROP CONSTRAINT IF EXISTS fk_link_readings_link;
ALTER TABLE scfd.link_readings ADD CONSTRAINT fk_link_readings_link FOREIGN KEY (link_id) REFERENCES scfd.post_links(id) ON DELETE CASCADE;
ALTER TABLE scfd.link_schedule DROP CONSTRAINT IF EXISTS fk_link_schedule_link;
ALTER TABLE scfd.link_schedule ADD CONSTRAINT fk_link_schedule_link FOREIGN KEY (link_id) REFERENCES scfd.post_links(id) ON DELETE CASCADE;
ALTER TABLE scfd.pipelines DROP CONSTRAINT IF EXISTS fk_pipelines_source;
ALTER TABLE scfd.pipelines ADD CONSTRAINT fk_pipelines_source FOREIGN KEY (source_id) REFERENCES scfd.sources(id);
ALTER TABLE scfd.post_duplicates DROP CONSTRAINT IF EXISTS fk_duplicates_copy;
ALTER TABLE scfd.post_duplicates ADD CONSTRAINT fk_duplicates_copy FOREIGN KEY (link_id) REFERENCES scfd.post_links(id) ON DELETE CASCADE;
ALTER TABLE scfd.post_duplicates DROP CONSTRAINT IF EXISTS fk_duplicates_reference;
ALTER TABLE scfd.post_duplicates ADD CONSTRAINT fk_duplicates_reference FOREIGN KEY (reference_link_id) REFERENCES scfd.post_links(id) ON DELETE CASCADE;
ALTER TABLE scfd.post_embeddings DROP CONSTRAINT IF EXISTS post_embeddings_post_id_fkey;
ALTER TABLE scfd.post_embeddings ADD CONSTRAINT post_embeddings_post_id_fkey FOREIGN KEY (post_id) REFERENCES scfd.posts(id) ON DELETE CASCADE;
ALTER TABLE scfd.post_extractions DROP CONSTRAINT IF EXISTS fk_post_extractions_post;
ALTER TABLE scfd.post_extractions ADD CONSTRAINT fk_post_extractions_post FOREIGN KEY (post_id) REFERENCES scfd.posts(id) ON DELETE CASCADE;
ALTER TABLE scfd.post_keep_apart DROP CONSTRAINT IF EXISTS post_keep_apart_left_post_id_fkey;
ALTER TABLE scfd.post_keep_apart ADD CONSTRAINT post_keep_apart_left_post_id_fkey FOREIGN KEY (left_post_id) REFERENCES scfd.posts(id);
ALTER TABLE scfd.post_keep_apart DROP CONSTRAINT IF EXISTS post_keep_apart_right_post_id_fkey;
ALTER TABLE scfd.post_keep_apart ADD CONSTRAINT post_keep_apart_right_post_id_fkey FOREIGN KEY (right_post_id) REFERENCES scfd.posts(id);
ALTER TABLE scfd.post_links DROP CONSTRAINT IF EXISTS fk_post_links_parent;
ALTER TABLE scfd.post_links ADD CONSTRAINT fk_post_links_parent FOREIGN KEY (parent_link_id) REFERENCES scfd.post_links(id);
ALTER TABLE scfd.post_links DROP CONSTRAINT IF EXISTS fk_post_links_post;
ALTER TABLE scfd.post_links ADD CONSTRAINT fk_post_links_post FOREIGN KEY (post_id) REFERENCES scfd.posts(id);
ALTER TABLE scfd.post_links DROP CONSTRAINT IF EXISTS fk_post_links_source;
ALTER TABLE scfd.post_links ADD CONSTRAINT fk_post_links_source FOREIGN KEY (source_id) REFERENCES scfd.sources(id);
ALTER TABLE scfd.post_merges DROP CONSTRAINT IF EXISTS post_merges_loser_id_fkey;
ALTER TABLE scfd.post_merges ADD CONSTRAINT post_merges_loser_id_fkey FOREIGN KEY (loser_id) REFERENCES scfd.posts(id);
ALTER TABLE scfd.post_merges DROP CONSTRAINT IF EXISTS post_merges_survivor_id_fkey;
ALTER TABLE scfd.post_merges ADD CONSTRAINT post_merges_survivor_id_fkey FOREIGN KEY (survivor_id) REFERENCES scfd.posts(id);
ALTER TABLE scfd.post_revisions DROP CONSTRAINT IF EXISTS fk_post_revisions_post;
ALTER TABLE scfd.post_revisions ADD CONSTRAINT fk_post_revisions_post FOREIGN KEY (post_id) REFERENCES scfd.posts(id) ON DELETE CASCADE;
ALTER TABLE scfd.post_tags DROP CONSTRAINT IF EXISTS fk_post_tags_post;
ALTER TABLE scfd.post_tags ADD CONSTRAINT fk_post_tags_post FOREIGN KEY (post_id) REFERENCES scfd.posts(id) ON DELETE CASCADE;
ALTER TABLE scfd.post_texts DROP CONSTRAINT IF EXISTS fk_post_texts_post;
ALTER TABLE scfd.post_texts ADD CONSTRAINT fk_post_texts_post FOREIGN KEY (post_id) REFERENCES scfd.posts(id) ON DELETE CASCADE;
ALTER TABLE scfd.post_work DROP CONSTRAINT IF EXISTS fk_post_work_post;
ALTER TABLE scfd.post_work ADD CONSTRAINT fk_post_work_post FOREIGN KEY (post_id) REFERENCES scfd.posts(id) ON DELETE CASCADE;
ALTER TABLE scfd.posts DROP CONSTRAINT IF EXISTS fk_posts_merged_into;
ALTER TABLE scfd.posts ADD CONSTRAINT fk_posts_merged_into FOREIGN KEY (merged_into) REFERENCES scfd.posts(id);
ALTER TABLE scfd.processing_results DROP CONSTRAINT IF EXISTS processing_results_link_id_fkey;
ALTER TABLE scfd.processing_results ADD CONSTRAINT processing_results_link_id_fkey FOREIGN KEY (link_id) REFERENCES scfd.post_links(id);
ALTER TABLE scfd.processing_results DROP CONSTRAINT IF EXISTS processing_results_run_id_fkey;
ALTER TABLE scfd.processing_results ADD CONSTRAINT processing_results_run_id_fkey FOREIGN KEY (run_id) REFERENCES scfd.runs(id) ON DELETE CASCADE;
ALTER TABLE scfd.runs DROP CONSTRAINT IF EXISTS fk_runs_pipeline;
ALTER TABLE scfd.runs ADD CONSTRAINT fk_runs_pipeline FOREIGN KEY (pipeline_id) REFERENCES scfd.pipelines(id);
ALTER TABLE scfd.schedules DROP CONSTRAINT IF EXISTS fk_schedules_pipeline;
ALTER TABLE scfd.schedules ADD CONSTRAINT fk_schedules_pipeline FOREIGN KEY (pipeline_id) REFERENCES scfd.pipelines(id) ON DELETE CASCADE;
ALTER TABLE scfd.source_scopes DROP CONSTRAINT IF EXISTS fk_source_scopes_source;
ALTER TABLE scfd.source_scopes ADD CONSTRAINT fk_source_scopes_source FOREIGN KEY (source_id) REFERENCES scfd.sources(id) ON DELETE CASCADE;
ALTER TABLE scfd.sources DROP CONSTRAINT IF EXISTS fk_sources_group;
ALTER TABLE scfd.sources ADD CONSTRAINT fk_sources_group FOREIGN KEY (group_id) REFERENCES scfd.source_groups(id);
ALTER TABLE scfd.subject_events DROP CONSTRAINT IF EXISTS fk_subject_events_subject;
ALTER TABLE scfd.subject_events ADD CONSTRAINT fk_subject_events_subject FOREIGN KEY (subject_id) REFERENCES scfd.subjects(id) ON DELETE CASCADE;
ALTER TABLE scfd.subject_flags DROP CONSTRAINT IF EXISTS fk_subject_flags_post;
ALTER TABLE scfd.subject_flags ADD CONSTRAINT fk_subject_flags_post FOREIGN KEY (post_id) REFERENCES scfd.posts(id) ON DELETE CASCADE;
ALTER TABLE scfd.subject_keep_apart DROP CONSTRAINT IF EXISTS fk_subject_keep_apart_left;
ALTER TABLE scfd.subject_keep_apart ADD CONSTRAINT fk_subject_keep_apart_left FOREIGN KEY (left_subject_id) REFERENCES scfd.subjects(id) ON DELETE CASCADE;
ALTER TABLE scfd.subject_keep_apart DROP CONSTRAINT IF EXISTS fk_subject_keep_apart_right;
ALTER TABLE scfd.subject_keep_apart ADD CONSTRAINT fk_subject_keep_apart_right FOREIGN KEY (right_subject_id) REFERENCES scfd.subjects(id) ON DELETE CASCADE;
ALTER TABLE scfd.subject_relations DROP CONSTRAINT IF EXISTS fk_subject_relations_post;
ALTER TABLE scfd.subject_relations ADD CONSTRAINT fk_subject_relations_post FOREIGN KEY (post_id) REFERENCES scfd.posts(id) ON DELETE CASCADE;
ALTER TABLE scfd.subject_relations DROP CONSTRAINT IF EXISTS fk_subject_relations_subject;
ALTER TABLE scfd.subject_relations ADD CONSTRAINT fk_subject_relations_subject FOREIGN KEY (subject_id) REFERENCES scfd.subjects(id) ON DELETE CASCADE;
ALTER TABLE scfd.subjects DROP CONSTRAINT IF EXISTS fk_subjects_merged_into;
ALTER TABLE scfd.subjects ADD CONSTRAINT fk_subjects_merged_into FOREIGN KEY (merged_into) REFERENCES scfd.subjects(id);
ALTER TABLE scfd.subscriptions DROP CONSTRAINT IF EXISTS fk_subscriptions_pipeline;
ALTER TABLE scfd.subscriptions ADD CONSTRAINT fk_subscriptions_pipeline FOREIGN KEY (pipeline_id) REFERENCES scfd.pipelines(id);
ALTER TABLE scfd.work_item DROP CONSTRAINT IF EXISTS fk_work_item_pipeline;
ALTER TABLE scfd.work_item ADD CONSTRAINT fk_work_item_pipeline FOREIGN KEY (pipeline_id) REFERENCES scfd.pipelines(id);
ALTER TABLE scfd.work_item DROP CONSTRAINT IF EXISTS fk_work_item_run;
ALTER TABLE scfd.work_item ADD CONSTRAINT fk_work_item_run FOREIGN KEY (run_id) REFERENCES scfd.runs(id) ON DELETE CASCADE;

DROP TABLE IF EXISTS scfd.containers;
