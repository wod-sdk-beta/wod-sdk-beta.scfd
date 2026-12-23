namespace Scfd.Tests.Shared;

/// <summary>Defines the migration history and schema expected by the boot and migration tests.</summary>
public static class ScfdTestMigrations
{
    /// <summary>Gets the expected migration labels in application order.</summary>
    public static IReadOnlyList<string> Names { get; } =
    [
        "001-baseline",
        "002-drop-escalation",
        "003-fetching",
        "004-posts-delivery",
        "005-subscription-filter",
        "006-source-groups",
        "007-source-assets",
        "008-pipeline-stages",
        "009-step-operations",
        "010-post-unmatched",
        "011-taxonomy",
        "012-post-tags",
        "013-post-extractions",
        "014-entities",
        "015-entity-events",
        "016-model-processing",
        "017-processing-reruns",
        "018-subscription-selectors",
        "019-source-catalog",
        "020-asset-outcomes",
        "021-pipeline-auto-off",
        "022-post-duplicates",
        "023-source-image-policy",
        "024-enable-image-presets",
        "025-post-search",
        "026-search-snapshots",
        "027-search-event-dates",
        "028-group-short-name",
        "029-search-request-hashes",
        "030-run-history-keyset",
        "031-run-finished-index",
        "032-scfd-schema",
        "033-scfd-object-names",
        "034-scfd-ai-subjects",
        "035-stage-names",
        "036-scfd-data-keys",
        "037-drop-post-verdict",
        "038-processing-results-link",
        "039-discovery-attempts",
        "040-wire-casing",
        "041-subjects",
        "042-drop-containers",
        "043-drop-source-scopes",
        "044-drop-source-external-ref",
        "045-drop-source-ai-allowed",
        "046-drop-group-short-name",
        "047-drop-source-coverage-completeness-consent",
        "048-drop-source-pool-shareable",
        "049-post-publishers",
        "050-post-publisher-key",
        "051-post-sources",
        "052-post-source-json",
        "053-source-string-bounds",
        "054-source-native-enums",
        "055-post-source-publisher-required",
        "056-drop-post-source-defaults",
        "057-update-times",
        "058-declared-flag",
        "059-publisher-snake-keys",
        "060-publisher-update-time-required",
        "061-drop-post-embeddings",
        "062-resource-usage",
        "063-capture-retention",
        "064-capture-scrub-index",
        "065-drop-capture-expiry-index",
        "066-payload-stage-kinds",
        "067-flag-and-update-names",
        "068-subject-type-values",
        "069-predicate-and-update-keys",
        "070-stored-predicate-and-update-names",
        "071-post-update-and-result-names",
        "072-saved-reading-listing-names",
        "073-drop-link-reading-ai",
        "074-reader-evidence-names",
        "075-opengraph-reader-keys",
        "076-publisher-description-required",
        "077-post-publisher-logo",
        "078-publisher-registration-flag",
        "079-source-asset-uuid-v7",
        "080-enum-member-names",
        "081-post-source-shape",
        "082-drop-source-check-policy",
        "083-wod-schema-ids",
        "084-run-change-notify",
        "085-post-publisher-logo-required",
        "086-content-source-categories",
        "087-content-source-category-member-identity",
        "088-entity-updates",
        "089-content-sources",
        "090-content-source-rename",
        "091-category-route-transfers",
        "092-host-source-availability",
        "093-post-link-pipelines",
        "094-link-last-read",
    ];

    /// <summary>Gets every non-partition table expected after the last migration.</summary>
    public static IReadOnlyList<string> Tables { get; } =
    [
        "scfd.api_keys", "scfd.captures", "scfd.check_policies", "scfd.enumerations",
        "scfd.fetch_validators", "scfd.host_lane", "scfd.host_policies", "scfd.host_state",
        "scfd.link_check_log", "scfd.link_events", "scfd.link_readings", "scfd.link_schedule",
        "scfd.pipelines", "scfd.post_links", "scfd.content_publishers", "scfd.post_texts",
        "scfd.posts", "scfd.post_duplicates", "scfd.post_merges", "scfd.post_keep_apart",
        "scfd.search_snapshots", "scfd.search_matches", "scfd.post_revisions", "scfd.retention_policies",
        "scfd.runs", "scfd.schedules", "scfd.source_assets", "scfd.content_source_settings",
        "scfd.subscription_event", "scfd.subscriptions", "scfd.tenants", "scfd.resource_usage",
        "scfd.work_item", "scfd.discoveries", "scfd.discovery_scopes", "scfd.catalog_pages",
        "scfd.processing_results", "scfd.step_attempts", "scfd.taxonomy_nodes", "scfd.post_tags",
        "scfd.post_work", "scfd.post_extractions", "scfd.subjects", "scfd.subject_occurrences",
        "scfd.subject_relations", "scfd.subject_keep_apart", "scfd.subject_flags", "scfd.subject_events",
        "scfd.processing_runs", "scfd.subscription_selectors", "scfd.catalog_sources", "scfd.source_image_policy",
        "scfd.stage_kind_rewrites", "scfd.subject_type_rewrites", "scfd.predicate_key_rewrites", "scfd.stored_name_rewrites",
        "scfd.nested_name_rewrites", "scfd.copied_listing_rewrites", "scfd.reader_key_rewrites", "scfd.opengraph_key_rewrites",
        "scfd.publisher_description_fills", "scfd.content_source_categories", "scfd.content_sources", "scfd.content_key_rewrites",
        "scfd.post_link_pipelines",
    ];

    /// <summary>Lists SCFD tables, including any left over under their pre-032 public names.</summary>
    public const string TableNamesSql =
        """
        SELECT ARRAY(
            SELECT CASE n.nspname WHEN 'scfd' THEN 'scfd.' || c.relname ELSE c.relname END
            FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
            WHERE c.relkind IN ('r', 'p') AND NOT c.relispartition
              AND (n.nspname = 'scfd'
                   OR n.nspname = 'public' AND c.relname LIKE 'harvest\_%')
        )
        """;
}
