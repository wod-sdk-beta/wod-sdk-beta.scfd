-- Restores the column, constraint and index names 067 replaced; the rows stand. A rerun finds nothing left to do.

DO $$
DECLARE
    item record;
BEGIN
    FOR item IN
        SELECT * FROM (VALUES
            ('captures', 'is_logged_out', 'logged_out'),
            ('catalog_sources', 'is_turned_on', 'turned_on'),
            ('catalog_sources', 'updated_at', 'changed_at'),
            ('catalog_sources', 'updated_by', 'changed_by'),
            ('enumerations', 'is_complete', 'complete'),
            ('enumerations', 'is_guard_tripped', 'guard_tripped'),
            ('link_schedule', 'is_due', 'due'),
            ('pipelines', 'is_pinned', 'pinned'),
            ('post_work', 'is_explicit', 'explicit'),
            ('posts', 'is_verifiable', 'verifiable'),
            ('retention_policies', 'is_mandatory', 'mandatory'),
            ('runs', 'is_cancellation_requested', 'cancellation_requested'),
            ('runs', 'is_enumeration_complete', 'enumeration_complete'),
            ('schedules', 'is_enabled', 'enabled'),
            ('search_snapshots', 'is_candidate_limit_reached', 'candidate_limit_reached'),
            ('source_image_policy', 'is_singleton', 'singleton'),
            ('subject_occurrences', 'is_predicted', 'predicted'),
            ('subscription_selectors', 'updated_by', 'changed_by'),
            ('subscriptions', 'is_ai_wanted', 'wants_ai'),
            ('taxonomy_nodes', 'is_active', 'active'),
            ('taxonomy_nodes', 'is_extension', 'extension'),
            ('tenants', 'is_platform_credentials_allowed', 'platform_credentials_allowed')
        ) AS wanted(table_name, old_name, new_name)
    LOOP
        IF EXISTS (SELECT 1 FROM pg_attribute WHERE attrelid = ('scfd.' || item.table_name)::regclass
                AND attname = item.old_name AND NOT attisdropped) THEN
            EXECUTE format('ALTER TABLE scfd.%I RENAME COLUMN %I TO %I', item.table_name, item.old_name, item.new_name);
        END IF;
    END LOOP;

    FOR item IN
        SELECT * FROM (VALUES
            ('catalog_sources', 'ck_catalog_sources_updated_by', 'ck_catalog_sources_changed_by'),
            ('subscription_selectors', 'ck_subscription_selectors_updated_by', 'ck_subscription_selectors_changed_by'),
            ('subject_occurrences', 'ck_subject_occurrences_is_predicted', 'ck_subject_occurrences_predicted'),
            ('source_image_policy', 'source_image_policy_is_singleton_check', 'source_image_policy_singleton_check'),
            ('catalog_sources', 'catalog_sources_is_turned_on_not_null', 'catalog_sources_turned_on_not_null'),
            ('catalog_sources', 'catalog_sources_updated_at_not_null', 'catalog_sources_changed_at_not_null'),
            ('catalog_sources', 'catalog_sources_updated_by_not_null', 'catalog_sources_changed_by_not_null'),
            ('enumerations', 'enumerations_is_complete_not_null', 'enumerations_complete_not_null'),
            ('enumerations', 'enumerations_is_guard_tripped_not_null', 'enumerations_guard_tripped_not_null'),
            ('link_schedule', 'link_schedule_is_due_not_null', 'link_schedule_due_not_null'),
            ('pipelines', 'pipelines_is_pinned_not_null', 'pipelines_pinned_not_null'),
            ('post_work', 'post_work_is_explicit_not_null', 'post_work_explicit_not_null'),
            ('posts', 'posts_is_verifiable_not_null', 'posts_verifiable_not_null'),
            ('retention_policies', 'retention_policies_is_mandatory_not_null', 'retention_policies_mandatory_not_null'),
            ('runs', 'runs_is_cancellation_requested_not_null', 'runs_cancellation_requested_not_null'),
            ('runs', 'runs_is_enumeration_complete_not_null', 'runs_enumeration_complete_not_null'),
            ('schedules', 'schedules_is_enabled_not_null', 'schedules_enabled_not_null'),
            ('search_snapshots', 'search_snapshots_is_candidate_limit_reached_not_null', 'search_snapshots_candidate_limit_reached_not_null'),
            ('source_image_policy', 'source_image_policy_is_singleton_not_null', 'source_image_policy_singleton_not_null'),
            ('subject_occurrences', 'subject_occurrences_is_predicted_not_null', 'subject_occurrences_predicted_not_null'),
            ('subscriptions', 'subscriptions_is_ai_wanted_not_null', 'subscriptions_wants_ai_not_null'),
            ('taxonomy_nodes', 'taxonomy_nodes_is_active_not_null', 'taxonomy_nodes_active_not_null'),
            ('taxonomy_nodes', 'taxonomy_nodes_is_extension_not_null', 'taxonomy_nodes_extension_not_null'),
            ('tenants', 'tenants_is_platform_credentials_allowed_not_null', 'tenants_platform_credentials_allowed_not_null')
        ) AS wanted(table_name, old_name, new_name)
    LOOP
        IF EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = ('scfd.' || item.table_name)::regclass
                AND conname = item.old_name) THEN
            EXECUTE format('ALTER TABLE scfd.%I RENAME CONSTRAINT %I TO %I', item.table_name, item.old_name, item.new_name);
        END IF;
    END LOOP;
END
$$;

ALTER INDEX IF EXISTS scfd.ix_link_schedule_is_due RENAME TO ix_link_schedule_due;
