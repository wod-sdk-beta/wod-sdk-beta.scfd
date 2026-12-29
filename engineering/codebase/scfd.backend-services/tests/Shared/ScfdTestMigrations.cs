namespace Scfd.Tests.Shared;

/// <summary>Defines the migration history and schema expected by the boot and migration tests.</summary>
public static class ScfdTestMigrations
{
    /// <summary>Gets the expected migration labels in application order.</summary>
    public static IReadOnlyList<string> Names { get; } =
    [
        "001-access", "002-content-publishers", "003-content-sources", "004-source-images",
        "005-hosts", "006-pipelines", "007-posts", "008-post-links",
        "009-post-duplicates", "010-runs", "011-discoveries", "012-captures",
        "013-link-checks", "014-post-search", "015-taxonomy", "016-post-processing",
        "017-subjects", "018-delivery", "019-resource-usage",
    ];

    /// <summary>Gets every non-partition table expected after the last migration.</summary>
    public static IReadOnlyList<string> Tables { get; } =
    [
        "scfd.api_keys", "scfd.captures", "scfd.catalog_pages", "scfd.catalog_sources",
        "scfd.check_policies", "scfd.content_publisher_texts", "scfd.content_publishers", "scfd.content_source_categories",
        "scfd.content_source_settings", "scfd.content_sources", "scfd.discoveries", "scfd.discovery_scopes",
        "scfd.fetch_validators", "scfd.host_lane", "scfd.host_state", "scfd.link_check_log",
        "scfd.link_events", "scfd.link_readings", "scfd.link_schedule", "scfd.pipelines",
        "scfd.post_duplicates", "scfd.post_extractions", "scfd.post_keep_apart", "scfd.post_link_pipelines",
        "scfd.post_links", "scfd.post_merges", "scfd.post_revisions", "scfd.post_search_terms",
        "scfd.post_tags", "scfd.post_texts", "scfd.post_work", "scfd.posts",
        "scfd.processing_results", "scfd.processing_runs", "scfd.resource_usage", "scfd.retention_policies",
        "scfd.runs", "scfd.schedules", "scfd.search_matches", "scfd.search_snapshots",
        "scfd.source_assets", "scfd.source_image_policy", "scfd.step_attempts", "scfd.subject_events",
        "scfd.subject_flags", "scfd.subject_keep_apart", "scfd.subject_names", "scfd.subject_occurrences",
        "scfd.subject_relations", "scfd.subjects", "scfd.subscription_event", "scfd.subscription_selectors",
        "scfd.subscriptions", "scfd.taxonomy_node_labels", "scfd.taxonomy_nodes", "scfd.tenants",
        "scfd.work_item",
    ];

    /// <summary>Lists the non-partition tables in <c>scfd</c>.</summary>
    public const string TableNamesSql =
        """
        SELECT ARRAY(
            SELECT n.nspname || '.' || c.relname
            FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
            WHERE c.relkind IN ('r', 'p') AND NOT c.relispartition AND n.nspname = 'scfd'
        )
        """;
}
