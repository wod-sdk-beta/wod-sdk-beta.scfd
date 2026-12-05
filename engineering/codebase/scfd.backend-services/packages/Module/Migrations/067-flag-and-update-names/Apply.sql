-- lint-allow: expand-only a rename with no external users: the release that runs it reads only the new names
-- 067-flag-and-update-names: a boolean column reads as a predicate (is_*) and an audit column says updated, never
-- changed. Renames those columns, with the constraints and the index named after them. The rows stand; no stored
-- document is keyed by a column name. A rerun finds nothing left to do
-- (docs: packages/Module/Migrations/migrations.md § Schema).

DO $$
DECLARE
    item record;
BEGIN
    FOR item IN
        SELECT * FROM (VALUES
            ('captures', 'logged_out', 'is_logged_out'),
            ('catalog_sources', 'turned_on', 'is_turned_on'),
            ('catalog_sources', 'changed_at', 'updated_at'),
            ('catalog_sources', 'changed_by', 'updated_by'),
            ('enumerations', 'complete', 'is_complete'),
            ('enumerations', 'guard_tripped', 'is_guard_tripped'),
            ('link_schedule', 'due', 'is_due'),
            ('pipelines', 'pinned', 'is_pinned'),
            ('post_work', 'explicit', 'is_explicit'),
            ('posts', 'verifiable', 'is_verifiable'),
            ('retention_policies', 'mandatory', 'is_mandatory'),
            ('runs', 'cancellation_requested', 'is_cancellation_requested'),
            ('runs', 'enumeration_complete', 'is_enumeration_complete'),
            ('schedules', 'enabled', 'is_enabled'),
            ('search_snapshots', 'candidate_limit_reached', 'is_candidate_limit_reached'),
            ('source_image_policy', 'singleton', 'is_singleton'),
            ('subject_occurrences', 'predicted', 'is_predicted'),
            ('subscription_selectors', 'changed_by', 'updated_by'),
            ('subscriptions', 'wants_ai', 'is_ai_wanted'),
            ('taxonomy_nodes', 'active', 'is_active'),
            ('taxonomy_nodes', 'extension', 'is_extension'),
            ('tenants', 'platform_credentials_allowed', 'is_platform_credentials_allowed')
        ) AS wanted(table_name, old_name, new_name)
    LOOP
        IF EXISTS (SELECT 1 FROM pg_attribute WHERE attrelid = ('scfd.' || item.table_name)::regclass
                AND attname = item.old_name AND NOT attisdropped) THEN
            EXECUTE format('ALTER TABLE scfd.%I RENAME COLUMN %I TO %I', item.table_name, item.old_name, item.new_name);
        END IF;
    END LOOP;

    FOR item IN
        SELECT * FROM (VALUES
            ('catalog_sources', 'ck_catalog_sources_changed_by', 'ck_catalog_sources_updated_by'),
            ('subscription_selectors', 'ck_subscription_selectors_changed_by', 'ck_subscription_selectors_updated_by'),
            ('subject_occurrences', 'ck_subject_occurrences_predicted', 'ck_subject_occurrences_is_predicted'),
            ('source_image_policy', 'source_image_policy_singleton_check', 'source_image_policy_is_singleton_check'),
            ('catalog_sources', 'catalog_sources_turned_on_not_null', 'catalog_sources_is_turned_on_not_null'),
            ('catalog_sources', 'catalog_sources_changed_at_not_null', 'catalog_sources_updated_at_not_null'),
            ('catalog_sources', 'catalog_sources_changed_by_not_null', 'catalog_sources_updated_by_not_null'),
            ('enumerations', 'enumerations_complete_not_null', 'enumerations_is_complete_not_null'),
            ('enumerations', 'enumerations_guard_tripped_not_null', 'enumerations_is_guard_tripped_not_null'),
            ('link_schedule', 'link_schedule_due_not_null', 'link_schedule_is_due_not_null'),
            ('pipelines', 'pipelines_pinned_not_null', 'pipelines_is_pinned_not_null'),
            ('post_work', 'post_work_explicit_not_null', 'post_work_is_explicit_not_null'),
            ('posts', 'posts_verifiable_not_null', 'posts_is_verifiable_not_null'),
            ('retention_policies', 'retention_policies_mandatory_not_null', 'retention_policies_is_mandatory_not_null'),
            ('runs', 'runs_cancellation_requested_not_null', 'runs_is_cancellation_requested_not_null'),
            ('runs', 'runs_enumeration_complete_not_null', 'runs_is_enumeration_complete_not_null'),
            ('schedules', 'schedules_enabled_not_null', 'schedules_is_enabled_not_null'),
            ('search_snapshots', 'search_snapshots_candidate_limit_reached_not_null', 'search_snapshots_is_candidate_limit_reached_not_null'),
            ('source_image_policy', 'source_image_policy_singleton_not_null', 'source_image_policy_is_singleton_not_null'),
            ('subject_occurrences', 'subject_occurrences_predicted_not_null', 'subject_occurrences_is_predicted_not_null'),
            ('subscriptions', 'subscriptions_wants_ai_not_null', 'subscriptions_is_ai_wanted_not_null'),
            ('taxonomy_nodes', 'taxonomy_nodes_active_not_null', 'taxonomy_nodes_is_active_not_null'),
            ('taxonomy_nodes', 'taxonomy_nodes_extension_not_null', 'taxonomy_nodes_is_extension_not_null'),
            ('tenants', 'tenants_platform_credentials_allowed_not_null', 'tenants_is_platform_credentials_allowed_not_null')
        ) AS wanted(table_name, old_name, new_name)
    LOOP
        IF EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = ('scfd.' || item.table_name)::regclass
                AND conname = item.old_name) THEN
            EXECUTE format('ALTER TABLE scfd.%I RENAME CONSTRAINT %I TO %I', item.table_name, item.old_name, item.new_name);
        END IF;
    END LOOP;
END
$$;

ALTER INDEX IF EXISTS scfd.ix_link_schedule_due RENAME TO ix_link_schedule_is_due;
