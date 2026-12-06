using System.Text.Json;
using AwesomeAssertions;
using Scfd.Tests.Shared;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Data.Abstractions;
using WoW.Two.Sdk.Beta.Be.Data.Migrations.Bespoke;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Foundation.Serialization;
using WoW.Two.Sdk.Beta.Be.Scfd.Module;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Testing.Data.Migrations.Lint;

namespace Scfd.Tests.Migrations;

/// <summary>The module's migration set over a fresh PostgreSQL database: apply, idempotency, the Apply → Rollback → Apply
/// round trip, the be sdk lint from 011 on, and the shape SQL 001, 002, 006, 011, 012, 013, 014, 015, 016, 017, 018, 019, 020, 021
/// and 032 promise the lanes. From 032 on the tables sit in the schema scfd; below it, in public under the harvest_ names.
/// From 033 on the constraint and index names are plain too, and 034 moves the AI subjects; the set is scfd, renamed from
/// harvest, and keeps the history a database applied under that name.</summary>
public sealed class MigrationTests : IAsyncLifetime
{
    /// <summary>Holds every migration of the set, in order.</summary>
    private static readonly string[] Migrations =
        ["001-baseline", "002-drop-escalation", "003-fetching", "004-posts-delivery", "005-subscription-filter", "006-source-groups",
            "007-source-assets", "008-pipeline-stages", "009-step-operations", "010-post-unmatched", "011-taxonomy", "012-post-tags",
            "013-post-extractions", "014-entities", "015-entity-events", "016-model-processing", "017-processing-reruns",
            "018-subscription-selectors", "019-source-catalog", "020-asset-outcomes", "021-pipeline-auto-off", "022-post-duplicates",
            "023-source-image-policy", "024-enable-image-presets", "025-post-search", "026-search-snapshots", "027-search-event-dates",
            "028-group-short-name", "029-search-request-hashes", "030-run-history-keyset", "031-run-finished-index", "032-scfd-schema",
            "033-scfd-object-names", "034-scfd-ai-subjects", "035-stage-names", "036-scfd-data-keys",
            "037-drop-post-verdict", "038-processing-results-link", "039-discovery-attempts", "040-wire-casing", "041-subjects", "042-drop-containers", "043-drop-source-scopes", "044-drop-source-external-ref", "045-drop-source-ai-allowed", "046-drop-group-short-name", "047-drop-source-coverage-completeness-consent", "048-drop-source-pool-shareable", "049-post-publishers", "050-post-publisher-key", "051-post-sources", "052-post-source-json", "053-source-string-bounds", "054-source-native-enums", "055-post-source-publisher-required", "056-drop-post-source-defaults", "057-update-times", "058-declared-flag", "059-publisher-snake-keys", "060-publisher-update-time-required", "061-drop-post-embeddings", "062-resource-usage",
            "063-capture-retention", "064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required"];

    /// <summary>Holds the escalation columns 002 drops.</summary>
    private const string EscalationColumns =
        "'rung', 'rung_since', 'probe_due_at', 'cost_per_success_usd', 'egress', 'egress_lease_id', 'session_lease_id'";

    /// <summary>Holds every table the set creates, partitions aside, where 032 leaves it; 002 drops none.</summary>
    private static readonly string[] Tables =
    [
        "scfd.api_keys", "scfd.captures", "scfd.check_policies", "scfd.enumerations",
        "scfd.fetch_validators", "scfd.host_lane", "scfd.host_policies", "scfd.host_state", "scfd.link_check_log", "scfd.link_events",
        "scfd.link_readings", "scfd.link_schedule", "scfd.pipelines", "scfd.post_links", "scfd.post_publishers", "scfd.post_texts",
        "scfd.posts", "scfd.post_duplicates", "scfd.post_merges", "scfd.post_keep_apart",
        "scfd.search_snapshots", "scfd.search_matches",
        "scfd.post_revisions", "scfd.retention_policies", "scfd.runs",
        "scfd.schedules", "scfd.source_assets",
        "scfd.post_sources", "scfd.subscription_event", "scfd.subscriptions", "scfd.tenants", "scfd.resource_usage",
        "scfd.work_item", "scfd.discoveries", "scfd.discovery_scopes", "scfd.catalog_pages",
        "scfd.processing_results", "scfd.step_attempts", "scfd.taxonomy_nodes", "scfd.post_tags", "scfd.post_work",
        "scfd.post_extractions", "scfd.subjects", "scfd.subject_occurrences", "scfd.subject_relations",
        "scfd.subject_keep_apart", "scfd.subject_flags", "scfd.subject_events", "scfd.processing_runs", "scfd.subscription_selectors", "scfd.catalog_sources", "scfd.source_image_policy",
        "scfd.stage_kind_rewrites", "scfd.subject_type_rewrites", "scfd.predicate_key_rewrites", "scfd.stored_name_rewrites", "scfd.nested_name_rewrites", "scfd.copied_listing_rewrites", "scfd.reader_key_rewrites", "scfd.opengraph_key_rewrites", "scfd.publisher_description_fills",
    ];

    /// <summary>The last ordinal applied before the lint ran in this tier.</summary>
    private const int LintCutoff = 10;

    private ServiceProvider services = null!;
    private string connectionString = null!;

    private IMigrationRunnerService Runner =>
        services.GetRequiredService<IMigrationSetRegistry>().GetRunner(ScfdModuleConstants.MigrationSetName);

    public async Task InitializeAsync()
    {
        connectionString = (await PostgresServer.SharedAsync()).NewDatabase("migrations");
        var collection = new ServiceCollection().AddLogging();
        collection.AddScfd().Configure(options => options.ConnectionString = connectionString);
        collection.Configure<MigrationOptions>(ScfdModuleConstants.MigrationSetName, options => options.AllowRollback = true);
        services = collection.BuildServiceProvider();
        await services.GetRequiredKeyedService<IMigrationDialect>(ScfdModuleConstants.MigrationSetName).EnsureDatabaseExistsAsync(connectionString);
    }

    public async Task DisposeAsync()
    {
        await services.DisposeAsync();
        NpgsqlConnection.ClearAllPools();
    }

    [Fact]
    public async Task ApplyPending_ShouldCreateTheSliceSchemaAndBeIdempotent_WhenTheDatabaseIsFresh()
    {
        var applied = Unwrap(await Runner.ApplyPendingAsync("startup", CancellationToken.None));

        applied.Should().Equal(Migrations);
        (await ScfdTablesAsync()).Should().BeEquivalentTo(Tables);
        (await ScalarAsync<string[]>("SELECT post_presets FROM scfd.source_image_policy")).Should()
            .Equal("s1", "s2", "s3", "s4", "s5");
        (await ScalarAsync<long>("SELECT count(*) FROM scfd_migration_history WHERE applied_by = 'startup'")).Should().Be(Migrations.Length);
        Unwrap(await Runner.ApplyPendingAsync("startup", CancellationToken.None)).Should().BeEmpty();
    }

    [Fact]
    public async Task ApplyPending_ShouldDropTheEscalationColumnsAndKeepTheLaneBackoff_WhenTheLadderIsGone()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));

        (await ColumnCountAsync($"column_name IN ({EscalationColumns})")).Should().Be(0);
        (await ColumnCountAsync("table_name = 'scfd.host_lane' AND column_name IN ('paused_until', 'consecutive_failures', "
            + "'last_challenge_kind', 'max_concurrency', 'in_flight')")).Should().Be(5);
        (await ConstraintAsync("ck_resource_usage_resource")).Should().NotContain("solves").And.NotContain("egress").And.Contain("render_seconds");
        (await ConstraintAsync("ck_work_item_route")).Should().NotContain("account").And.Contain("render");
        (await ConstraintAsync("ck_pipelines_pause")).Should().NotContain("account").And.Contain("operator");
    }

    [Fact]
    public async Task ApplyPending_ShouldPartitionCapturesByMonthWithADefault_WhenTheSchemaIsCreated()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));

        (await ScalarAsync<string>("SELECT partstrat::text FROM pg_partitioned_table WHERE partrelid = 'scfd.captures'::regclass")).Should().Be("r");
        (await ScalarAsync<long>("SELECT count(*) FROM pg_inherits WHERE inhparent = 'scfd.captures'::regclass")).Should().Be(5);
        (await ScalarAsync<bool>("SELECT to_regclass('scfd.captures_default') IS NOT NULL")).Should().BeTrue();
        (await ScalarAsync<string>("SELECT 'scfd.captures_y' || to_char(now() AT TIME ZONE 'UTC', 'YYYY\"m\"MM')")).Should()
            .Match(name => name.Length == "scfd.captures_y2026m10".Length);
        (await ScalarAsync<bool>("SELECT to_regclass('scfd.captures_y' || to_char(now() AT TIME ZONE 'UTC', 'YYYY\"m\"MM')) IS NOT NULL")).Should().BeTrue();
        (await ScalarAsync<long>("SELECT count(*) FROM pg_inherits i JOIN pg_class c ON c.oid = i.inhrelid WHERE i.inhparent = 'scfd.captures'::regclass "
            + "AND c.relnamespace = 'scfd'::regnamespace AND c.relname LIKE 'captures\\_%'")).Should().Be(5, "032 moves and renames every partition");
    }

    [Fact]
    public async Task ApplyPending_ShouldInstallTrigramsAndSeedTheConfigTables_WhenTheSchemaIsCreated()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));

        (await ScalarAsync<string>("SELECT indexdef FROM pg_indexes WHERE indexname = 'ix_post_texts_match'")).Should().Contain("gin_trgm_ops");
        (await ScalarAsync<int>("SELECT array_length(show_trgm('привет'), 1)")).Should().BePositive();
        (await ScalarAsync<long>("SELECT count(*) FROM scfd.retention_policies")).Should().Be(6);
        (await ScalarAsync<string>("SELECT string_agg(key, ',' ORDER BY key) FROM scfd.check_policies")).Should().Be("none,web-direct");
    }

    [Fact]
    public async Task ApplyPending_ShouldRestoreTheSchema_WhenEveryMigrationWasRolledBack()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 5, CancellationToken.None)).Should().Equal(Migrations.Skip(5).Reverse());
        (await ColumnCountAsync("table_name = 'harvest_sources' AND column_name IN ('group_id', 'display_name')")).Should().Be(0);
        (await ScalarAsync<bool>("SELECT to_regclass('harvest_source_groups') IS NULL AND to_regclass('harvest_post_revisions') IS NULL")).Should().BeTrue();

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 1, CancellationToken.None)).Should().Equal("005-subscription-filter", "004-posts-delivery", "003-fetching", "002-drop-escalation");
        (await ColumnCountAsync($"column_name IN ({EscalationColumns})")).Should().Be(11, "002's rollback restores every column 001 made");
        (await ConstraintAsync("ck_harvest_work_item_route")).Should().Contain("account");

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 0, CancellationToken.None)).Should().Equal("001-baseline");
        (await ScfdTablesAsync()).Should().BeEmpty();
        (await ScalarAsync<bool>("SELECT to_regclass('scfd_migration_history_events') IS NOT NULL"))
            .Should().BeTrue("the SDK keeps its append-only migration audit after a rollback");
        (await ScalarAsync<bool>("SELECT to_regproc('harvest_ensure_capture_partitions') IS NULL")).Should().BeTrue();
        (await ScalarAsync<bool>("SELECT to_regnamespace('scfd') IS NULL")).Should().BeTrue("032's rollback drops the schema it emptied");

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations);
        (await ScfdTablesAsync()).Should().BeEquivalentTo(Tables);

        var status = Unwrap(await Runner.GetStatusAsync(CancellationToken.None));

        status.Applied.Select(migration => migration.Ordinal).Should().Equal(Enumerable.Range(1, Migrations.Length));
        status.Pending.Should().BeEmpty();
        status.Drifted.Should().BeEmpty();
    }

    [Fact]
    public async Task Rollback_ShouldDropStagedDiscovery_WhichOlderCodeWouldRunAsLegacyDiscovery()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Guid pool = Guid.NewGuid(), source = Guid.NewGuid(), staged = Guid.NewGuid(), legacy = Guid.NewGuid();
        Guid pending = Guid.NewGuid(), finished = Guid.NewGuid(), queued = Guid.NewGuid();
        await ExecuteAsync($$"""
            {{FixturePublisher}}
            INSERT INTO scfd.post_sources(id,family,handle,posture,state_since,created_at,post_publisher_id,permission,robots_policy,authority,retention_class,capability_policy,state,model_processing,is_declared)
            VALUES('{{source}}','site','www.afisha.uz','own_fetch',now(),now(),'00000000-0000-7000-8000-00000000beef','open','obey',50,'standard',jsonb_build_object(),'active','off',true);
            INSERT INTO scfd.pipelines(id,post_source_id,scope_key,state,state_since,created_at)
            VALUES('{{staged}}','{{source}}','staged','active',now(),now()),
                  ('{{legacy}}','{{source}}','legacy','active',now(),now());
            INSERT INTO scfd.schedules(id,pipeline_id,kind,mode,created_at,stage_options)
            VALUES(gen_random_uuid(),'{{staged}}','post_preview_capture','manual',now(),'{"batchSize":5}'),
                  (gen_random_uuid(),'{{legacy}}','post_preview_capture','manual',now(),NULL);
            INSERT INTO scfd.runs(id,pipeline_id,kind,trigger,scheduled_for,queued_at,status,frozen)
            VALUES('{{pending}}','{{staged}}','post_preview_capture','manual',now(),now(),'queued',jsonb_build_object('stage', jsonb_build_object('batchSize', 5))),
                  ('{{finished}}','{{staged}}','post_preview_capture','manual',now()-interval '1 day',now(),'completed',jsonb_build_object('stage', jsonb_build_object('batchSize', 5))),
                  ('{{queued}}','{{legacy}}','post_preview_capture','manual',now(),now(),'queued','{}');
            """);

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 7, CancellationToken.None)).Should().Equal(Migrations.Skip(7).Reverse());

        (await ScalarAsync<string>("SELECT string_agg(pipeline_id::text, ',') FROM harvest_schedules WHERE kind = 'discover'"))
            .Should().Be(legacy.ToString());
        (await ScalarAsync<string>("SELECT string_agg(id::text, ',' ORDER BY queued_at, id) FROM harvest_runs WHERE kind = 'discover'"))
            .Split(',').Should().BeEquivalentTo(finished.ToString(), queued.ToString());
    }

    [Fact]
    public async Task ApplyPending_ShouldRenameSourceGroupsToPostPublishers_AndRewriteTheStoredJson()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 48, CancellationToken.None));
        Guid tenant = Guid.NewGuid(), selector = Guid.NewGuid(), publisher = Guid.NewGuid(), source = Guid.NewGuid();
        const string refs = """{"sources":{"include":[{"groupId":"g1","context":{"sourceGroup":"afisha","sourceName":"Afisha"}},{"sourceId":"s1"}],"exclude":[{"groupId":"g2"}]}}""";
        await ExecuteAsync($$$"""
            INSERT INTO scfd.source_groups(id,name,created_at) VALUES('{{{publisher}}}','Afisha',now());
            INSERT INTO scfd.sources(id,family,handle,posture,state_since,created_at,group_id)
            VALUES('{{{source}}}','site','www.afisha.uz','own_fetch',now(),now(),'{{{publisher}}}');
            INSERT INTO scfd.tenants(id,slug,name,created_at) VALUES('{{{tenant}}}','events','Events',now());
            INSERT INTO scfd.subscriptions(id,tenant_id,kind,mode,name,context,selector,selector_version,created_at)
            VALUES('{{{selector}}}','{{{tenant}}}','selector','pull','ocharo-events','{"sourceGroup":"afisha"}','{{{refs}}}',1,now());
            INSERT INTO scfd.subscription_selectors(subscription_id,version,selector,created_at)
            VALUES('{{{selector}}}',1,'{{{refs}}}',now());
            INSERT INTO scfd.subscription_event(subscription_id,event_id,item_id,type,occurred_at,matched)
            VALUES('{{{selector}}}',gen_random_uuid(),'item-1','post.new',now(),'{"context":{"sourceGroup":"afisha"}}');
            INSERT INTO scfd.search_snapshots(id,expires_at,criteria,method,candidate_limit_reached,page_size)
            VALUES(gen_random_uuid(),now(),'{"includeSourceGroupIds":["g1"],"excludeSourceGroupIds":[]}','{}',false,10);
            """);

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal("049-post-publishers", "050-post-publisher-key", "051-post-sources", "052-post-source-json", "053-source-string-bounds", "054-source-native-enums", "055-post-source-publisher-required", "056-drop-post-source-defaults", "057-update-times", "058-declared-flag", "059-publisher-snake-keys", "060-publisher-update-time-required", "061-drop-post-embeddings", "062-resource-usage", "063-capture-retention", "064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");

        (await ScalarAsync<Guid>($"SELECT post_publisher_id FROM scfd.post_sources WHERE id='{source}'")).Should().Be(publisher);
        (await ScalarAsync<long>("""
            SELECT (SELECT count(*) FROM pg_class WHERE relnamespace='scfd'::regnamespace AND relname ~ 'source_group|sources_group')
                + (SELECT count(*) FROM pg_constraint WHERE connamespace='scfd'::regnamespace AND conname ~ 'source_group|sources_group')
            """)).Should().Be(0, "no index or constraint keeps the old name");
        foreach (var table in new[] { "subscriptions", "subscription_selectors" })
            (await ScalarAsync<bool>($$$"""
                SELECT selector = '{"postSources":{"include":[{"postPublisherId":"g1","context":{"postPublisher":"afisha","sourceName":"Afisha"}},{"postSourceId":"s1"}],"exclude":[{"postPublisherId":"g2"}]}}'::jsonb
                FROM scfd.{{{table}}}
                """)).Should().BeTrue("the selector refs of {0} keep their order under the new names", table);
        (await ScalarAsync<string>("SELECT context->>'postPublisher' FROM scfd.subscriptions")).Should().Be("afisha");
        (await ScalarAsync<string>("SELECT matched->'context'->>'postPublisher' FROM scfd.subscription_event")).Should().Be("afisha");
        (await ScalarAsync<bool>("SELECT criteria ?& array['includePostPublisherIds','excludePostPublisherIds'] FROM scfd.search_snapshots")).Should().BeTrue();

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 48, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings", "060-publisher-update-time-required", "059-publisher-snake-keys", "058-declared-flag", "057-update-times", "056-drop-post-source-defaults", "055-post-source-publisher-required", "054-source-native-enums", "053-source-string-bounds", "052-post-source-json", "051-post-sources", "050-post-publisher-key", "049-post-publishers");
        (await ScalarAsync<string>("SELECT context->>'sourceGroup' FROM scfd.subscriptions")).Should().Be("afisha");
        (await ScalarAsync<Guid>($"SELECT group_id FROM scfd.sources WHERE id='{source}'")).Should().Be(publisher);
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal("049-post-publishers", "050-post-publisher-key", "051-post-sources", "052-post-source-json", "053-source-string-bounds", "054-source-native-enums", "055-post-source-publisher-required", "056-drop-post-source-defaults", "057-update-times", "058-declared-flag", "059-publisher-snake-keys", "060-publisher-update-time-required", "061-drop-post-embeddings", "062-resource-usage", "063-capture-retention", "064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");
    }

    [Fact]
    public async Task ApplyPending_ShouldKeyEveryPublisher_FromItsCatalogSourcesElseItsName_NumberingTheTakenKeys()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 49, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings", "060-publisher-update-time-required", "059-publisher-snake-keys", "058-declared-flag", "057-update-times", "056-drop-post-source-defaults", "055-post-source-publisher-required", "054-source-native-enums", "053-source-string-bounds", "052-post-source-json", "051-post-sources", "050-post-publisher-key");
        var longName = new string('a', 70);
        // In creation order: the name, the catalog keys of its sources from the oldest, and the key it gets.
        (string Name, string[] CatalogKeys, string Key)[] publishers =
        [
            ("Afisha!", [], "afisha-3"),
            ("Afisha copy", ["ocharo.afisha"], "afisha-2"),
            ("Afisha Uzbekistan", ["ocharo.afisha", "ocharo.afisha"], "afisha"),
            ("OLX", ["marketplace.olx-uz"], "olx-uz"),
            ("CAEx Uzbekistan", ["ocharo.uzexpocentre", "ocharo.caex", "ocharo.caex"], "caex"),
            ("Two entries", ["ocharo.hunarmand", "ocharo.teplo"], "hunarmand"),
            (" Art Time & Café, O‘zbekiston's ", [], "art-time-cafe-ozbekistons"),
            ("Афиша", [], "publisher"),
            ("Ярмарка", [], "publisher-2"),
            (longName, [], longName[..64]),
            (longName + "b", [], longName[..62] + "-2"),
        ];
        var handle = 0;
        for (var index = 0; index < publishers.Length; index++)
        {
            var (name, catalogKeys, _) = publishers[index];
            var id = Guid.NewGuid();
            await ExecuteAsync($"""
                INSERT INTO scfd.post_publishers(id,name,description,created_at)
                VALUES('{id}','{name.Replace("'", "''")}','A publisher.',timestamptz '2026-01-01Z' + interval '{index} minutes')
                """);
            foreach (var catalogKey in catalogKeys)
                await ExecuteAsync($"""
                    INSERT INTO scfd.sources(id,family,handle,posture,state_since,created_at,post_publisher_id,catalog_key)
                    VALUES(gen_random_uuid(),'site','host-{++handle}.uz','own_fetch',now(),
                        timestamptz '2026-01-01Z' + interval '{handle} minutes','{id}','{catalogKey}')
                    """);
        }

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal("050-post-publisher-key", "051-post-sources", "052-post-source-json", "053-source-string-bounds", "054-source-native-enums", "055-post-source-publisher-required", "056-drop-post-source-defaults", "057-update-times", "058-declared-flag", "059-publisher-snake-keys", "060-publisher-update-time-required", "061-drop-post-embeddings", "062-resource-usage", "063-capture-retention", "064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");

        const string keys = "SELECT array_agg(key::text ORDER BY created_at) FROM scfd.post_publishers";
        var expected = publishers.Select(publisher => publisher.Key).ToArray();
        var snake = expected.Select(key => key.Replace('-', '_')).ToArray();
        (await ScalarAsync<string[]>(keys)).Should().Equal(snake, "059 rewrites what 050 keyed");
        (await ColumnCountAsync("table_name = 'scfd.post_publishers' AND column_name = 'key' AND is_nullable = 'NO'")).Should().Be(1);
        (await ScalarAsync<int>("""
            SELECT character_maximum_length::int FROM information_schema.columns
            WHERE table_schema = 'scfd' AND table_name = 'post_publishers' AND column_name = 'key'
            """)).Should().Be(64);
        (await ScalarAsync<long>("SELECT count(*) FROM scfd.post_sources WHERE catalog_key IS NOT NULL")).Should().Be(handle, "the catalog keys stay");
        // 050 reads the sources under the name they had before 051.
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 50, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings", "060-publisher-update-time-required", "059-publisher-snake-keys", "058-declared-flag", "057-update-times", "056-drop-post-source-defaults", "055-post-source-publisher-required", "054-source-native-enums", "053-source-string-bounds", "052-post-source-json", "051-post-sources");
        await ExecuteAsync(MigrationSql("050-post-publisher-key", "Apply"));
        (await ScalarAsync<string[]>(keys)).Should().Equal(expected, "a rerun changes no key");

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 49, CancellationToken.None)).Should().Equal("050-post-publisher-key");
        await ExecuteAsync(MigrationSql("050-post-publisher-key", "Rollback"));
        (await ColumnCountAsync("table_name = 'scfd.post_publishers' AND column_name = 'key'")).Should().Be(0);
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal("050-post-publisher-key", "051-post-sources", "052-post-source-json", "053-source-string-bounds", "054-source-native-enums", "055-post-source-publisher-required", "056-drop-post-source-defaults", "057-update-times", "058-declared-flag", "059-publisher-snake-keys", "060-publisher-update-time-required", "061-drop-post-embeddings", "062-resource-usage", "063-capture-retention", "064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");
        (await ScalarAsync<string[]>(keys)).Should().Equal(snake);
    }

    [Fact]
    public async Task ApplyPending_ShouldSayPostSourceInTheStoredJson_AndRollbackShouldRestoreIt()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 51, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings", "060-publisher-update-time-required", "059-publisher-snake-keys", "058-declared-flag", "057-update-times", "056-drop-post-source-defaults", "055-post-source-publisher-required", "054-source-native-enums", "053-source-string-bounds", "052-post-source-json");
        Guid tenant = Guid.NewGuid(), selector = Guid.NewGuid();
        (string Table, string Column, string Old, string New)[] documents =
        [
            ("subscriptions", "selector",
                """{"sources":{"include":[{"sourceId":"s1","context":{"sourceChannel":"c1","sourceName":"Afisha"}},{"postPublisherId":"p1"}],"exclude":[{"sourceId":"s2"}]}}""",
                """{"postSources":{"include":[{"postSourceId":"s1","context":{"postSourceChannel":"c1","sourceName":"Afisha"}},{"postPublisherId":"p1"}],"exclude":[{"postSourceId":"s2"}]}}"""),
            ("subscriptions", "context", """{"sourceChannel":"c1","sourceName":"Afisha"}""", """{"postSourceChannel":"c1","sourceName":"Afisha"}"""),
            ("subscription_event", "matched",
                """{"context":{"sourceChannel":"c1"},"clauses":["sources","type:event","no-source"]}""",
                """{"context":{"postSourceChannel":"c1"},"clauses":["postSources","type:event","no-post-source"]}"""),
            ("subscription_event", "payload",
                """{"context":{"sourceChannel":"c1"},"links":[{"sourceId":"s1","duplicate":{"referenceSourceId":"s2","groupId":"g"}},{"url":"u"}]}""",
                """{"context":{"postSourceChannel":"c1"},"links":[{"postSourceId":"s1","duplicate":{"referencePostSourceId":"s2","groupId":"g"}},{"url":"u"}]}"""),
            ("runs", "frozen",
                """{"source":{"id":"s1"},"pipeline":{"sourceId":"s1"},"adapter":{"sourceUrl":"u"}}""",
                """{"postSource":{"id":"s1"},"pipeline":{"postSourceId":"s1"},"adapter":{"sourceUrl":"u"}}"""),
            ("search_snapshots", "criteria", """{"includeSourceIds":["s1"],"excludeSourceIds":[]}""", """{"includePostSourceIds":["s1"],"excludePostSourceIds":[]}"""),
            ("subject_relations", "offer", """{"sourceId":"s1","source":"olx","link":"u"}""", """{"postSourceId":"s1","postSource":"olx","link":"u"}"""),
        ];
        string Old(int index) => documents[index].Old;
        // The migrations read one JSON column of the run and relation tables, so stand-ins hold that column and the run id.
        await ExecuteAsync($$$"""
            DROP TABLE scfd.runs CASCADE;
            CREATE TABLE scfd.runs(id uuid NOT NULL DEFAULT gen_random_uuid(), frozen jsonb NOT NULL);
            DROP TABLE scfd.subject_relations CASCADE;
            CREATE TABLE scfd.subject_relations(offer jsonb);
            INSERT INTO scfd.tenants(id,slug,name,created_at) VALUES('{{{tenant}}}','events','Events',now());
            INSERT INTO scfd.subscriptions(id,tenant_id,kind,mode,name,selector,context,selector_version,created_at)
            VALUES('{{{selector}}}','{{{tenant}}}','selector','pull','ocharo-events','{{{Old(0)}}}','{{{Old(1)}}}',1,now());
            INSERT INTO scfd.subscription_event(subscription_id,event_id,item_id,type,occurred_at,matched,payload)
            VALUES('{{{selector}}}',gen_random_uuid(),'item-1','post.new',now(),'{{{Old(2)}}}','{{{Old(3)}}}');
            INSERT INTO scfd.runs(frozen) VALUES('{{{Old(4)}}}');
            INSERT INTO scfd.search_snapshots(id,expires_at,criteria,method,candidate_limit_reached,page_size)
            VALUES(gen_random_uuid(),now(),'{{{Old(5)}}}','{}',false,10);
            INSERT INTO scfd.subject_relations(offer) VALUES('{{{Old(6)}}}');
            """);

        async Task ShouldHold(bool renamed)
        {
            foreach (var document in documents)
            {
                var expected = renamed ? document.New : document.Old;
                (await ScalarAsync<bool>($"SELECT {document.Column} = '{expected}'::jsonb FROM scfd.{document.Table}"))
                    .Should().BeTrue("{0}.{1} reads {2}", document.Table, document.Column, expected);
            }
        }

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal("052-post-source-json", "053-source-string-bounds", "054-source-native-enums", "055-post-source-publisher-required", "056-drop-post-source-defaults", "057-update-times", "058-declared-flag", "059-publisher-snake-keys", "060-publisher-update-time-required", "061-drop-post-embeddings", "062-resource-usage", "063-capture-retention", "064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");
        await ShouldHold(renamed: true);
        await ExecuteAsync(MigrationSql("052-post-source-json", "Apply"));
        await ShouldHold(renamed: true);

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 51, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings", "060-publisher-update-time-required", "059-publisher-snake-keys", "058-declared-flag", "057-update-times", "056-drop-post-source-defaults", "055-post-source-publisher-required", "054-source-native-enums", "053-source-string-bounds", "052-post-source-json");
        await ShouldHold(renamed: false);
    }

    [Fact]
    public async Task ApplyPending_ShouldRenameSourcesToPostSources_KeepingTheRows_AndRollbackShouldRestoreTheNames()
    {
        // Every column, constraint, index and table of the schema, by name.
        const string names = """
            SELECT array_agg(name ORDER BY name) FROM (
                SELECT attrelid::regclass::text || '.' || attname AS name FROM pg_attribute a JOIN pg_class c ON c.oid = a.attrelid
                WHERE c.relnamespace = 'scfd'::regnamespace AND a.attnum > 0 AND NOT a.attisdropped
                UNION ALL SELECT conrelid::regclass::text || ':' || conname FROM pg_constraint WHERE connamespace = 'scfd'::regnamespace
                UNION ALL SELECT relname::text FROM pg_class WHERE relnamespace = 'scfd'::regnamespace) item
            """;
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        var renamed = await ScalarAsync<string[]>(names);
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 50, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings", "060-publisher-update-time-required", "059-publisher-snake-keys", "058-declared-flag", "057-update-times", "056-drop-post-source-defaults", "055-post-source-publisher-required", "054-source-native-enums", "053-source-string-bounds", "052-post-source-json", "051-post-sources");
        var former = await ScalarAsync<string[]>(names);
        Guid source = Guid.NewGuid(), pipeline = Guid.NewGuid();
        await ExecuteAsync($"""
            INSERT INTO scfd.sources(id,family,handle,posture,state_since,created_at)
            VALUES('{source}','site','www.afisha.uz','own_fetch',now(),now());
            INSERT INTO scfd.pipelines(id,source_id,scope_key,state,state_since,created_at)
            VALUES('{pipeline}','{source}','all','active',now(),now());
            """);

        await ExecuteAsync(DescribeNewPublishers);
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal("051-post-sources", "052-post-source-json", "053-source-string-bounds", "054-source-native-enums", "055-post-source-publisher-required", "056-drop-post-source-defaults", "057-update-times", "058-declared-flag", "059-publisher-snake-keys", "060-publisher-update-time-required", "061-drop-post-embeddings", "062-resource-usage", "063-capture-retention", "064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");

        (await ScalarAsync<Guid>($"SELECT post_source_id FROM scfd.pipelines WHERE id='{pipeline}'")).Should().Be(source);
        (await ScalarAsync<long>("SELECT count(*) FROM scfd.post_sources")).Should().Be(1);
        (await ColumnCountAsync("column_name IN ('source_id', 'source_ids')")).Should().Be(0, "no column keeps the old name, a partition's included");
        (await ScalarAsync<long>("""
            SELECT (SELECT count(*) FROM pg_class WHERE relnamespace='scfd'::regnamespace
                    AND relname ~ '^(sources$|(pk|ux)_sources|ix_sources_)|(^|[^t])_source_id|ix_enumerations_source$|post_post')
                + (SELECT count(*) FROM pg_constraint WHERE connamespace='scfd'::regnamespace
                    AND conname ~ '^(sources_|(pk|ux|ck|fk)_sources)|(^|[^t])_source_id|^fk_[a-z_]+(?<!post)_source$|post_post')
            """)).Should().Be(0, "no index or constraint keeps the old name");
        await ExecuteAsync(MigrationSql("051-post-sources", "Apply"));
        (await ScalarAsync<string[]>(names)).Should().Equal(renamed, "a rerun renames nothing again");

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 50, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings", "060-publisher-update-time-required", "059-publisher-snake-keys", "058-declared-flag", "057-update-times", "056-drop-post-source-defaults", "055-post-source-publisher-required", "054-source-native-enums", "053-source-string-bounds", "052-post-source-json", "051-post-sources");
        await ExecuteAsync(MigrationSql("051-post-sources", "Rollback"));
        (await ScalarAsync<string[]>(names)).Should().Equal(former);
        (await ScalarAsync<Guid>($"SELECT source_id FROM scfd.pipelines WHERE id='{pipeline}'")).Should().Be(source);
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal("051-post-sources", "052-post-source-json", "053-source-string-bounds", "054-source-native-enums", "055-post-source-publisher-required", "056-drop-post-source-defaults", "057-update-times", "058-declared-flag", "059-publisher-snake-keys", "060-publisher-update-time-required", "061-drop-post-embeddings", "062-resource-usage", "063-capture-retention", "064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");
        (await ScalarAsync<string[]>(names)).Should().Equal(renamed);
    }

    [Fact]
    public async Task ApplyPending_ShouldFileEverySourceUnderAPublisher_AndRequireOne()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 54, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings", "060-publisher-update-time-required", "059-publisher-snake-keys", "058-declared-flag", "057-update-times", "056-drop-post-source-defaults", "055-post-source-publisher-required");
        await ExecuteAsync("""
            INSERT INTO scfd.post_publishers(id,key,name,description,created_at) VALUES
                (gen_random_uuid(),'held-uz','Held','A publisher.',now()),
                (gen_random_uuid(),'other','Named.UZ','A publisher.',now()),
                (gen_random_uuid(),'kept','Kept','A publisher.',now());
            INSERT INTO scfd.post_sources(id,family,handle,posture,state_since,created_at,post_publisher_id,permission,robots_policy,authority,retention_class,capability_policy,state,model_processing)
            SELECT gen_random_uuid(), v.family::scfd.post_source_family, v.handle, 'own_fetch', now(),
                   timestamptz '2026-01-01Z' + v.n * interval '1 minute',
                   (SELECT id FROM scfd.post_publishers WHERE key = v.publisher),'open','obey',50,'standard',jsonb_build_object(),'active','off'
            FROM (VALUES (1,'site','mstar.uz',NULL), (2,'feed','mstar.uz',NULL), (3,'site','held.uz',NULL),
                         (4,'site','named.uz',NULL), (5,'telegram','tg:anons_uz',NULL), (6,'manual','афиша',NULL),
                         (7,'manual','ярмарка',NULL), (8,'site','filed.uz','kept')) AS v(n,family,handle,publisher);
            """);

        await ExecuteAsync(DescribeNewPublishers);
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal("055-post-source-publisher-required", "056-drop-post-source-defaults", "057-update-times", "058-declared-flag", "059-publisher-snake-keys", "060-publisher-update-time-required", "061-drop-post-embeddings", "062-resource-usage", "063-capture-retention", "064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");

        const string filed = """
            SELECT string_agg(s.handle || '=' || p.name || '/' || p.key, ',' ORDER BY s.created_at)
            FROM scfd.post_sources s JOIN scfd.post_publishers p ON p.id = s.post_publisher_id
            """;
        const string expected = "mstar.uz=mstar.uz/mstar-uz,mstar.uz=mstar.uz/mstar-uz,held.uz=Held/held-uz,named.uz=Named.UZ/other,"
            + "tg:anons_uz=tg:anons_uz/tg-anons-uz,афиша=афиша/publisher,ярмарка=ярмарка/publisher-2,filed.uz=Kept/kept";
        var snake = expected.Replace("mstar-uz", "mstar_uz").Replace("held-uz", "held_uz").Replace("tg-anons-uz", "tg_anons_uz")
            .Replace("publisher-2", "publisher_2");
        (await ScalarAsync<string>(filed)).Should().Be(snake, "059 rewrites what 055 keyed");
        const string required = "table_name = 'scfd.post_sources' AND column_name = 'post_publisher_id' AND is_nullable = 'NO'";
        (await ColumnCountAsync(required)).Should().Be(1);
        await ExecuteAsync(MigrationSql("055-post-source-publisher-required", "Apply"));
        (await ScalarAsync<string>(filed)).Should().Be(snake, "a rerun files nothing again");

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 54, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings", "060-publisher-update-time-required", "059-publisher-snake-keys", "058-declared-flag", "057-update-times", "056-drop-post-source-defaults", "055-post-source-publisher-required");
        (await ColumnCountAsync(required)).Should().Be(0);
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal("055-post-source-publisher-required", "056-drop-post-source-defaults", "057-update-times", "058-declared-flag", "059-publisher-snake-keys", "060-publisher-update-time-required", "061-drop-post-embeddings", "062-resource-usage", "063-capture-retention", "064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");
        (await ScalarAsync<string>(filed)).Should().Be(snake);
    }

    [Fact]
    public async Task ApplyPending_ShouldMarkEveryStandingRowDeclared_AndRefuseBlankPublisherText()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 57, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings", "060-publisher-update-time-required", "059-publisher-snake-keys", "058-declared-flag");
        await ExecuteAsync("""
            INSERT INTO scfd.post_publishers(id,key,name,description,created_at) VALUES('00000000-0000-7000-8000-000000000058','afisha','Afisha','  ',now());
            INSERT INTO scfd.post_sources(id,family,handle,posture,state_since,created_at,post_publisher_id,permission,robots_policy,authority,retention_class,capability_policy,state,model_processing)
            VALUES(gen_random_uuid(),'site','afisha.uz','own_fetch',now(),now(),'00000000-0000-7000-8000-000000000058','open','obey',50,'standard',jsonb_build_object(),'active','off');
            """);

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal("058-declared-flag", "059-publisher-snake-keys", "060-publisher-update-time-required", "061-drop-post-embeddings", "062-resource-usage", "063-capture-retention", "064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");

        (await ScalarAsync<bool>("SELECT bool_and(is_declared) FROM (SELECT is_declared FROM scfd.post_publishers UNION ALL SELECT is_declared FROM scfd.post_sources) AS standing"))
            .Should().BeTrue();
        (await ScalarAsync<long>("SELECT count(*) FROM information_schema.columns WHERE table_schema = 'scfd' AND column_name = 'is_declared' AND is_nullable = 'NO' AND column_default IS NULL"))
            .Should().Be(2);
        (await ScalarAsync<bool>("SELECT description IS NOT NULL FROM scfd.post_publishers WHERE key = 'afisha'")).Should().BeTrue();
        (await ScalarAsync<string>("SELECT string_agg(conname, ',' ORDER BY conname) FROM pg_constraint WHERE conrelid = 'scfd.post_publishers'::regclass AND contype = 'c'"))
            .Should().Be("ck_post_publishers_description,ck_post_publishers_key,ck_post_publishers_name");
        await FailsAsync("UPDATE scfd.post_publishers SET name = '  '", "ck_post_publishers_name");
        await FailsAsync("UPDATE scfd.post_publishers SET description = ' '", "ck_post_publishers_description");
        await ExecuteAsync(MigrationSql("058-declared-flag", "Apply"));
    }

    [Fact]
    public async Task ApplyPending_ShouldDropThePostSourceColumnDefaultsAndCreatedBy_AndRollbackShouldRestoreThem()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 55, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings", "060-publisher-update-time-required", "059-publisher-snake-keys", "058-declared-flag", "057-update-times", "056-drop-post-source-defaults");
        const string defaulted = """
            SELECT coalesce(string_agg(column_name::text, ',' ORDER BY column_name::text COLLATE "C"), '') FROM information_schema.columns
            WHERE table_schema = 'scfd' AND table_name = 'post_sources' AND column_default IS NOT NULL
              AND column_name IN ('permission', 'robots_policy', 'authority', 'retention_class', 'capability_policy', 'state', 'model_processing')
            """;
        const string all = "authority,capability_policy,model_processing,permission,retention_class,robots_policy,state";
        const string createdBy = "table_name = 'scfd.post_sources' AND column_name = 'created_by'";
        const string values = """
            SELECT concat_ws('|', permission, robots_policy, authority, retention_class, capability_policy, state, model_processing)
            FROM scfd.post_sources WHERE handle = 'before.uz'
            """;
        static string Unstated(string handle) => $"""
            INSERT INTO scfd.post_sources(id,family,handle,posture,state_since,created_at,post_publisher_id)
            VALUES(gen_random_uuid(),'site','{handle}','own_fetch',now(),now(),'00000000-0000-7000-8000-000000000056')
            """;
        (await ScalarAsync<string>(defaulted)).Should().Be(all);
        (await ColumnCountAsync(createdBy)).Should().Be(1);
        await ExecuteAsync("INSERT INTO scfd.post_publishers(id,key,name,description,created_at) VALUES('00000000-0000-7000-8000-000000000056','before','Before','A publisher.',now())");
        await ExecuteAsync(Unstated("before.uz"));

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal("056-drop-post-source-defaults", "057-update-times", "058-declared-flag", "059-publisher-snake-keys", "060-publisher-update-time-required", "061-drop-post-embeddings", "062-resource-usage", "063-capture-retention", "064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");

        (await ScalarAsync<string>(defaulted)).Should().BeEmpty();
        (await ColumnCountAsync(createdBy)).Should().Be(0);
        (await ScalarAsync<string>(values)).Should().Be("open|obey|50|standard|{}|active|off", "a standing row keeps what the defaults gave it");
        (await FluentActions.Awaiting(() => ExecuteAsync(Unstated("unstated.uz"))).Should().ThrowAsync<PostgresException>())
            .Which.SqlState.Should().Be(PostgresErrorCodes.NotNullViolation);
        await ExecuteAsync(MigrationSql("056-drop-post-source-defaults", "Apply"));

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 55, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings", "060-publisher-update-time-required", "059-publisher-snake-keys", "058-declared-flag", "057-update-times", "056-drop-post-source-defaults");
        (await ScalarAsync<string>(defaulted)).Should().Be(all);
        (await ColumnCountAsync(createdBy + " AND data_type = 'text' AND is_nullable = 'YES'")).Should().Be(1);
        (await ScalarAsync<long>("SELECT count(*) FROM scfd.post_sources WHERE created_by IS NULL")).Should().Be(1, "it comes back empty");
        await ExecuteAsync(Unstated("after.uz"));

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal("056-drop-post-source-defaults", "057-update-times", "058-declared-flag", "059-publisher-snake-keys", "060-publisher-update-time-required", "061-drop-post-embeddings", "062-resource-usage", "063-capture-retention", "064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");
        (await ScalarAsync<string>(defaulted)).Should().BeEmpty();
        (await ColumnCountAsync(createdBy)).Should().Be(0);
    }

    [Fact]
    public async Task ApplyPending_ShouldRewritePublisherKeysToSnakeCase_KeepingATurnedOffEntryOff()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 58, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings", "060-publisher-update-time-required", "059-publisher-snake-keys");
        Guid tenant = Guid.NewGuid(), subscription = Guid.NewGuid();
        const string selectorBefore = """{"postSources":{"include":[{"postPublisherId":"p1","context":{"postPublisher":"uz-tourism","sourceName":"Uz-Tourism"}},{"postPublisherId":"p2"}],"exclude":[{"postPublisherId":"p3","context":{"postPublisher":"olx-uz","postSourceChannel":"committee-telegram"}}]},"domains":[{"key":"style-fashion"}]}""";
        const string selectorAfter = """{"postSources":{"include":[{"postPublisherId":"p1","context":{"postPublisher":"uz_tourism","sourceName":"Uz-Tourism"}},{"postPublisherId":"p2"}],"exclude":[{"postPublisherId":"p3","context":{"postPublisher":"olx_uz","postSourceChannel":"committee-telegram"}}]},"domains":[{"key":"style-fashion"}]}""";
        const string contextBefore = """{"catalog":"ocharo-fashion","postPublisher":"uz-tourism","postSourceChannel":"committee-telegram"}""";
        const string contextAfter = """{"catalog":"ocharo-fashion","postPublisher":"uz_tourism","postSourceChannel":"committee-telegram"}""";
        const string delivered = """{"context":{"postPublisher":"uz-tourism"}}""";
        await ExecuteAsync($$$"""
            INSERT INTO scfd.post_publishers(id,key,name,description,created_at,is_declared)
            SELECT gen_random_uuid(), v.key, v.key, 'A publisher.', timestamptz '2026-01-01Z' + v.n * interval '1 minute', true
            FROM (VALUES (1,'uz-tourism'), (2,'olx-uz'), (3,'etagi-tashkent'), (4,'afisha'), (5,'twin-key'), (6,'twin--key')) AS v(n,key);
            INSERT INTO scfd.catalog_sources(key,turned_on,changed_by) VALUES
                ('ocharo.uz-tourism',false,'subject-1'), ('marketplace.olx-uz',false,'subject-1'),
                ('marketplace.etagi-tashkent',true,'subject-1'), ('ocharo.afisha',false,'subject-1');
            INSERT INTO scfd.post_sources(id,family,handle,posture,state_since,created_at,post_publisher_id,catalog_key,permission,robots_policy,authority,retention_class,capability_policy,state,model_processing,is_declared)
            SELECT gen_random_uuid(), 'site', v.handle, 'own_fetch', now(), now(), p.id, v.catalog_key, 'open','obey',50,'standard',jsonb_build_object(),'active','off',true
            FROM (VALUES ('tourism.uz','ocharo.uz-tourism','uz-tourism'), ('www.olx.uz','marketplace.olx-uz','olx-uz'),
                         ('tashkent.etagi.com','marketplace.etagi-tashkent','etagi-tashkent'), ('afisha.uz','ocharo.afisha','afisha'))
                     AS v(handle,catalog_key,publisher)
            JOIN scfd.post_publishers p ON p.key = v.publisher;
            INSERT INTO scfd.tenants(id,slug,name,created_at) VALUES('{{{tenant}}}','events','Events',now());
            INSERT INTO scfd.subscriptions(id,tenant_id,kind,mode,name,selector,context,selector_version,created_at)
            VALUES('{{{subscription}}}','{{{tenant}}}','selector','pull','ocharo-events','{{{selectorBefore}}}','{{{contextBefore}}}',1,now());
            INSERT INTO scfd.subscription_selectors(subscription_id,version,selector,created_at)
            VALUES('{{{subscription}}}',1,'{{{selectorBefore}}}',now());
            INSERT INTO scfd.subscription_event(subscription_id,event_id,item_id,type,occurred_at,matched,payload)
            VALUES('{{{subscription}}}',gen_random_uuid(),'item-1','post.new',now(),'{{{delivered}}}','{{{delivered}}}');
            """);

        const string keys = "SELECT string_agg(key, ',' ORDER BY created_at) FROM scfd.post_publishers";
        const string entries = """SELECT string_agg(key || ':' || {flag}, ',' ORDER BY key COLLATE "C") FROM scfd.catalog_sources""";
        const string off = """
            SELECT string_agg(s.handle || '=' || c.key, ',' ORDER BY s.handle COLLATE "C")
            FROM scfd.post_sources s JOIN scfd.catalog_sources c ON c.key = s.catalog_key
            WHERE NOT c.{flag}
            """;

        async Task ShouldHold(bool snake)
        {
            string Form(string value) => snake ? value.Replace('-', '_') : value;
            var flag = snake ? "is_turned_on" : "turned_on";
            (await ScalarAsync<string>(keys)).Should().Be(snake
                ? "uz_tourism,olx_uz,etagi_tashkent,afisha,twin_key,twin_key_2"
                : "uz-tourism,olx-uz,etagi-tashkent,afisha,twin-key,twin-key-2");
            (await ScalarAsync<string>(entries.Replace("{flag}", flag))).Should().Be(
                $"marketplace.{Form("etagi-tashkent")}:true,marketplace.{Form("olx-uz")}:false,ocharo.afisha:false,ocharo.{Form("uz-tourism")}:false");
            (await ScalarAsync<string>(off.Replace("{flag}", flag))).Should().Be(
                $"afisha.uz=ocharo.afisha,tourism.uz=ocharo.{Form("uz-tourism")},www.olx.uz=marketplace.{Form("olx-uz")}",
                "a turned-off entry stays off for its sources");
            var selector = snake ? selectorAfter : selectorBefore;
            (await ScalarAsync<bool>($"SELECT selector = '{selector}'::jsonb AND context = '{(snake ? contextAfter : contextBefore)}'::jsonb FROM scfd.subscriptions"))
                .Should().BeTrue();
            (await ScalarAsync<bool>($"SELECT selector = '{selector}'::jsonb FROM scfd.subscription_selectors")).Should().BeTrue();
            (await ScalarAsync<bool>($"SELECT matched = '{delivered}'::jsonb AND payload = '{delivered}'::jsonb FROM scfd.subscription_event"))
                .Should().BeTrue("the delivered history stays");
        }

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal("059-publisher-snake-keys", "060-publisher-update-time-required", "061-drop-post-embeddings", "062-resource-usage", "063-capture-retention", "064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");
        await ShouldHold(snake: true);
        (await ScalarAsync<string>("SELECT string_agg(key, ',' ORDER BY created_at) FROM scfd.post_publishers WHERE updated_at = created_at"))
            .Should().Be("afisha", "only a rewritten publisher is updated");
        foreach (var refused in new[] { "afisha-uz", "ocharo/afisha", "_afisha", "afisha_", "afisha__uz", "Afisha", "" })
            await FailsAsync($"UPDATE scfd.post_publishers SET key = '{refused}' WHERE key = 'afisha'", "ck_post_publishers_key");
        await ExecuteAsync(MigrationSql("059-publisher-snake-keys", "Apply"));
        await ShouldHold(snake: true);

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 58, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings", "060-publisher-update-time-required", "059-publisher-snake-keys");
        await ShouldHold(snake: false);
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal("059-publisher-snake-keys", "060-publisher-update-time-required", "061-drop-post-embeddings", "062-resource-usage", "063-capture-retention", "064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");
        await ShouldHold(snake: true);
    }

    [Fact]
    public async Task ApplyPending_ShouldRequireThePublisherUpdateTime_TakingTheCreationTimeWhereThereIsNone()
    {
        const string updateTime = "table_name = 'scfd.post_publishers' AND column_name = 'updated_at' AND is_nullable = ";
        const string times = """
            SELECT string_agg(key || '=' || to_char(updated_at AT TIME ZONE 'UTC', 'YYYY-MM-DD'), ',' ORDER BY key)
            FROM scfd.post_publishers
            """;
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 59, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings", "060-publisher-update-time-required");
        await ExecuteAsync("""
            INSERT INTO scfd.post_publishers(id,key,name,description,created_at,updated_at,is_declared) VALUES
                (gen_random_uuid(),'saved','Saved','A publisher.',timestamptz '2026-01-01Z',timestamptz '2026-02-01Z',true),
                (gen_random_uuid(),'unsaved','Unsaved','A publisher.',timestamptz '2026-01-01Z',NULL,true);
            """);

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal("060-publisher-update-time-required", "061-drop-post-embeddings", "062-resource-usage", "063-capture-retention", "064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");

        (await ScalarAsync<string>(times)).Should().Be("saved=2026-02-01,unsaved=2026-01-01");
        (await ColumnCountAsync(updateTime + "'NO'")).Should().Be(1);
        (await ColumnCountAsync("table_name = 'scfd.post_sources' AND column_name = 'updated_at' AND is_nullable = 'YES'")).Should().Be(1);
        (await FluentActions.Awaiting(() => ExecuteAsync("UPDATE scfd.post_publishers SET updated_at = NULL")).Should().ThrowAsync<PostgresException>())
            .Which.SqlState.Should().Be(PostgresErrorCodes.NotNullViolation);
        await ExecuteAsync(MigrationSql("060-publisher-update-time-required", "Apply"));

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 59, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings", "060-publisher-update-time-required");
        (await ColumnCountAsync(updateTime + "'YES'")).Should().Be(1);
        (await ScalarAsync<string>(times)).Should().Be("saved=2026-02-01,unsaved=2026-01-01");
    }

    [Fact]
    public async Task ApplyPending_ShouldDropThePostEmbeddingsAndKeepThePostTexts_AndRollbackShouldRestoreTheTableEmpty()
    {
        const string exists = "SELECT to_regclass('scfd.post_embeddings') IS NOT NULL";
        const string rows = "SELECT count(*) FROM scfd.post_embeddings";
        const string shape = """
            SELECT concat_ws(' | ',
                (SELECT string_agg(attname || ' ' || format_type(atttypid, atttypmod) || ' ' || attnotnull::text, ', ' ORDER BY attnum)
                 FROM pg_attribute WHERE attrelid = 'scfd.post_embeddings'::regclass AND attnum > 0 AND NOT attisdropped),
                (SELECT string_agg(conname || ' ' || pg_get_constraintdef(oid), ', ' ORDER BY conname)
                 FROM pg_constraint WHERE conrelid = 'scfd.post_embeddings'::regclass),
                (SELECT string_agg(indexdef, ', ' ORDER BY indexname)
                 FROM pg_indexes WHERE schemaname = 'scfd' AND tablename = 'post_embeddings'))
            """;
        var before = new ServiceCollection().AddLogging();
        before.AddKeyedSingleton<IDbConnectionFactory>(ScfdModuleConstants.MigrationSetName,
            (_, _) => new DataSourceConnectionFactory(NpgsqlDataSource.Create(connectionString)));
        before.AddDatabaseBespokeMigrationSet(ScfdModuleConstants.MigrationSetName,
            _ => new ThroughBroker("060-publisher-update-time-required"));
        await using (var formerHost = before.BuildServiceProvider())
        {
            Unwrap(await formerHost.GetRequiredService<IMigrationSetRegistry>().GetRunner(ScfdModuleConstants.MigrationSetName)
                .ApplyPendingAsync("before", CancellationToken.None)).Should().Equal(Migrations.Take(60));
        }

        await ExecuteAsync("""
            INSERT INTO scfd.posts (id, kind, state_since, first_seen_at, last_changed_at, base, field_prov)
            VALUES ('00000000-0000-0000-0000-0000000000e1', 'event', now(), now(), now(), '{}', '{}');
            INSERT INTO scfd.post_embeddings (post_id, model, content_hash, embedding)
            VALUES ('00000000-0000-0000-0000-0000000000e1', 'fixture', decode(repeat('00', 32), 'hex'), ARRAY[1, 0]::real[]);
            """);
        var standing = await ScalarAsync<string>(shape);

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal("061-drop-post-embeddings", "062-resource-usage", "063-capture-retention", "064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");

        (await ScalarAsync<bool>(exists)).Should().BeFalse();
        (await ScalarAsync<bool>("SELECT to_regclass('scfd.post_texts') IS NOT NULL")).Should().BeTrue();
        (await ScalarAsync<long>("SELECT count(*) FROM scfd.posts")).Should().Be(1);
        await ExecuteAsync(MigrationSql("061-drop-post-embeddings", "Apply"));

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 60, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings");
        (await ScalarAsync<string>(shape)).Should().Be(standing);
        (await ScalarAsync<long>(rows)).Should().Be(0);
        await ExecuteAsync(MigrationSql("061-drop-post-embeddings", "Rollback"));
        (await ScalarAsync<string>(shape)).Should().Be(standing);
    }

    [Fact]
    public async Task ApplyPending_ShouldRenameUsageToResourceUsageAndKeepTheRows_AndRollbackShouldRestoreTheNames()
    {
        const string shape = """
            SELECT concat_ws(' | ', c.relname,
                (SELECT string_agg(attname, ', ' ORDER BY attnum) FROM pg_attribute WHERE attrelid = c.oid AND attnum > 0 AND NOT attisdropped),
                (SELECT string_agg(conname, ', ' ORDER BY conname COLLATE "C") FROM pg_constraint WHERE conrelid = c.oid),
                (SELECT string_agg(indexname, ', ' ORDER BY indexname COLLATE "C") FROM pg_indexes WHERE schemaname = 'scfd' AND tablename = c.relname))
            FROM pg_class c WHERE c.relnamespace = 'scfd'::regnamespace AND c.relkind = 'r' AND c.relname IN ('usage', 'resource_usage')
            """;
        const string former = "usage | id, at, run_id, work_item_id, pipeline_id, tenant_id, subscription_id, provider_account, host_key, lane, meter, units, "
            + "usd_estimated, usd_billed, source | ck_usage_meter, ck_usage_source, pk_usage, usage_at_not_null, usage_id_not_null, "
            + "usage_meter_not_null, usage_source_not_null, usage_units_not_null | ix_usage_pipeline, ix_usage_run, ix_usage_tenant, pk_usage";
        const string renamed = "resource_usage | id, at, run_id, work_item_id, pipeline_id, tenant_id, subscription_id, provider_account, host_key, lane, resource, units, "
            + "usd_estimated, usd_billed, source | ck_resource_usage_resource, ck_resource_usage_source, pk_resource_usage, resource_usage_at_not_null, "
            + "resource_usage_id_not_null, resource_usage_resource_not_null, resource_usage_source_not_null, resource_usage_units_not_null "
            + "| ix_resource_usage_pipeline, ix_resource_usage_run, ix_resource_usage_tenant, pk_resource_usage";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 61, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage");
        (await ScalarAsync<string>(shape)).Should().Be(former);
        await ExecuteAsync("""
            INSERT INTO scfd.usage (id, at, meter, units, source)
            VALUES ('00000000-0000-0000-0000-0000000000a1', now(), 'bytes', 42, 'estimate')
            """);

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal("062-resource-usage", "063-capture-retention", "064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");

        (await ScalarAsync<string>(shape)).Should().Be(renamed);
        (await ScalarAsync<string>("SELECT resource || ' ' || units::bigint FROM scfd.resource_usage")).Should().Be("bytes 42");
        await ExecuteAsync(MigrationSql("062-resource-usage", "Apply"));
        (await ScalarAsync<string>(shape)).Should().Be(renamed);

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 61, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage");
        (await ScalarAsync<string>(shape)).Should().Be(former);
        (await ScalarAsync<string>("SELECT meter || ' ' || units::bigint FROM scfd.usage")).Should().Be("bytes 42");
        await ExecuteAsync(MigrationSql("062-resource-usage", "Rollback"));
        (await ScalarAsync<string>(shape)).Should().Be(former);
    }

    [Fact]
    public async Task ApplyPending_ShouldKeepCaptureBodiesSixtyDays_LeavingShorterLimits_AndRollbackShouldRestoreThem()
    {
        const string limits = """
            SELECT string_agg(key || '=' || COALESCE((extract(epoch FROM raw_ttl) / 86400)::int::text, '-'), ',' ORDER BY key)
            FROM scfd.retention_policies
            """;
        const string expiries = """
            SELECT string_agg(retention_class || '=' || COALESCE((extract(epoch FROM expires_at - captured_at) / 86400)::int::text, '-'),
                ',' ORDER BY retention_class)
            FROM scfd.captures
            """;
        const string seeded = "intake=-,meta=30,standard=365,telegram=365,x=-,youtube=0";
        const string moved = "intake=60,meta=30,standard=60,telegram=60,x=60,youtube=0";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 62, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention");
        (await ScalarAsync<string>(limits)).Should().Be(seeded);
        await ExecuteAsync("""
            INSERT INTO scfd.captures (id, post_source_id, captured_at, request_url, final_url, posture, raw_hash, content_hash,
                body_inline, retention_class, expires_at)
            SELECT gen_random_uuid(), gen_random_uuid(), timestamptz '2026-10-01Z', 'https://a.test', 'https://a.test', 'ownfetch',
                decode(repeat('00', 32), 'hex'), decode(repeat('00', 32), 'hex'),
                CASE WHEN key = 'youtube' THEN NULL ELSE decode('01', 'hex') END, key, timestamptz '2026-10-01Z' + raw_ttl
            FROM scfd.retention_policies
            """);

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal("063-capture-retention", "064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");

        (await ScalarAsync<string>(limits)).Should().Be(moved);
        (await ScalarAsync<string>(expiries)).Should().Be(moved);
        await ExecuteAsync(MigrationSql("063-capture-retention", "Apply"));
        (await ScalarAsync<string>(expiries)).Should().Be(moved);

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 62, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention");
        (await ScalarAsync<string>(limits)).Should().Be(seeded);
        (await ScalarAsync<string>(expiries)).Should().Be(seeded);
        (await ScalarAsync<long>("SELECT count(*) FROM scfd.captures WHERE body_inline IS NOT NULL")).Should().Be(5);
    }

    [Fact]
    public async Task ApplyPending_ShouldIndexOnlyTheCaptureBodiesStillToScrub_AndRollbackShouldDropIt()
    {
        const string index = "SELECT COALESCE((SELECT indexdef FROM pg_indexes WHERE schemaname = 'scfd' AND indexname = 'ix_captures_body_expiry'), '')";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        (await ScalarAsync<string>(index)).Should().Contain("(expires_at) WHERE ((scrubbed_at IS NULL) AND (body_inline IS NOT NULL))");

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 63, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index");
        (await ScalarAsync<string>(index)).Should().BeEmpty();

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal("064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");
        await ExecuteAsync(MigrationSql("064-capture-scrub-index", "Apply"));
        (await ScalarAsync<string>(index)).Should().NotBeEmpty();
    }

    [Fact]
    public async Task ApplyPending_ShouldDropTheFirstExpiryIndex_AndRollbackShouldBuildItAgain()
    {
        const string index = "SELECT COALESCE((SELECT indexdef FROM pg_indexes WHERE schemaname = 'scfd' AND indexname = 'ix_captures_expiry'), '')";
        const string partitionIndexes = "SELECT count(*) FROM pg_inherits WHERE inhparent = to_regclass('scfd.ix_captures_expiry')";
        const string partitions = "SELECT count(*) FROM pg_inherits WHERE inhparent = 'scfd.captures'::regclass";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        (await ScalarAsync<string>(index)).Should().BeEmpty();

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 64, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index");
        (await ScalarAsync<string>(index)).Should().Contain("(expires_at) WHERE (scrubbed_at IS NULL)");
        (await ScalarAsync<long>(partitionIndexes)).Should().Be(await ScalarAsync<long>(partitions));

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal("065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");
        await ExecuteAsync(MigrationSql("065-drop-capture-expiry-index", "Apply"));
        (await ScalarAsync<string>(index)).Should().BeEmpty();
    }

    [Fact]
    public async Task ApplyPending_ShouldReadTheOldStageKindsInDeliveredLinksAsWorkKinds_AndRollbackShouldRestoreOnlyThose()
    {
        const string migration = "066-payload-stage-kinds";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 65, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", migration);
        static string Link(int index, string? kind) =>
            $$"""{"id":"00000000-0000-7000-8000-00000000000{{index}}","postSourceId":"00000000-0000-7000-8000-0000000000aa","externalKey":"{{index}}","url":"https://afisha.uz/{{index}}","state":"live","role":"primary"{{(kind is null ? "" : $",\"lastCheckRunKind\":\"{kind}\"")}}}""";
        // The base repeats an old word, which is no link's run kind and stays.
        static string Payload(params string?[] kinds) =>
            $$"""{"revision":1,"base":{"title":"Show","eventKind":"discover"},"links":[{{string.Join(',', kinds.Select((kind, index) => Link(index, kind)))}}]}""";
        static PostLinkModel[] Links(string payload) =>
            JsonDocument.Parse(payload).RootElement.GetProperty("links").Deserialize<PostLinkModel[]>(JsonOptionsConstants.Default)!;
        var old = Payload("discover", "harvest", "process", "capture", null);
        var renamed = Payload("post_preview_capture", "post_follow_up_capture", "post_content_processing", "capture", null);
        var settled = Payload("capture", null);
        // One link was written before 035 and one after it.
        var mixed = Payload("post_preview_capture", "harvest");
        Guid tenant = Guid.NewGuid(), subscription = Guid.NewGuid();
        string Event(string item, string payload) =>
            $"INSERT INTO scfd.subscription_event(subscription_id,event_id,item_id,type,occurred_at,payload) VALUES('{subscription}',gen_random_uuid(),'{item}','post.new',now(),'{payload}');";
        await ExecuteAsync($$"""
            INSERT INTO scfd.tenants(id,slug,name,created_at) VALUES('{{tenant}}','events','Events',now());
            INSERT INTO scfd.subscriptions(id,tenant_id,kind,mode,name,selector,context,selector_version,created_at)
            VALUES('{{subscription}}','{{tenant}}','selector','pull','ocharo-events','{}','{}',1,now());
            {{Event("old", old)}}
            {{Event("mixed", mixed)}}
            {{Event("purged", old)}}
            {{Event("renamed", renamed)}}
            {{Event("settled", settled)}}
            {{Event("unlinked", """{"links":null}""")}}
            INSERT INTO scfd.subscription_event(subscription_id,event_id,item_id,type,occurred_at,payload)
            VALUES('{{subscription}}',gen_random_uuid(),'empty','link.state',now(),NULL);
            """);
        const string Stored = "SELECT payload::text FROM scfd.subscription_event WHERE item_id = 'old'";
        const string Untouched = "SELECT string_agg(item_id || ':' || xmin::text, ',' ORDER BY item_id) FROM scfd.subscription_event WHERE item_id NOT IN ('old', 'mixed', 'purged')";
        const string Versions = "SELECT string_agg(item_id || ':' || xmin::text, ',' ORDER BY item_id) FROM scfd.subscription_event";
        const string Records = """
            SELECT string_agg(e.item_id || ' ' || array_to_string(r.path, '.') || '=' || r.old_value, ', ' ORDER BY e.item_id COLLATE "C", r.path)
            FROM scfd.stage_kind_rewrites r JOIN scfd.subscription_event e USING (event_id)
            """;
        const string RecordVersions = "SELECT string_agg(event_id::text || array_to_string(path, '.') || ':' || xmin::text, ',' ORDER BY event_id, path) FROM scfd.stage_kind_rewrites";
        const string TableGone = "SELECT to_regclass('scfd.stage_kind_rewrites') IS NULL";
        Task<bool> IsHolding(string item, string payload) =>
            ScalarAsync<bool>($"SELECT payload = '{payload}'::jsonb FROM scfd.subscription_event WHERE item_id = '{item}'");
        var before = await ScalarAsync<string>(Stored);
        FluentActions.Invoking(() => Links(before)).Should().Throw<JsonException>("no work kind has an old name");
        var untouched = await ScalarAsync<string>(Untouched);

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(migration, "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");

        var links = Links(await ScalarAsync<string>(Stored));
        links.Select(link => link.LastCheckRunKind).Should().Equal(
            WorkKind.PostPreviewCapture, WorkKind.PostFollowUpCapture, WorkKind.PostContentProcessing, WorkKind.Capture, null);
        links.Select(link => link.ExternalKey).Should().Equal("0", "1", "2", "3", "4");
        (await IsHolding("old", renamed)).Should().BeTrue("only the links' run kinds change");
        (await ScalarAsync<string>(Untouched)).Should().Be(untouched, "an event without an old value is not rewritten");
        (await ScalarAsync<string>(Records)).Should().Be(
            "mixed links.1.lastCheckRunKind=harvest, "
            + "old links.0.lastCheckRunKind=discover, old links.1.lastCheckRunKind=harvest, old links.2.lastCheckRunKind=process, "
            + "purged links.0.lastCheckRunKind=discover, purged links.1.lastCheckRunKind=harvest, purged links.2.lastCheckRunKind=process");

        // An event written since 035 arrives, and a recorded one goes.
        await ExecuteAsync(Event("later", renamed) + "DELETE FROM scfd.subscription_event WHERE item_id = 'purged';");
        var versions = await ScalarAsync<string>(Versions);
        var records = await ScalarAsync<string>(RecordVersions);
        await ExecuteAsync(MigrationSql(migration, "Apply"));
        (await ScalarAsync<string>(Versions)).Should().Be(versions, "a rerun finds nothing left to do");
        (await ScalarAsync<string>(RecordVersions)).Should().Be(records, "a rerun records nothing new and loses no record");

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 65, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", migration);

        (await IsHolding("old", old)).Should().BeTrue();
        (await IsHolding("mixed", mixed)).Should().BeTrue("only the recorded path takes its old name");
        (await IsHolding("renamed", renamed)).Should().BeTrue("Apply did not change it");
        (await IsHolding("later", renamed)).Should().BeTrue("Apply did not change it");
        Links(await ScalarAsync<string>("SELECT payload::text FROM scfd.subscription_event WHERE item_id = 'later'"))
            .Select(link => link.LastCheckRunKind).Should().Equal(
                WorkKind.PostPreviewCapture, WorkKind.PostFollowUpCapture, WorkKind.PostContentProcessing, WorkKind.Capture, null);
        (await IsHolding("settled", settled)).Should().BeTrue();
        (await ScalarAsync<long>("SELECT count(*) FROM scfd.subscription_event WHERE item_id = 'purged'")).Should().Be(0);
        (await ScalarAsync<bool>(TableGone)).Should().BeTrue();
        var restored = await ScalarAsync<string>(Versions);
        await ExecuteAsync(MigrationSql(migration, "Rollback"));
        (await ScalarAsync<string>(Versions)).Should().Be(restored, "a second rollback changes nothing");
    }

    [Fact]
    public async Task ApplyPending_ShouldRewriteTheOldEntityTypeInTagFlagsAndTaggingEvals_AndRollbackShouldRestoreOnlyThose()
    {
        const string migration = "068-subject-type-values";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 67, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", migration);
        static string Tag(int post, string flags) =>
            "INSERT INTO scfd.post_tags(post_id,content_hash,revision,subject_type,timeframe,flags,status,created_at) "
            + $"VALUES('00000000-0000-7000-8000-00000000000{post}',decode(repeat('ab',32),'hex'),1,'event','past','{flags}','done',now());";
        static string Flag(string field) => $$"""{"field":"{{field}}","reason":"unsure","proposed":null}""";
        static string Answer(string key) =>
            $$"""{"{{key}}":"event","about":"entityType","flags":[{{Flag("timeframe")}},{{Flag(key)}}]}""";
        // The eval tables are the AI module's own, cut to the columns the migration reads; host-case is a use case SCFD does
        // not own.
        await ExecuteAsync($$"""
            INSERT INTO scfd.posts(id,kind,state_since,first_seen_at,last_changed_at)
            SELECT ('00000000-0000-7000-8000-00000000000' || n)::uuid,'event',now(),now(),now() FROM generate_series(1,4) n;
            {{Tag(1, $"[{Flag("entityType")},{Flag("timeframe")},{Flag("entityType")}]")}}
            {{Tag(2, $"[{Flag("subjectType")}]")}}
            {{Tag(3, $"[{Flag("entityType")}]")}}
            CREATE SCHEMA ai;
            CREATE TABLE ai.ai_eval_sets (key varchar(64) PRIMARY KEY, use_case varchar(64) NOT NULL, score_fields text[] NOT NULL, severe_misses text[] NOT NULL);
            CREATE TABLE ai.ai_eval_items (id integer PRIMARY KEY, set_key varchar(64) NOT NULL, expected jsonb NOT NULL);
            CREATE TABLE ai.ai_eval_batches (id integer PRIMARY KEY, set_key varchar(64) NOT NULL, score_fields text[] NOT NULL, severe_misses text[] NOT NULL);
            CREATE TABLE ai.ai_eval_batch_items (batch_id integer, item_id integer, expected jsonb NOT NULL, PRIMARY KEY (batch_id, item_id));
            CREATE TABLE ai.ai_eval_runs (id integer PRIMARY KEY, use_case varchar(64) NOT NULL);
            CREATE TABLE ai.ai_eval_scores (run_id integer, item_id integer, expected jsonb NULL, answer jsonb NULL, misses text[] NOT NULL, PRIMARY KEY (run_id, item_id));
            INSERT INTO ai.ai_eval_sets VALUES ('tags', 'post-tags', '{timeframe,entityType}', '{entityType:event>none}'),
                ('host', 'host-case', '{entityType}', '{entityType:a>b}');
            INSERT INTO ai.ai_eval_items VALUES (1, 'tags', '{{Answer("entityType")}}'), (2, 'host', '{{Answer("entityType")}}');
            INSERT INTO ai.ai_eval_batches VALUES (1, 'tags', '{entityType}', '{entityType:event>none}'), (2, 'host', '{entityType}', '{}');
            INSERT INTO ai.ai_eval_batch_items VALUES (1, 1, '{{Answer("entityType")}}'), (2, 2, '{{Answer("entityType")}}');
            INSERT INTO ai.ai_eval_runs VALUES (1, 'post-tags'), (2, 'host-case');
            INSERT INTO ai.ai_eval_scores VALUES (1, 1, '{{Answer("entityType")}}', '{"entityType":"none"}', '{timeframe:past>upcoming,entityType:event>none}'),
                (2, 2, NULL, '{"entityType":"none"}', '{entityType:a>b}');
            """);
        const string Flags = """
            SELECT string_agg(right(post_id::text, 1) || ':' || (SELECT string_agg(f ->> 'field', '+' ORDER BY n)
                FROM jsonb_array_elements(flags) WITH ORDINALITY AS entry(f, n)), ' ' ORDER BY post_id) FROM scfd.post_tags
            """;
        const string Evals = """
            SELECT string_agg(line, E'\n' ORDER BY line COLLATE "C") FROM (
                SELECT concat_ws(' ', 'set', key, score_fields::text, severe_misses::text) AS line FROM ai.ai_eval_sets
                UNION ALL SELECT concat_ws(' ', 'item', id, expected::text) FROM ai.ai_eval_items WHERE id < 3
                UNION ALL SELECT concat_ws(' ', 'batch', id, score_fields::text, severe_misses::text) FROM ai.ai_eval_batches
                UNION ALL SELECT concat_ws(' ', 'pinned', item_id, expected::text) FROM ai.ai_eval_batch_items
                UNION ALL SELECT concat_ws(' ', 'score', item_id, expected::text, answer::text, misses::text) FROM ai.ai_eval_scores) AS lines
            """;
        const string RecordVersions = "SELECT string_agg(target || array_to_string(row_key, '.') || array_to_string(path, '.') || ':' || xmin::text, ',' ORDER BY target, row_key, path) FROM scfd.subject_type_rewrites";
        const string Records = "SELECT string_agg(target || ' ' || n, ', ' ORDER BY target COLLATE \"C\") FROM (SELECT target, count(*) AS n FROM scfd.subject_type_rewrites GROUP BY target) AS counted";
        // Whatever holds the old name as a key, a flag field, a score field or a miss; the about text repeats it and stays.
        static long Old(string text) => System.Text.RegularExpressions.Regex.Count(text, "\"entityType\":|\"field\": \"entityType\"|[{,]entityType[,}:]");
        var flagsBefore = await ScalarAsync<string>(Flags);
        var evalsBefore = await ScalarAsync<string>(Evals);

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(migration, "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");

        (await ScalarAsync<string>(Flags)).Should().Be("1:subjectType+timeframe+subjectType 2:subjectType 3:subjectType");
        var evals = await ScalarAsync<string>(Evals);
        var lines = evals.Split('\n');
        lines.Where(line => line.StartsWith("set host", StringComparison.Ordinal) || line.StartsWith("item 2", StringComparison.Ordinal)
                || line.StartsWith("batch 2", StringComparison.Ordinal) || line.StartsWith("pinned 2", StringComparison.Ordinal)
                || line.StartsWith("score 2", StringComparison.Ordinal))
            .Should().Equal(evalsBefore.Split('\n').Where(line => line.StartsWith("set host", StringComparison.Ordinal)
                || line.StartsWith("item 2", StringComparison.Ordinal) || line.StartsWith("batch 2", StringComparison.Ordinal)
                || line.StartsWith("pinned 2", StringComparison.Ordinal) || line.StartsWith("score 2", StringComparison.Ordinal)),
                "another use case's records are its host's");
        lines.Should().Contain(["set tags {timeframe,subjectType} {subjectType:event>none}", "batch 1 {subjectType} {subjectType:event>none}"]);
        var tagging = string.Join('\n', lines.Where(line => line.StartsWith("item 1", StringComparison.Ordinal)
            || line.StartsWith("pinned 1", StringComparison.Ordinal) || line.StartsWith("score 1", StringComparison.Ordinal)));
        Old(tagging).Should().Be(0);
        tagging.Should().Contain("\"about\": \"entityType\"").And.Contain("{timeframe:past>upcoming,subjectType:event>none}")
            .And.Contain("{\"subjectType\": \"none\"}");
        (await ScalarAsync<string>(Records)).Should().Be(
            "ai_eval_batch_items.expected 2, ai_eval_batches.score_fields 1, ai_eval_batches.severe_misses 1, ai_eval_items.expected 2, "
            + "ai_eval_scores.answer 1, ai_eval_scores.expected 2, ai_eval_scores.misses 1, ai_eval_sets.score_fields 1, "
            + "ai_eval_sets.severe_misses 1, post_tags.flags 3");

        // A tag row and an eval item written since arrive, and a recorded tag row is tagged again.
        await ExecuteAsync($$"""
            {{Tag(4, $"[{Flag("subjectType")}]")}}
            UPDATE scfd.post_tags SET created_at = created_at + interval '1 minute' WHERE post_id = '00000000-0000-7000-8000-000000000003';
            INSERT INTO ai.ai_eval_items VALUES (3, 'tags', '{{Answer("subjectType")}}');
            """);
        const string Written = "SELECT expected::text FROM ai.ai_eval_items WHERE id = 3";
        var written = await ScalarAsync<string>(Written);
        var records = await ScalarAsync<string>(RecordVersions);
        await ExecuteAsync(MigrationSql(migration, "Apply"));
        (await ScalarAsync<string>(RecordVersions)).Should().Be(records, "a rerun records nothing new and loses no record");
        (await ScalarAsync<string>(Evals)).Should().Be(evals, "a rerun finds nothing left to do");

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 67, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", migration);

        (await ScalarAsync<string>(Flags)).Should().Be(flagsBefore.Replace("3:entityType", "3:subjectType") + " 4:subjectType",
            "only the recorded values of the rows that were rewritten take the old name");
        (await ScalarAsync<string>(Evals)).Should().Be(evalsBefore);
        (await ScalarAsync<string>(Written)).Should().Be(written, "Apply did not change it");
        (await ScalarAsync<bool>("SELECT to_regclass('scfd.subject_type_rewrites') IS NULL")).Should().BeTrue();
        await ExecuteAsync(MigrationSql(migration, "Rollback"));
        (await ScalarAsync<string>(Evals)).Should().Be(evalsBefore, "a second rollback changes nothing");
    }

    [Fact]
    public async Task ApplyPending_ShouldRenameTheBooleanAndLastUpdateKeys_AndRollbackShouldRestoreOnlyThose()
    {
        const string migration = "069-predicate-and-update-keys";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 68, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", migration);
        static string Id(int n) => $"00000000-0000-7000-8000-{n:D12}";
        static string Delivered(int n, string key) =>
            "INSERT INTO scfd.subscription_event(subscription_id,event_id,type,post_id,revision,item_id,occurred_at,reason,payload) "
            + $"VALUES('{Id(90)}','{Id(n)}','post.new','{Id(91)}',{n},'item-{n}',now(),'backfill','{{\"{key}\":\"2026-01-02T03:04:05+00:00\",\"state\":\"live\"}}');";
        static string Event(int n, string key) =>
            "INSERT INTO scfd.subject_events(event_id,subject_id,subject_type,domain,type,occurred_at,payload) "
            + $"VALUES('{Id(n)}','{Id(92)}','event','travel','occurrence.confirmed',now(),"
            + $"'{{\"name\":\"predicted\",\"occurrence\":{{\"{key}\":false,\"status\":\"scheduled\"}},\"previous\":{{\"{key}\":true}}}}');";
        static string Run(int n, string pinned, string turnedOn, string enabled, string aiAllowed, string restricted,
            string disabled, string optional) =>
            "INSERT INTO scfd.runs(id,pipeline_id,kind,trigger,scheduled_for,queued_at,status,frozen) "
            + $"VALUES('{Id(n)}','{Id(n)}','capture','manual',now(),now(),'queued',"
            + $"'{{\"pipeline\":{{\"{pinned}\":true,\"name\":\"pinned\",\"scope\":{{\"{restricted}\":true}},"
            + $"\"schedules\":[{{\"{enabled}\":true,\"stage\":{{\"{disabled}\":true}}}},{{\"{enabled}\":false,\"stage\":null}}],"
            + $"\"steps\":{{\"enabled\":{{\"{enabled}\":null,\"lane\":\"static\"}}}}}},"
            + $"\"postSource\":{{\"{turnedOn}\":false,\"{aiAllowed}\":true}},\"stage\":{{\"{disabled}\":false}},"
            + $"\"adapter\":{{\"steps\":[{{\"key\":\"optional\",\"{optional}\":false}}]}}}}');";
        static string Scope(int n, string restricted) =>
            "INSERT INTO scfd.pipelines(id,post_source_id,scope_key,state,state_since,created_at,scope) "
            + $"VALUES('{Id(n)}','{Id(95)}','scope-{n}','active',now(),now(),'{{\"{restricted}\":false,\"url\":\"https://a.uz/disabled\"}}');";
        static string Schedule(int n, string disabled) =>
            "INSERT INTO scfd.schedules(id,pipeline_id,kind,mode,created_at,stage_options) "
            + $"VALUES('{Id(n)}','{Id(n)}','capture','manual',now(),'{{\"{disabled}\":true,\"batchSize\":5}}');";
        static string Pipeline(int n, string enabled) =>
            "INSERT INTO scfd.pipelines(id,post_source_id,scope_key,state,state_since,created_at,step_overrides) "
            + $"VALUES('{Id(n)}','{Id(95)}','scope-{n}','active',now(),now(),'{{\"detail\":{{\"{enabled}\":false}},\"list\":{{\"lane\":\"static\"}}}}');";
        // a row written twice in the migration transaction has its foreign key checked again, so the two such keys go; replica
        // mode skips the others, so a pipeline needs no post source and an event no subscription
        await ExecuteAsync($"""
            ALTER TABLE scfd.runs DROP CONSTRAINT fk_runs_pipeline;
            ALTER TABLE scfd.subject_events DROP CONSTRAINT fk_subject_events_subject;
            SET session_replication_role = replica;
            INSERT INTO scfd.posts(id,kind,state_since,first_seen_at,last_changed_at) VALUES('{Id(91)}','event',now(),now(),now());
            {Delivered(1, "lastChangedAtUtc")}
            {Event(2, "predicted")}
            {Run(5, "pinned", "turnedOn", "enabled", "aiAllowed", "restrictToPath", "disabled", "optional")}
            {Pipeline(6, "enabled")}
            {Scope(9, "restrictToPath")}
            {Schedule(10, "disabled")}
            SET session_replication_role = origin;
            """);
        const string Documents = """
            SELECT string_agg(line, E'\n' ORDER BY line COLLATE "C") FROM (
                SELECT concat_ws(' ', 'delivered', right(event_id::text, 2), payload::text) AS line FROM scfd.subscription_event
                UNION ALL SELECT concat_ws(' ', 'subject', right(event_id::text, 2), payload::text) FROM scfd.subject_events
                UNION ALL SELECT concat_ws(' ', 'run', right(id::text, 2), frozen::text) FROM scfd.runs
                UNION ALL SELECT concat_ws(' ', 'pipeline', right(id::text, 2), step_overrides::text) FROM scfd.pipelines
                UNION ALL SELECT concat_ws(' ', 'scope', right(id::text, 2), scope::text) FROM scfd.pipelines
                UNION ALL SELECT concat_ws(' ', 'schedule', right(id::text, 2), stage_options::text) FROM scfd.schedules) AS lines
            """;
        const string Names = """
            SELECT string_agg(name, ' ' ORDER BY name) FROM (
                SELECT table_name || '.' || column_name AS name FROM information_schema.columns
                    WHERE table_schema = 'scfd' AND column_name IN ('last_changed_at', 'last_updated_at')
                UNION ALL SELECT conname::text FROM pg_constraint WHERE connamespace = 'scfd'::regnamespace
                    AND (conname LIKE '%last_changed%' OR conname LIKE '%last_updated%')
                UNION ALL SELECT relname::text FROM pg_class WHERE relnamespace = 'scfd'::regnamespace
                    AND (relname LIKE '%last_changed%' OR relname LIKE '%last_updated%')) AS names
            """;
        const string Records = "SELECT string_agg(target || ' ' || array_to_string(path, '.') || ' ' || new_key, ', ' ORDER BY target COLLATE \"C\", path) FROM scfd.predicate_key_rewrites";
        var before = await ScalarAsync<string>(Documents);
        var namesBefore = await ScalarAsync<string>(Names);

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(migration, "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");

        var applied = await ScalarAsync<string>(Documents);
        applied.Should().Contain("\"lastUpdatedAtUtc\"").And.Contain("\"isPredicted\": false").And.Contain("\"isPredicted\": true")
            .And.Contain("\"name\": \"predicted\"").And.NotContain("lastChangedAtUtc").And.NotContain("\"predicted\":")
            .And.Contain("\"isPinned\": true").And.Contain("\"isTurnedOn\": false").And.Contain("\"isEnabled\": null")
            .And.Contain("\"name\": \"pinned\"").And.Contain("\"enabled\": {").And.NotContain("\"turnedOn\"")
            .And.NotContain("\"pinned\":").And.NotContain("\"enabled\": true").And.NotContain("\"enabled\": false")
            .And.NotContain("\"enabled\": null");
        applied.Should().Contain("\"isAiAllowed\": true").And.Contain("\"isRestrictedToPath\": true")
            .And.Contain("\"isRestrictedToPath\": false").And.Contain("\"isDisabled\": true").And.Contain("\"isDisabled\": false")
            .And.Contain("\"isOptional\": false").And.Contain("\"key\": \"optional\"").And.Contain("https://a.uz/disabled")
            .And.NotContain("\"aiAllowed\"").And.NotContain("\"restrictToPath\"").And.NotContain("\"disabled\":")
            .And.NotContain("\"optional\":");
        (await ScalarAsync<string>(Names)).Should().Be(namesBefore.Replace("last_changed", "last_updated"));
        var records = await ScalarAsync<string>(Records);
        records.Should().Be("pipelines.scope restrictToPath isRestrictedToPath, pipelines.step_overrides detail.enabled isEnabled, "
            + "runs.frozen adapter.steps.0.optional isOptional, runs.frozen pipeline.pinned isPinned, "
            + "runs.frozen pipeline.schedules.0.enabled isEnabled, runs.frozen pipeline.schedules.0.stage.disabled isDisabled, "
            + "runs.frozen pipeline.schedules.1.enabled isEnabled, runs.frozen pipeline.scope.restrictToPath isRestrictedToPath, "
            + "runs.frozen pipeline.steps.enabled.enabled isEnabled, runs.frozen postSource.aiAllowed isAiAllowed, "
            + "runs.frozen postSource.turnedOn isTurnedOn, runs.frozen stage.disabled isDisabled, "
            + "schedules.stage_options disabled isDisabled, "
            + "subject_events.payload occurrence.predicted isPredicted, subject_events.payload previous.predicted isPredicted, "
            + "subscription_event.payload lastChangedAtUtc lastUpdatedAtUtc");
        await ExecuteAsync(MigrationSql(migration, "Apply"));
        (await ScalarAsync<string>(Documents)).Should().Be(applied, "a rerun changes nothing");
        (await ScalarAsync<string>(Records)).Should().Be(records);

        await ExecuteAsync($"""
            SET session_replication_role = replica;
            {Delivered(3, "lastUpdatedAtUtc")}
            {Event(4, "isPredicted")}
            {Run(7, "isPinned", "isTurnedOn", "isEnabled", "isAiAllowed", "isRestrictedToPath", "isDisabled", "isOptional")}
            {Pipeline(8, "isEnabled")}
            {Scope(11, "isRestrictedToPath")}
            {Schedule(12, "isDisabled")}
            SET session_replication_role = origin;
            """);
        const string Written = Documents + " WHERE line ~ '^[a-z]+ (03|04|07|08|11|12) '";
        var written = await ScalarAsync<string>(Written);

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 68, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", migration);

        var restored = await ScalarAsync<string>(Documents);
        restored.Split('\n').Except(written.Split('\n')).Should().Equal(before.Split('\n'), "only the recorded keys take the old name");
        (await ScalarAsync<string>(Written)).Should().Be(written, "Apply did not change it");
        (await ScalarAsync<string>(Names)).Should().Be(namesBefore);
        (await ScalarAsync<bool>("SELECT to_regclass('scfd.predicate_key_rewrites') IS NULL")).Should().BeTrue();
        await ExecuteAsync(MigrationSql(migration, "Rollback"));
        (await ScalarAsync<string>(Documents)).Should().Be(restored, "a second rollback changes nothing");
    }

    [Fact]
    public async Task Apply_ShouldRenameStoredNames_AndRollBackOnlyTheRecordedOnes()
    {
        const string migration = "070-stored-predicate-and-update-names";
        const string next = "071-post-update-and-result-names";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 69, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", next, migration);
        static string Id(int n) => $"00000000-0000-7000-8000-{n:D12}";
        const string OldEnvelope = """{"title":"mixed present","language":{"code":"ru","mixed":true},"prices":[{"free":false,"negotiable":true}],"dates":[{"value":"2026-01-02","yearInferred":true}],"extras":{"listing":{"offers":[{"negotiable":false}],"features":[{"code":"lift","present":true}],"publisher":{"verified":null},"evidence":[{"path":"/offers/0/negotiable","sourcePath":"/negotiable"}],"unknownValues":[{"path":"/publisher/verified","sourcePath":"/verified"}]}}}""";
        static string Seed(int n, string envelope, string queue, string updates, string verb, string revisionColumn) => $$$"""
            SET session_replication_role = replica;
            INSERT INTO scfd.posts(id,kind,state_since,first_seen_at,last_updated_at,base) VALUES('{{{Id(n)}}}','listing',now(),now(),now(),'{{{envelope}}}');
            INSERT INTO scfd.link_readings(link_id,capture_id,captured_at,extractor_version,fields,tier_map,updated_at)
                VALUES('{{{Id(n)}}}','{{{Id(n)}}}',now(),'v1','{{{envelope}}}','{}',now());
            INSERT INTO scfd.subscription_event(subscription_id,event_id,type,post_id,revision,item_id,occurred_at,reason,payload)
                VALUES('{{{Id(90)}}}','{{{Id(n)}}}','post.new','{{{Id(91)}}}',{{{n}}},'item-{{{n}}}',now(),'backfill','{"state":"live","base":{{{envelope}}}}');
            INSERT INTO scfd.runs(id,pipeline_id,kind,trigger,scheduled_for,queued_at,status,frozen)
                VALUES('{{{Id(n)}}}','{{{Id(n)}}}','capture','manual',now(),now(),'queued','{"adapter":{"steps":[{"key":"a","requires":{"{{{queue}}}":true}}]}}');
            INSERT INTO scfd.work_item(id,run_id,pipeline_id,host_key,step,target,plan_ref,due_at,not_before,created_at)
                VALUES('{{{Id(n)}}}','{{{Id(n)}}}','{{{Id(n)}}}','host','capture','target-{{{n}}}','{"requirements":{"{{{queue}}}":false}}',now(),now(),now());
            INSERT INTO scfd.subject_events(event_id,subject_id,subject_type,domain,type,occurred_at,payload)
                VALUES('{{{Id(n)}}}','{{{Id(92)}}}','event','travel','subject.{{{verb}}}',now(),'{"name":"changes","{{{updates}}}":["status"]}'),
                      ('{{{Id(n + 50)}}}','{{{Id(92)}}}','event','travel','occurrence.{{{verb}}}',now(),'{"{{{updates}}}":["date"]}');
            INSERT INTO scfd.post_revisions(post_id,revision,at,{{{revisionColumn}}}) VALUES('{{{Id(n)}}}',1,now(),ARRAY['prices']);
            SET session_replication_role = origin;
            """;
        const string Documents = """
            SELECT string_agg(line, E'\n' ORDER BY line COLLATE "C") FROM (
                SELECT right(id::text, 2) || ' posts ' || base::text AS line FROM scfd.posts
                UNION ALL SELECT right(link_id::text, 2) || ' readings ' || fields::text FROM scfd.link_readings
                UNION ALL SELECT right(event_id::text, 2) || ' delivered ' || payload::text FROM scfd.subscription_event
                UNION ALL SELECT right(id::text, 2) || ' runs ' || frozen::text FROM scfd.runs
                UNION ALL SELECT right(id::text, 2) || ' work ' || plan_ref::text FROM scfd.work_item
                UNION ALL SELECT right(event_id::text, 2) || ' events ' || type || ' ' || payload::text FROM scfd.subject_events) AS lines
            """;
        const string Column = "SELECT column_name::text FROM information_schema.columns WHERE table_schema='scfd' AND table_name='post_revisions' AND column_name IN ('changed','updated_fields')";
        const string Records = "SELECT count(*) FROM scfd.stored_name_rewrites";

        // these rows have no parents, and Postgres checks a foreign key again when one transaction updates a row twice
        await ExecuteAsync("""
            DO $$
            DECLARE item record;
            BEGIN
                FOR item IN SELECT conname, conrelid::regclass AS owner FROM pg_constraint WHERE contype = 'f'
                    AND conrelid IN ('scfd.posts'::regclass, 'scfd.link_readings'::regclass, 'scfd.subscription_event'::regclass,
                        'scfd.runs'::regclass, 'scfd.work_item'::regclass, 'scfd.subject_events'::regclass) LOOP
                    EXECUTE format('ALTER TABLE %s DROP CONSTRAINT %I', item.owner, item.conname);
                END LOOP;
            END
            $$;
            """);
        await ExecuteAsync(Seed(1, OldEnvelope, "queueAtHostPace", "changes", "changed", "changed"));
        var before = await ScalarAsync<string>(Documents);

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(migration, next, "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");

        var applied = await ScalarAsync<string>(Documents);
        applied.Should().Contain("\"isMixed\": true").And.Contain("\"isNegotiable\": true").And.Contain("\"isYearInferred\": true")
            .And.Contain("\"isPresent\": true").And.Contain("\"isVerified\": null").And.Contain("\"/offers/0/isNegotiable\"")
            .And.Contain("\"/publisher/isVerified\"").And.Contain("\"sourcePath\": \"/negotiable\"").And.Contain("mixed present")
            .And.Contain("\"shouldQueueAtHostPace\": true").And.Contain("\"shouldQueueAtHostPace\": false")
            .And.Contain("subject.updated").And.Contain("occurrence.updated").And.Contain("\"updates\": [\"date\"]")
            .And.Contain("\"name\": \"changes\"").And.NotContain("\"mixed\":").And.NotContain("\"negotiable\":")
            .And.NotContain("\"present\":").And.NotContain("\"queueAtHostPace\"").And.NotContain(".changed");
        (await ScalarAsync<string>(Column)).Should().Be("updated_fields");
        (await ScalarAsync<long>(Records)).Should().Be(30);
        await ExecuteAsync(MigrationSql(migration, "Apply"));
        (await ScalarAsync<string>(Documents)).Should().Be(applied, "a rerun changes nothing");
        (await ScalarAsync<long>(Records)).Should().Be(30);

        var newEnvelope = OldEnvelope.Replace("\"mixed\":", "\"isMixed\":").Replace("\"negotiable\":", "\"isNegotiable\":");
        await ExecuteAsync(Seed(2, newEnvelope, "shouldQueueAtHostPace", "updates", "updated", "updated_fields"));
        string Written(string documents) => string.Join('\n', documents.Split('\n').Where(line => line.StartsWith("02 ") || line.StartsWith("52 ")));
        var written = Written(await ScalarAsync<string>(Documents));

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 69, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", next, migration);

        var restored = await ScalarAsync<string>(Documents);
        restored.Split('\n').Except(written.Split('\n')).Should().Equal(before.Split('\n'), "only the recorded names revert");
        Written(restored).Should().Be(written, "Apply did not change it");
        (await ScalarAsync<string>(Column)).Should().Be("changed");
        (await ScalarAsync<bool>("SELECT to_regclass('scfd.stored_name_rewrites') IS NULL")).Should().BeTrue();
        await ExecuteAsync(MigrationSql(migration, "Rollback"));
        (await ScalarAsync<string>(Documents)).Should().Be(restored, "a second rollback changes nothing");
    }

    /// <summary>Inserts the publisher the fixture sources are filed under, once.</summary>
    /// <summary>Gives each publisher that an older migration files from a source a description, so the forward run reaches 076 with no NULL left on an undeclared key; it works before the table exists.</summary>
    private const string DescribeNewPublishers = """
        CREATE OR REPLACE FUNCTION public.test_describe_publisher() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN NEW.description := coalesce(NEW.description, 'A publisher.'); RETURN NEW; END $$;
        CREATE OR REPLACE FUNCTION public.test_attach_describe() RETURNS void LANGUAGE plpgsql AS $$ BEGIN
            IF to_regclass('scfd.post_publishers') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM pg_trigger WHERE tgname = 'test_describe_publisher' AND tgrelid = to_regclass('scfd.post_publishers')) THEN
                CREATE TRIGGER test_describe_publisher BEFORE INSERT ON scfd.post_publishers FOR EACH ROW EXECUTE FUNCTION public.test_describe_publisher();
            END IF;
        END $$;
        CREATE OR REPLACE FUNCTION public.test_attach_describe_event() RETURNS event_trigger LANGUAGE plpgsql AS $$ BEGIN PERFORM public.test_attach_describe(); END $$;
        DROP EVENT TRIGGER IF EXISTS test_attach_describe;
        CREATE EVENT TRIGGER test_attach_describe ON ddl_command_end WHEN TAG IN ('CREATE TABLE', 'ALTER TABLE') EXECUTE FUNCTION public.test_attach_describe_event();
        SELECT public.test_attach_describe();
        """;

    private const string FixturePublisher = "INSERT INTO scfd.post_publishers(id,key,name,description,created_at,updated_at,is_declared) VALUES('00000000-0000-7000-8000-00000000beef','fixture','Fixture','A publisher.',now(),now(),true) ON CONFLICT DO NOTHING;";

    /// <summary>Reads an embedded migration file, to run it outside the history.</summary>
    private static string MigrationSql(string migration, string file)
    {
        using var stream = typeof(ScfdModuleConstants).Assembly.GetManifestResourceStream($"Migrations/{migration}/{file}.sql")!;
        using var reader = new StreamReader(stream);

        return reader.ReadToEnd();
    }

    [Fact]
    public async Task ApplyPending_ShouldKeepPublisherNamesUniqueWhateverTheCase_WhenPublishersExist()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Guid pool = Guid.NewGuid(), other = Guid.NewGuid(), group = Guid.NewGuid(), source = Guid.NewGuid();
        await ExecuteAsync($"""
            INSERT INTO scfd.tenants(id,slug,name,created_at) VALUES('{other}','other','Other',now());
            INSERT INTO scfd.post_publishers(id,key,name,description,created_at,updated_at,is_declared) VALUES('{group}','afisha','Afisha','A publisher.',now(),now(),true);
            INSERT INTO scfd.post_sources(id,family,handle,posture,state_since,created_at,post_publisher_id,display_name,permission,robots_policy,authority,retention_class,capability_policy,state,model_processing,is_declared)
            VALUES('{source}','site','www.afisha.uz','own_fetch',now(),now(),'{group}','Afisha.uz','open','obey',50,'standard',jsonb_build_object(),'active','off',true);
            """);

        (await ScalarAsync<string>($"SELECT display_name FROM scfd.post_sources WHERE id='{source}'")).Should().Be("Afisha.uz");

        await FailsAsync($"INSERT INTO scfd.post_publishers(id,key,name,description,created_at,updated_at,is_declared) VALUES(gen_random_uuid(),'afisha_2','AFISHA','A publisher.',now(),now(),true)",
            "ux_post_publishers_name");
        await FailsAsync($"INSERT INTO scfd.post_publishers(id,key,name,description,created_at,updated_at,is_declared) VALUES(gen_random_uuid(),'afisha','Another','A publisher.',now(),now(),true)",
            "ux_post_publishers_key");
        await FailsAsync($"UPDATE scfd.post_sources SET display_name='' WHERE id='{source}'", "ck_post_sources_display_name");

        (await ScalarAsync<string>("SELECT indexdef FROM pg_indexes WHERE indexname = 'pk_post_revisions'")).Should().Contain("(post_id, revision)");
    }

    [Fact]
    public async Task ApplyPending_ShouldDropTheContainersAndEveryContainerColumn_AndRollbackShouldRestoreThem()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));

        (await ScalarAsync<bool>("SELECT to_regclass('scfd.containers') IS NULL")).Should().BeTrue();
        (await ColumnCountAsync("column_name = 'container_id'")).Should().Be(0);

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 41, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings", "060-publisher-update-time-required", "059-publisher-snake-keys", "058-declared-flag", "057-update-times", "056-drop-post-source-defaults", "055-post-source-publisher-required", "054-source-native-enums", "053-source-string-bounds", "052-post-source-json", "051-post-sources", "050-post-publisher-key", "049-post-publishers", "048-drop-source-pool-shareable", "047-drop-source-coverage-completeness-consent", "046-drop-group-short-name", "045-drop-source-ai-allowed", "044-drop-source-external-ref", "043-drop-source-scopes", "042-drop-containers");
        (await ScalarAsync<bool>("SELECT to_regclass('scfd.containers') IS NOT NULL")).Should().BeTrue();
        (await ColumnCountAsync("column_name = 'container_id'")).Should().Be(35);

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal("042-drop-containers", "043-drop-source-scopes", "044-drop-source-external-ref", "045-drop-source-ai-allowed", "046-drop-group-short-name", "047-drop-source-coverage-completeness-consent", "048-drop-source-pool-shareable", "049-post-publishers", "050-post-publisher-key", "051-post-sources", "052-post-source-json", "053-source-string-bounds", "054-source-native-enums", "055-post-source-publisher-required", "056-drop-post-source-defaults", "057-update-times", "058-declared-flag", "059-publisher-snake-keys", "060-publisher-update-time-required", "061-drop-post-embeddings", "062-resource-usage", "063-capture-retention", "064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");
        (await ColumnCountAsync("column_name = 'container_id'")).Should().Be(0);
    }

    [Fact]
    public async Task ApplyPending_ShouldDropTheUnusedSourceScopes_AndRollbackShouldRestoreTheTable()
    {
        const string shape = "SELECT (SELECT string_agg(conname, ',' ORDER BY conname) FROM pg_constraint "
            + "WHERE conrelid = 'scfd.source_scopes'::regclass AND contype IN ('p', 'u', 'f')) || ';' || "
            + "(SELECT string_agg(indexname, ',' ORDER BY indexname) FROM pg_indexes WHERE schemaname = 'scfd' AND tablename = 'source_scopes')";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));

        (await ScalarAsync<bool>("SELECT to_regclass('scfd.source_scopes') IS NULL")).Should().BeTrue();

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 42, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings", "060-publisher-update-time-required", "059-publisher-snake-keys", "058-declared-flag", "057-update-times", "056-drop-post-source-defaults", "055-post-source-publisher-required", "054-source-native-enums", "053-source-string-bounds", "052-post-source-json", "051-post-sources", "050-post-publisher-key", "049-post-publishers", "048-drop-source-pool-shareable", "047-drop-source-coverage-completeness-consent", "046-drop-group-short-name", "045-drop-source-ai-allowed", "044-drop-source-external-ref", "043-drop-source-scopes");
        (await ScalarAsync<string>(shape)).Should().Be(
            "fk_source_scopes_source,pk_source_scopes,ux_source_scopes;ix_source_scopes_route,pk_source_scopes,ux_source_scopes");

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal("043-drop-source-scopes", "044-drop-source-external-ref", "045-drop-source-ai-allowed", "046-drop-group-short-name", "047-drop-source-coverage-completeness-consent", "048-drop-source-pool-shareable", "049-post-publishers", "050-post-publisher-key", "051-post-sources", "052-post-source-json", "053-source-string-bounds", "054-source-native-enums", "055-post-source-publisher-required", "056-drop-post-source-defaults", "057-update-times", "058-declared-flag", "059-publisher-snake-keys", "060-publisher-update-time-required", "061-drop-post-embeddings", "062-resource-usage", "063-capture-retention", "064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");
        (await ScalarAsync<bool>("SELECT to_regclass('scfd.source_scopes') IS NULL")).Should().BeTrue();
    }

    [Fact]
    public async Task ApplyPending_ShouldDropTheSourceExternalReference_AndRollbackShouldAddItBackEmpty()
    {
        const string column = "table_name IN ('scfd.sources', 'scfd.post_sources') AND column_name = 'external_ref'";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));

        (await ColumnCountAsync(column)).Should().Be(0);

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 43, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings", "060-publisher-update-time-required", "059-publisher-snake-keys", "058-declared-flag", "057-update-times", "056-drop-post-source-defaults", "055-post-source-publisher-required", "054-source-native-enums", "053-source-string-bounds", "052-post-source-json", "051-post-sources", "050-post-publisher-key", "049-post-publishers", "048-drop-source-pool-shareable", "047-drop-source-coverage-completeness-consent", "046-drop-group-short-name", "045-drop-source-ai-allowed", "044-drop-source-external-ref");
        (await ColumnCountAsync(column + " AND data_type = 'text' AND is_nullable = 'YES'")).Should().Be(1);

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal("044-drop-source-external-ref", "045-drop-source-ai-allowed", "046-drop-group-short-name", "047-drop-source-coverage-completeness-consent", "048-drop-source-pool-shareable", "049-post-publishers", "050-post-publisher-key", "051-post-sources", "052-post-source-json", "053-source-string-bounds", "054-source-native-enums", "055-post-source-publisher-required", "056-drop-post-source-defaults", "057-update-times", "058-declared-flag", "059-publisher-snake-keys", "060-publisher-update-time-required", "061-drop-post-embeddings", "062-resource-usage", "063-capture-retention", "064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");
        (await ColumnCountAsync(column)).Should().Be(0);
    }

    [Fact]
    public async Task ApplyPending_ShouldDropTheStoredAiSwitch_AndRollbackShouldRefillItFromTheMode()
    {
        const string column = "table_name IN ('scfd.sources', 'scfd.post_sources') AND column_name = 'ai_allowed'";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        (await ColumnCountAsync(column)).Should().Be(0);
        await ExecuteAsync($"""
            {FixturePublisher}
            INSERT INTO scfd.post_sources(id,family,handle,posture,state_since,created_at,model_processing,post_publisher_id,permission,robots_policy,authority,retention_class,capability_policy,state,is_declared)
            SELECT gen_random_uuid(),'site',mode || '.example','own_fetch',now(),now(),mode,'00000000-0000-7000-8000-00000000beef','open','obey',50,'standard',jsonb_build_object(),'active',true
            FROM unnest(ARRAY['off','manual','auto']) AS mode
            """);

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 44, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings", "060-publisher-update-time-required", "059-publisher-snake-keys", "058-declared-flag", "057-update-times", "056-drop-post-source-defaults", "055-post-source-publisher-required", "054-source-native-enums", "053-source-string-bounds", "052-post-source-json", "051-post-sources", "050-post-publisher-key", "049-post-publishers", "048-drop-source-pool-shareable", "047-drop-source-coverage-completeness-consent", "046-drop-group-short-name", "045-drop-source-ai-allowed");
        (await ScalarAsync<string>("SELECT string_agg(model_processing, ',') FROM scfd.sources WHERE ai_allowed")).Should().Be("auto");

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal("045-drop-source-ai-allowed", "046-drop-group-short-name", "047-drop-source-coverage-completeness-consent", "048-drop-source-pool-shareable", "049-post-publishers", "050-post-publisher-key", "051-post-sources", "052-post-source-json", "053-source-string-bounds", "054-source-native-enums", "055-post-source-publisher-required", "056-drop-post-source-defaults", "057-update-times", "058-declared-flag", "059-publisher-snake-keys", "060-publisher-update-time-required", "061-drop-post-embeddings", "062-resource-usage", "063-capture-retention", "064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");
        (await ColumnCountAsync(column)).Should().Be(0);
    }

    [Fact]
    public async Task ApplyPending_ShouldDropTheGroupShortName_AndRollbackShouldRestoreItEmptyKeepingTheGroups()
    {
        const string column = "table_name = 'scfd.source_groups' AND column_name = 'short_name'";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        (await ColumnCountAsync(column)).Should().Be(0);
        await ExecuteAsync("""
            INSERT INTO scfd.post_publishers(id,key,name,description,created_at,updated_at,is_declared)
            SELECT gen_random_uuid(),lower(replace(name,' ','_')),name,'A publisher.',now(),now(),true FROM unnest(ARRAY['Afisha Uzbekistan','Uzexpocentre']) AS name
            """);

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 45, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings", "060-publisher-update-time-required", "059-publisher-snake-keys", "058-declared-flag", "057-update-times", "056-drop-post-source-defaults", "055-post-source-publisher-required", "054-source-native-enums", "053-source-string-bounds", "052-post-source-json", "051-post-sources", "050-post-publisher-key", "049-post-publishers", "048-drop-source-pool-shareable", "047-drop-source-coverage-completeness-consent", "046-drop-group-short-name");
        (await ColumnCountAsync(column + " AND data_type = 'text' AND is_nullable = 'YES'")).Should().Be(1);
        (await ScalarAsync<long>("SELECT count(*) FROM scfd.source_groups WHERE short_name IS NULL")).Should().Be(2);
        await FailsAsync("UPDATE scfd.source_groups SET short_name=''", "ck_source_groups_short_name");
        await FailsAsync($"UPDATE scfd.source_groups SET short_name='{new string('s', 41)}'", "ck_source_groups_short_name");
        await ExecuteAsync($"UPDATE scfd.source_groups SET short_name='{new string('s', 40)}'");

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal("046-drop-group-short-name", "047-drop-source-coverage-completeness-consent", "048-drop-source-pool-shareable", "049-post-publishers", "050-post-publisher-key", "051-post-sources", "052-post-source-json", "053-source-string-bounds", "054-source-native-enums", "055-post-source-publisher-required", "056-drop-post-source-defaults", "057-update-times", "058-declared-flag", "059-publisher-snake-keys", "060-publisher-update-time-required", "061-drop-post-embeddings", "062-resource-usage", "063-capture-retention", "064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");
        (await ColumnCountAsync(column)).Should().Be(0);
        (await ScalarAsync<long>("SELECT count(*) FROM scfd.post_publishers")).Should().Be(2, "dropping the column keeps the groups");
    }

    [Fact]
    public async Task ApplyPending_ShouldBoundEverySourceLayerString()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));

        (await ScalarAsync<string>("""
            SELECT string_agg(table_name || '.' || column_name || ':' || character_maximum_length, ',' ORDER BY table_name, column_name)
            FROM information_schema.columns
            WHERE table_schema = 'scfd' AND table_name IN ('post_sources', 'post_publishers') AND data_type = 'character varying'
            """)).Should().Be("post_publishers.description:1000,post_publishers.key:64,post_publishers.name:200,"
            + "post_sources.catalog_key:200,post_sources.display_name:200,post_sources.handle:255");
    }

    [Fact]
    public async Task ApplyPending_ShouldStoreTheSourceEnumsAsNativeTypes()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));

        (await ScalarAsync<string>("""
            SELECT string_agg(column_name || ':' || udt_schema || '.' || udt_name, ',' ORDER BY column_name)
            FROM information_schema.columns
            WHERE table_schema = 'scfd' AND table_name = 'post_sources' AND data_type = 'USER-DEFINED'
            """)).Should().Be("family:scfd.post_source_family,permission:scfd.post_source_permission,posture:scfd.post_source_posture,"
            + "robots_policy:scfd.post_source_robots_policy,state:scfd.post_source_state");
    }

    [Fact]
    public async Task Lint_ShouldFindOnlyTheExistingDuplicateIndexWarning_InFilesAfterTheLintCutoff()
    {
        // Migration 022 has already been applied in development. Keep its checksum and check later indexes normally.
        var findings = await MigrationLint.CheckAsync(services, lint => lint
            .ExpandOnlyAfter(ScfdModuleConstants.MigrationSetName, LintCutoff)
            .LintAfter(ScfdModuleConstants.MigrationSetName, LintCutoff));

        var existingDuplicateIndex = new MigrationLintFinding(ScfdModuleConstants.MigrationSetName, "022-post-duplicates",
            "index-concurrently", "CREATE INDEX on the existing table harvest_post_links blocks its writes; build it CONCURRENTLY in a -- @no-transaction file.");
        findings.Where(finding => finding != existingDuplicateIndex).Should().BeEmpty(string.Join('\n', findings));
    }

    [Fact]
    public async Task ApplyPending_ShouldRebuildAnInvalidSearchReuseIndex()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 28, CancellationToken.None)).Should().Equal(Migrations.Skip(28).Reverse());
        await ExecuteAsync("""
            ALTER TABLE harvest_search_snapshots ADD COLUMN request_hash bytea, ADD COLUMN reusable_until timestamptz;
            WITH pool AS (
                INSERT INTO harvest_containers (id, kind, created_at) VALUES (gen_random_uuid(), 'pool', now()) RETURNING id
            )
            INSERT INTO harvest_search_snapshots (id, container_id, expires_at, criteria, method, candidate_limit_reached, page_size)
            SELECT gen_random_uuid(), pool.id, now(), '{}', '{}', false, 5 FROM pool CROSS JOIN generate_series(1, 2);
            """);

        const string indexName = "ix_harvest_search_snapshots_reuse";
        const string validity = $"SELECT indisvalid FROM pg_index WHERE indexrelid = '{indexName}'::regclass";
        await FailsAsync($"CREATE UNIQUE INDEX CONCURRENTLY {indexName} ON harvest_search_snapshots (page_size)", indexName);
        (await ScalarAsync<bool>(validity)).Should().BeFalse();

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(28));
        // 032 moves the index with its table into scfd; 033 takes harvest_ out of its name.
        const string movedName = "scfd.ix_search_snapshots_reuse";
        (await ScalarAsync<bool>($"SELECT indisvalid FROM pg_index WHERE indexrelid = '{movedName}'::regclass")).Should().BeTrue();
        (await ScalarAsync<string>($"SELECT pg_get_indexdef('{movedName}'::regclass)")).Should().Contain("request_hash, reusable_until DESC");
        (await ScalarAsync<long>("SELECT count(*) FROM scfd.search_snapshots")).Should().Be(2);
    }

    [Fact]
    public async Task ApplyPending_ShouldSeedTheIabDomainsAndKeepTagsPerPostAndContent_WhenPostTagsArrive()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));

        (await ScalarAsync<long>("SELECT count(*) FROM scfd.taxonomy_nodes WHERE tier = 1 AND is_active")).Should().Be(34);
        (await ScalarAsync<long>("SELECT count(*) FROM scfd.taxonomy_nodes")).Should().Be(657);
        (await ScalarAsync<long>("SELECT count(*) FROM scfd.taxonomy_nodes WHERE key IN ('events', 'genres', 'sensitive-topics')")).Should().Be(0);
        (await ScalarAsync<string>("SELECT label FROM scfd.taxonomy_nodes WHERE key = 'style-fashion/womens-fashion'")).Should().Be("Women's Fashion");

        await FailsAsync("INSERT INTO scfd.taxonomy_nodes(key, parent_key, tier, label, is_extension) VALUES('textiles', 'style-fashion', 2, 'Textiles', true)",
            "ck_taxonomy_nodes_parent");
        await ExecuteAsync("INSERT INTO scfd.taxonomy_nodes(key, parent_key, tier, label, is_extension) VALUES('style-fashion/textiles', 'style-fashion', 2, 'Textiles', true)");

        (await ScalarAsync<string>("SELECT indexdef FROM pg_indexes WHERE indexname = 'pk_post_tags'")).Should().Contain("(post_id, content_hash)");
        (await ConstraintAsync("ck_post_tags_subject_type")).Should().Contain("unsure");
        (await ConstraintAsync("ck_post_work_kind")).Should().Contain("post-tags");
    }

    [Fact]
    public async Task ApplyPending_ShouldKeepOneExtractionPerPostContentAndUseCase_AndQueueItBesideTags()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));

        (await ScalarAsync<string>("SELECT indexdef FROM pg_indexes WHERE indexname = 'pk_post_extractions'"))
            .Should().Contain("(post_id, content_hash, use_case)");
        (await ConstraintAsync("ck_post_extractions_use_case")).Should().Contain("extract-event").And.Contain("extract-listing");
        (await ConstraintAsync("ck_post_extractions_role")).Should().Contain("announcement").And.Contain("unsure");
        (await ConstraintAsync("ck_post_work_kind")).Should().Contain("post-tags").And.Contain("extract-event").And.Contain("extract-listing");
        (await ScalarAsync<bool>("SELECT convalidated FROM pg_constraint WHERE conname = 'ck_post_work_kind'")).Should().BeTrue();

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 12, CancellationToken.None)).Should().Equal(Migrations.Skip(12).Reverse());
        (await ScalarAsync<bool>("SELECT to_regclass('harvest_post_extractions') IS NULL")).Should().BeTrue();
        (await ConstraintAsync("ck_harvest_post_work_kind")).Should().NotContain("extract-event");
    }

    [Fact]
    public async Task ApplyPending_ShouldKeepSubjectsWithOccurrencesRelationsAndFlags_AndQueueResolutionBesideExtraction()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));

        (await ScalarAsync<string>("SELECT indexdef FROM pg_indexes WHERE indexname = 'pk_subject_relations'"))
            .Should().Contain("(post_id, subject_id)");
        (await ScalarAsync<string>("SELECT indexdef FROM pg_indexes WHERE indexname = 'ix_subjects_name_key'")).Should().Contain("gin_trgm_ops");
        (await ConstraintAsync("ck_subjects_type")).Should().Contain("event").And.Contain("listing");
        (await ConstraintAsync("ck_subjects_cadence")).Should().Contain("semiannual").And.Contain("irregular");
        (await ConstraintAsync("ck_subject_occurrences_certainty")).Should().Contain("stated").And.Contain("estimated");
        (await ConstraintAsync("ck_subject_relations_role")).Should().Contain("mention").And.Contain("unsure");
        (await ConstraintAsync("ck_post_work_kind")).Should().Contain("extract-listing").And.Contain("subject-resolve");
        (await ScalarAsync<bool>("SELECT convalidated FROM pg_constraint WHERE conname = 'ck_post_work_kind'")).Should().BeTrue();
        Guid pool = Guid.NewGuid(), subject = Guid.NewGuid();
        await ExecuteAsync($"""
            INSERT INTO scfd.subjects(id,subject_type,name,name_key,first_seen_at,last_seen_at,created_at,updated_at)
            VALUES('{subject}','event','Tashkent Fashion Week','fashion tashkent week',now(),now(),now(),now());
            """);
        await FailsAsync($"""
            INSERT INTO scfd.subject_occurrences(id,subject_id,label,starts,precision,certainty,is_predicted,created_at,updated_at)
            VALUES(gen_random_uuid(),'{subject}','2027','2027-10-18','day','stated',true,now(),now())
            """, "ck_subject_occurrences_is_predicted");
        await FailsAsync($"""
            INSERT INTO scfd.subject_keep_apart(left_subject_id,right_subject_id,created_at) VALUES('{subject}','{subject}',now())
            """, "ck_subject_keep_apart_order");

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 13, CancellationToken.None)).Should().Equal(Migrations.Skip(13).Reverse());
        (await ScalarAsync<bool>("SELECT to_regclass('harvest_entities') IS NULL AND to_regclass('harvest_entity_flags') IS NULL")).Should().BeTrue();
        (await ConstraintAsync("ck_harvest_post_work_kind")).Should().Contain("extract-event").And.NotContain("entity-resolve");
    }

    [Fact]
    public async Task ApplyPending_ShouldKeepTheSubjectChangeFeed_OnATransactionCursorBesideTheSubjects()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));

        (await ScalarAsync<string>("SELECT indexdef FROM pg_indexes WHERE indexname = 'ix_subject_events_cursor'"))
            .Should().Contain("(tx, id)");
        (await ScalarAsync<string>("SELECT data_type FROM information_schema.columns WHERE table_schema = 'scfd' AND table_name = 'subject_events' AND column_name = 'tx'"))
            .Should().Be("xid8");
        (await ConstraintAsync("ck_subject_events_type")).Should().Contain("occurrence.predicted").And.Contain("subject.split");
        Guid pool = Guid.NewGuid(), subject = Guid.NewGuid();
        await ExecuteAsync($"""
            INSERT INTO scfd.subjects(id,subject_type,name,name_key,first_seen_at,last_seen_at,created_at,updated_at)
            VALUES('{subject}','event','Tashkent Fashion Week','fashion tashkent week',now(),now(),now(),now());
            INSERT INTO scfd.subject_events(event_id,subject_id,subject_type,type,occurred_at)
            VALUES(gen_random_uuid(),'{subject}','event','subject.created',now());
            """);

        (await ScalarAsync<string>("SELECT payload::text FROM scfd.subject_events")).Should().Be("{}");

        await FailsAsync($"""
            INSERT INTO scfd.subject_events(event_id,subject_id,subject_type,type,occurred_at)
            VALUES(gen_random_uuid(),'{subject}','event','post.new',now())
            """, "ck_subject_events_type");
        await FailsAsync($"""
            INSERT INTO scfd.subject_events(event_id,subject_id,subject_type,type,occurred_at)
            VALUES(gen_random_uuid(),gen_random_uuid(),'event','subject.created',now())
            """, "fk_subject_events_subject");

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 14, CancellationToken.None)).Should().Equal(Migrations.Skip(14).Reverse());
        (await ScalarAsync<bool>("SELECT to_regclass('harvest_entity_events') IS NULL AND to_regclass('harvest_entities') IS NOT NULL")).Should().BeTrue();
    }

    [Fact]
    public async Task ApplyPending_ShouldDropSourceCoverageCompletenessAndConsent_AndRollbackShouldRestoreThemAsUnknown()
    {
        const string columns = "table_name IN ('scfd.sources', 'scfd.post_sources') AND column_name IN ('coverage', 'completeness', 'consent_basis')";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        (await ColumnCountAsync(columns)).Should().Be(0);
        await ExecuteAsync($"""
            {FixturePublisher}
            INSERT INTO scfd.post_sources(id,family,handle,posture,state_since,created_at,post_publisher_id,permission,robots_policy,authority,retention_class,capability_policy,state,model_processing,is_declared)
            VALUES(gen_random_uuid(),'site','kept.example','own_fetch',now(),now(),'00000000-0000-7000-8000-00000000beef','open','obey',50,'standard',jsonb_build_object(),'active','off',true)
            """);

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 46, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings", "060-publisher-update-time-required", "059-publisher-snake-keys", "058-declared-flag", "057-update-times", "056-drop-post-source-defaults", "055-post-source-publisher-required", "054-source-native-enums", "053-source-string-bounds", "052-post-source-json", "051-post-sources", "050-post-publisher-key", "049-post-publishers", "048-drop-source-pool-shareable", "047-drop-source-coverage-completeness-consent");
        (await ScalarAsync<string>("SELECT coverage || ',' || completeness || ',' || consent_basis FROM scfd.sources")).Should().Be("whole,none,none");
        (await ColumnCountAsync(columns + " AND is_nullable = 'NO'")).Should().Be(3);
        (await ScalarAsync<string>($"""
            SELECT string_agg(column_name, ',') FROM information_schema.columns
            WHERE table_schema = 'scfd' AND table_name = 'sources' AND column_default IS NOT NULL
              AND column_name IN ('coverage', 'completeness', 'consent_basis')
            """)).Should().Be("consent_basis", "only it had a default");
        await FailsAsync("UPDATE scfd.sources SET coverage='some'", "ck_sources_coverage");
        await FailsAsync("UPDATE scfd.sources SET completeness='some'", "ck_sources_completeness");
        await FailsAsync("UPDATE scfd.sources SET consent_basis='some'", "ck_sources_consent");

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal("047-drop-source-coverage-completeness-consent", "048-drop-source-pool-shareable", "049-post-publishers", "050-post-publisher-key", "051-post-sources", "052-post-source-json", "053-source-string-bounds", "054-source-native-enums", "055-post-source-publisher-required", "056-drop-post-source-defaults", "057-update-times", "058-declared-flag", "059-publisher-snake-keys", "060-publisher-update-time-required", "061-drop-post-embeddings", "062-resource-usage", "063-capture-retention", "064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");
        (await ColumnCountAsync(columns)).Should().Be(0);
    }

    [Fact]
    public async Task ApplyPending_ShouldDropTheSourcePoolFlag_AndRollbackShouldRestoreItOffForTheRowsThatStand()
    {
        const string column = "table_name IN ('scfd.sources', 'scfd.post_sources') AND column_name = 'pool_shareable'";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        (await ColumnCountAsync(column)).Should().Be(0);
        await ExecuteAsync($"""
            {FixturePublisher}
            INSERT INTO scfd.post_sources(id,family,handle,posture,state_since,created_at,post_publisher_id,permission,robots_policy,authority,retention_class,capability_policy,state,model_processing,is_declared)
            VALUES(gen_random_uuid(),'site','kept.example','own_fetch',now(),now(),'00000000-0000-7000-8000-00000000beef','open','obey',50,'standard',jsonb_build_object(),'active','off',true)
            """);

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 47, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings", "060-publisher-update-time-required", "059-publisher-snake-keys", "058-declared-flag", "057-update-times", "056-drop-post-source-defaults", "055-post-source-publisher-required", "054-source-native-enums", "053-source-string-bounds", "052-post-source-json", "051-post-sources", "050-post-publisher-key", "049-post-publishers", "048-drop-source-pool-shareable");
        (await ColumnCountAsync(column + " AND data_type = 'boolean' AND is_nullable = 'NO'")).Should().Be(1);
        (await ScalarAsync<bool>("SELECT pool_shareable FROM scfd.sources WHERE handle = 'kept.example'")).Should().BeFalse();
        (await ScalarAsync<bool>("""
            INSERT INTO scfd.sources(id,family,handle,posture,state_since,created_at)
            VALUES(gen_random_uuid(),'site','new.example','own_fetch',now(),now()) RETURNING pool_shareable
            """)).Should().BeTrue();

        await ExecuteAsync(DescribeNewPublishers);
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal("048-drop-source-pool-shareable", "049-post-publishers", "050-post-publisher-key", "051-post-sources", "052-post-source-json", "053-source-string-bounds", "054-source-native-enums", "055-post-source-publisher-required", "056-drop-post-source-defaults", "057-update-times", "058-declared-flag", "059-publisher-snake-keys", "060-publisher-update-time-required", "061-drop-post-embeddings", "062-resource-usage", "063-capture-retention", "064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");
        (await ColumnCountAsync(column)).Should().Be(0);
    }

    [Fact]
    public async Task ApplyPending_ShouldMapTheAiSwitchToAModeAndBackOnRollback()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 15, CancellationToken.None)).Should().Equal(Migrations.Skip(15).Reverse());
        (await ColumnCountAsync("table_name = 'harvest_sources' AND column_name = 'model_processing'")).Should().Be(0);
        Guid pool = Guid.NewGuid(), open = Guid.NewGuid(), closed = Guid.NewGuid();
        await ExecuteAsync($"""
            INSERT INTO harvest_containers(id,kind,created_at) VALUES('{pool}','pool',now());
            INSERT INTO harvest_sources(id,container_id,family,handle,coverage,completeness,posture,state_since,created_at,ai_allowed)
            VALUES('{open}','{pool}','site','open.example','whole','complete','own_fetch',now(),now(),true),
                  ('{closed}','{pool}','site','closed.example','whole','complete','own_fetch',now(),now(),false);
            """);

        await ExecuteAsync(DescribeNewPublishers);
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(15));
        (await ScalarAsync<string>($"SELECT model_processing FROM scfd.post_sources WHERE id='{open}'")).Should().Be("auto");
        (await ScalarAsync<string>($"SELECT model_processing FROM scfd.post_sources WHERE id='{closed}'")).Should().Be("off");

        await FailsAsync($"UPDATE scfd.post_sources SET model_processing='sometimes' WHERE id='{open}'", "ck_post_sources_model_processing");
        await ExecuteAsync($"UPDATE scfd.post_sources SET model_processing='manual' WHERE id='{open}'");

        (await ColumnCountAsync("table_name = 'scfd.post_work' AND column_name IN ('run_id', 'is_explicit')")).Should().Be(2);

        await FailsAsync("INSERT INTO scfd.processing_runs(id,use_cases,scope,created_at) VALUES(gen_random_uuid(),'{post-tags}','some',now())",
            "ck_processing_runs_scope");
        await FailsAsync("INSERT INTO scfd.processing_runs(id,use_cases,scope,created_at) VALUES(gen_random_uuid(),'{rental-terms}','all',now())",
            "ck_processing_runs_use_cases");

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 15, CancellationToken.None)).Should().Equal(Migrations.Skip(15).Reverse());
        (await ScalarAsync<bool>($"SELECT ai_allowed FROM harvest_sources WHERE id='{open}'")).Should().BeFalse("a manual source reads as not allowed");
        (await ScalarAsync<bool>("SELECT to_regclass('harvest_processing_runs') IS NULL")).Should().BeTrue();
        (await ColumnCountAsync("table_name = 'harvest_post_work' AND column_name IN ('run_id', 'explicit')")).Should().Be(0);
    }

    [Fact]
    public async Task ApplyPending_ShouldAddSelectorsAndDropThemOnRollback()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Guid tenant = Guid.NewGuid(), pool = Guid.NewGuid(), selector = Guid.NewGuid(), tag = Guid.NewGuid(), other = Guid.NewGuid();
        await ExecuteAsync($$"""
            INSERT INTO scfd.tenants(id,slug,name,created_at) VALUES('{{tenant}}','events','Events',now());
            INSERT INTO scfd.subscriptions(id,tenant_id,kind,mode,name,selector,selector_version,created_at)
            VALUES('{{selector}}','{{tenant}}','selector','pull','ocharo-events','{"subjectTypes":["event"]}',1,now());
            INSERT INTO scfd.subscriptions(id,tenant_id,kind,mode,created_at) VALUES('{{tag}}','{{tenant}}','tag','pull',now());
            INSERT INTO scfd.subscription_selectors(subscription_id,version,selector,created_at)
            VALUES('{{selector}}',1,'{"subjectTypes":["event"]}',now());
            INSERT INTO scfd.subscription_event(subscription_id,event_id,item_id,type,occurred_at,matched)
            VALUES('{{selector}}',gen_random_uuid(),'item-1','post.new',now(),'{"selectorVersion":1,"verdict":"match","clauses":[],"context":{} }');
            """);

        (await ConstraintAsync("ck_subscriptions_kind")).Should().Contain("selector");

        await FailsAsync($$"""
            INSERT INTO scfd.subscriptions(id,tenant_id,kind,mode,selector,selector_version,created_at)
            VALUES(gen_random_uuid(),'{{tenant}}','selector','pull','{}',1,now())
            """, "ck_subscriptions_selector");
        await FailsAsync($$"""
            INSERT INTO scfd.subscriptions(id,tenant_id,kind,mode,name,created_at)
            VALUES(gen_random_uuid(),'{{tenant}}','selector','pull','without-selector',now())
            """, "ck_subscriptions_selector");
        await FailsAsync($$"""
            INSERT INTO scfd.subscriptions(id,tenant_id,kind,mode,name,selector,selector_version,filter_key,created_at)
            VALUES(gen_random_uuid(),'{{tenant}}','selector','pull','with-filter','{}',1,'a-filter',now())
            """, "ck_subscriptions_selector");
        await FailsAsync($$"""
            INSERT INTO scfd.subscriptions(id,tenant_id,kind,mode,name,created_at)
            VALUES(gen_random_uuid(),'{{tenant}}','tag','pull','Not A Slug',now())
            """, "ck_subscriptions_name");
        await FailsAsync($$"""
            INSERT INTO scfd.subscriptions(id,tenant_id,kind,mode,name,selector,selector_version,created_at)
            VALUES(gen_random_uuid(),'{{tenant}}','selector','pull','ocharo-events','{}',1,now())
            """, "ux_subscriptions_tenant_name");
        await FailsAsync($$"""
            INSERT INTO scfd.subscriptions(id,tenant_id,kind,mode,name,selector,selector_version,created_at)
            VALUES(gen_random_uuid(),'{{tenant}}','selector','pull','bad-version','{}',0,now())
            """, "ck_subscriptions_selector");
        await FailsAsync($"INSERT INTO scfd.subscription_selectors(subscription_id,version,selector,created_at) VALUES('{selector}',1,'{{}}',now())",
            "pk_subscription_selectors");
        await FailsAsync($$"""
            INSERT INTO scfd.subscription_event(subscription_id,event_id,item_id,type,occurred_at,matched)
            VALUES('{{selector}}',gen_random_uuid(),'item-2','post.new',now(),'[]')
            """, "ck_subscription_event_matched");
        await ExecuteAsync($"UPDATE scfd.subscriptions SET state='archived' WHERE id='{selector}'");
        await ExecuteAsync($$"""
            INSERT INTO scfd.subscriptions(id,tenant_id,kind,mode,name,selector,selector_version,created_at)
            VALUES('{{other}}','{{tenant}}','selector','pull','ocharo-events','{}',1,now())
            """);

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 17, CancellationToken.None)).Should().Equal(Migrations.Skip(17).Reverse());

        (await ScalarAsync<bool>("SELECT to_regclass('harvest_subscription_selectors') IS NULL")).Should().BeTrue();
        (await ScalarAsync<long>("SELECT count(*) FROM harvest_subscriptions WHERE kind = 'selector'")).Should().Be(0);
        (await ScalarAsync<string>("SELECT string_agg(id::text, ',') FROM harvest_subscriptions")).Should().Be(tag.ToString(), "a non-selector subscription stays");
        (await ScalarAsync<long>("SELECT count(*) FROM harvest_subscription_event")).Should().Be(0, "the selector subscription's events cascade");
        (await ColumnCountAsync("table_name = 'harvest_subscriptions' AND column_name IN ('name', 'selector', 'selector_version')")).Should().Be(0);
        (await ConstraintAsync("ck_harvest_subscriptions_kind")).Should().NotContain("selector");
        (await ScalarAsync<bool>("SELECT to_regclass('ux_harvest_subscriptions_tenant_name') IS NULL AND to_regclass('ix_harvest_subscriptions_selectors') IS NULL"))
            .Should().BeTrue();

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(17));
        (await ScalarAsync<bool>("SELECT to_regclass('scfd.subscription_selectors') IS NOT NULL")).Should().BeTrue();
    }

    [Fact]
    public async Task ApplyPending_ShouldAddTheCatalogRecordAndTheSourceKey_AndDropThemOnRollback()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Guid pool = Guid.NewGuid(), keyed = Guid.NewGuid(), manual = Guid.NewGuid();
        await ExecuteAsync($$"""
            {{FixturePublisher}}
            INSERT INTO scfd.post_sources(id,family,handle,posture,state_since,created_at,catalog_key,post_publisher_id,permission,robots_policy,authority,retention_class,capability_policy,state,model_processing,is_declared)
            VALUES('{{keyed}}','site','afisha.uz','own_fetch',now(),now(),'ocharo.afisha','00000000-0000-7000-8000-00000000beef','open','obey',50,'standard',jsonb_build_object(),'active','off',true);
            {{FixturePublisher}}
            INSERT INTO scfd.post_sources(id,family,handle,posture,state_since,created_at,post_publisher_id,permission,robots_policy,authority,retention_class,capability_policy,state,model_processing,is_declared)
            VALUES('{{manual}}','site','by-hand.example','own_fetch',now(),now(),'00000000-0000-7000-8000-00000000beef','open','obey',50,'standard',jsonb_build_object(),'active','off',true);
            INSERT INTO scfd.catalog_sources(key,is_turned_on,updated_by) VALUES('ocharo.afisha',false,'operator-key');
            """);

        (await ScalarAsync<bool>("SELECT updated_at <= now() FROM scfd.catalog_sources WHERE key='ocharo.afisha'")).Should().BeTrue("updated_at defaults to now()");
        (await ScalarAsync<string>($"SELECT catalog_key FROM scfd.post_sources WHERE id='{keyed}'")).Should().Be("ocharo.afisha");
        (await ScalarAsync<bool>($"SELECT catalog_key IS NULL FROM scfd.post_sources WHERE id='{manual}'")).Should().BeTrue("a source registered by hand stays outside the catalog");
        (await ScalarAsync<string>("SELECT indexdef FROM pg_indexes WHERE indexname = 'ix_post_sources_catalog_key'")).Should().Contain("catalog_key");

        await FailsAsync("INSERT INTO scfd.catalog_sources(key,is_turned_on,updated_by) VALUES('ocharo.afisha',true,'setup')", "pk_catalog_sources");
        await FailsAsync("INSERT INTO scfd.catalog_sources(key,is_turned_on,updated_by) VALUES('ocharo.anons',true,'')", "ck_catalog_sources_updated_by");

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 18, CancellationToken.None)).Should().Equal(Migrations.Skip(18).Reverse());
        (await ScalarAsync<bool>("SELECT to_regclass('harvest_catalog_sources') IS NULL AND to_regclass('ix_harvest_sources_catalog_key') IS NULL")).Should().BeTrue();
        (await ColumnCountAsync("table_name = 'harvest_sources' AND column_name = 'catalog_key'")).Should().Be(0);
        (await ScalarAsync<long>("SELECT count(*) FROM harvest_sources")).Should().Be(2, "the rollback forgets the choices, never the sources");

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(18));
        (await ScalarAsync<bool>("SELECT to_regclass('scfd.catalog_sources') IS NOT NULL")).Should().BeTrue();
        (await ColumnCountAsync("table_name = 'scfd.post_sources' AND column_name = 'catalog_key'")).Should().Be(1);
    }

    [Fact]
    public async Task ApplyPending_ShouldRecordEachCopysOutcomeAndSize_AndDropThemOnRollbackKeepingTheCopies()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Guid pool = Guid.NewGuid(), source = Guid.NewGuid(), copied = Guid.NewGuid(), queued = Guid.NewGuid(), file = Guid.NewGuid();
        await ExecuteAsync($$"""
            {{FixturePublisher}}
            INSERT INTO scfd.post_sources(id,family,handle,posture,state_since,created_at,post_publisher_id,permission,robots_policy,authority,retention_class,capability_policy,state,model_processing,is_declared)
            VALUES('{{source}}','site','assets.example','own_fetch',now(),now(),'00000000-0000-7000-8000-00000000beef','open','obey',50,'standard',jsonb_build_object(),'active','off',true);
            INSERT INTO scfd.source_assets(id,post_source_id,kind,origin_url,file_id,bytes,outcome,finished_at)
            VALUES('{{copied}}','{{source}}','image','https://assets.example/a.png','{{file}}',1234,'copied',now());
            INSERT INTO scfd.source_assets(id,post_source_id,kind,origin_url) VALUES('{{queued}}','{{source}}','image','https://assets.example/b.png');
            """);

        (await ColumnCountAsync("table_name = 'scfd.source_assets' AND column_name IN ('bytes', 'outcome', 'finished_at') AND is_nullable = 'YES'")).Should().Be(3);
        (await ScalarAsync<bool>($"SELECT bytes IS NULL AND outcome IS NULL AND finished_at IS NULL FROM scfd.source_assets WHERE id='{queued}'"))
            .Should().BeTrue("a copy made before the release, or not yet tried, stays unrecorded");

        await FailsAsync($"UPDATE scfd.source_assets SET bytes=-1 WHERE id='{queued}'", "ck_source_assets_bytes");

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 19, CancellationToken.None)).Should().Equal(Migrations.Skip(19).Reverse());
        (await ColumnCountAsync("table_name = 'harvest_source_assets' AND column_name IN ('bytes', 'outcome', 'finished_at')")).Should().Be(0);
        (await ScalarAsync<long>("SELECT count(*) FROM harvest_source_assets WHERE file_id IS NOT NULL")).Should().Be(1, "the rollback forgets the records, never the copies");

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(19));
        (await ScalarAsync<bool>($"SELECT bytes IS NULL AND outcome IS NULL FROM scfd.source_assets WHERE id='{copied}'")).Should().BeTrue();
    }

    [Fact]
    public async Task ApplyPending_ShouldAddThePipelineAutoOffColumns_StartTheCountForExistingPipelines_AndDropThemOnRollbackKeepingTheRows()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 20, CancellationToken.None)).Should().Equal(Migrations.Skip(20).Reverse());
        Guid pool = Guid.NewGuid(), source = Guid.NewGuid(), existing = Guid.NewGuid(), created = Guid.NewGuid();
        await ExecuteAsync($$"""
            INSERT INTO harvest_containers(id,kind,created_at) VALUES('{{pool}}','pool',now());
            INSERT INTO harvest_sources(id,container_id,family,handle,coverage,completeness,posture,state_since,created_at)
            VALUES('{{source}}','{{pool}}','site','www.afisha.uz','whole','complete','own_fetch',now(),now());
            INSERT INTO harvest_pipelines(id,container_id,source_id,scope_key,state,state_since,created_at)
            VALUES('{{existing}}','{{pool}}','{{source}}','existing','active',now(),now());
            INSERT INTO harvest_schedules(id,container_id,pipeline_id,kind,mode,every_interval,created_at)
            VALUES(gen_random_uuid(),'{{pool}}','{{existing}}','capture','interval',interval '1 hour',now());
            """);

        await ExecuteAsync(DescribeNewPublishers);
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(20));

        await ExecuteAsync($$"""
            INSERT INTO scfd.pipelines(id,post_source_id,scope_key,state,state_since,created_at)
            VALUES('{{created}}','{{source}}','created','active',now(),now())
            """);

        (await ColumnCountAsync("table_name = 'scfd.pipelines' AND column_name IN ('auto_off_after', 'failures_since', 'auto_off_at', "
            + "'auto_off_run_id', 'auto_off_failures', 'auto_off_reason') AND is_nullable = 'YES'")).Should().Be(6);
        (await ScalarAsync<bool>($"SELECT failures_since IS NOT NULL AND auto_off_after IS NULL AND auto_off_at IS NULL FROM scfd.pipelines WHERE id='{existing}'"))
            .Should().BeTrue("runs from before the release never count");
        (await ScalarAsync<bool>($"SELECT failures_since IS NULL FROM scfd.pipelines WHERE id='{created}'"))
            .Should().BeTrue("a new pipeline counts all of its runs");

        await FailsAsync($"UPDATE scfd.pipelines SET auto_off_after=-1 WHERE id='{existing}'", "ck_pipelines_auto_off_after");
        await FailsAsync($"UPDATE scfd.pipelines SET auto_off_after=1001 WHERE id='{existing}'", "ck_pipelines_auto_off_after");
        await ExecuteAsync($"UPDATE scfd.pipelines SET auto_off_after=0 WHERE id='{existing}'");
        await ExecuteAsync($"UPDATE scfd.pipelines SET auto_off_after=1000 WHERE id='{existing}'");

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 20, CancellationToken.None)).Should().Equal(Migrations.Skip(20).Reverse());
        (await ColumnCountAsync("table_name = 'harvest_pipelines' AND column_name IN ('auto_off_after', 'failures_since', 'auto_off_at', "
            + "'auto_off_run_id', 'auto_off_failures', 'auto_off_reason')")).Should().Be(0);
        (await ScalarAsync<long>("SELECT count(*) FROM harvest_pipelines")).Should().Be(2, "the rollback forgets the thresholds, never the pipelines");
        (await ScalarAsync<long>("SELECT count(*) FROM harvest_schedules")).Should().Be(1);

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(20));
        (await ScalarAsync<long>("SELECT count(*) FROM scfd.pipelines WHERE failures_since IS NOT NULL")).Should().Be(2);
    }

    [Fact]
    public async Task ApplyPending_ShouldReplaceThePipelineRunIndexWithTheKeysetIndex_AndRestoreItOnRollbackKeepingTheRuns()
    {
        // 033 takes harvest_ out of both names; below it they hold it.
        const string keyset = "ix_runs_pipeline_keyset", formerKeyset = "ix_harvest_runs_pipeline_keyset";
        const string previous = "ix_runs_pipeline", formerPrevious = "ix_harvest_runs_pipeline";
        // An index that does not exist reads as an empty definition.
        Task<string> DefinitionAsync(string index) =>
            ScalarAsync<string>($"SELECT coalesce((SELECT indexdef FROM pg_indexes WHERE indexname = '{index}'), '')");

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Guid pool = Guid.NewGuid(), source = Guid.NewGuid(), pipeline = Guid.NewGuid();
        await ExecuteAsync($$"""
            {{FixturePublisher}}
            INSERT INTO scfd.post_sources(id,family,handle,posture,state_since,created_at,post_publisher_id,permission,robots_policy,authority,retention_class,capability_policy,state,model_processing,is_declared)
            VALUES('{{source}}','site','www.afisha.uz','own_fetch',now(),now(),'00000000-0000-7000-8000-00000000beef','open','obey',50,'standard',jsonb_build_object(),'active','off',true);
            INSERT INTO scfd.pipelines(id,post_source_id,scope_key,state,state_since,created_at)
            VALUES('{{pipeline}}','{{source}}','*','active',now(),now());
            INSERT INTO scfd.runs(id,pipeline_id,kind,trigger,scheduled_for,queued_at,status)
            SELECT gen_random_uuid(),'{{pipeline}}','capture','schedule',now() - make_interval(mins => n),now(),'completed'
            FROM generate_series(1, 3) AS n;
            """);

        (await DefinitionAsync(keyset)).Should().Contain("(pipeline_id, queued_at DESC, id DESC)");
        (await DefinitionAsync(formerPrevious) + await DefinitionAsync(previous)).Should().BeEmpty("030 drops the index its keyset index leads with");
        (await ScalarAsync<bool>($"SELECT indisvalid FROM pg_index WHERE indexrelid = 'scfd.{keyset}'::regclass")).Should().BeTrue();

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 29, CancellationToken.None)).Should().Equal(Migrations.Skip(29).Reverse());
        (await DefinitionAsync(formerPrevious)).Should().Contain("(pipeline_id, queued_at DESC)");
        (await DefinitionAsync(formerKeyset)).Should().BeEmpty();
        (await ScalarAsync<long>("SELECT count(*) FROM harvest_runs")).Should().Be(3, "the rollback changes the indexes, never the runs");

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(29));
        (await DefinitionAsync(keyset)).Should().Contain("(pipeline_id, queued_at DESC, id DESC)");
        (await DefinitionAsync(formerPrevious) + await DefinitionAsync(previous)).Should().BeEmpty();
    }

    [Fact]
    public async Task ApplyPending_ShouldLeaveNoObjectNamedHarvest_InTheScfdOrPublicSchema_WhenTheDatabaseIsFresh()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));

        (await HarvestNamesAsync()).Should().BeEmpty("033 takes harvest_ out of every constraint and index name, and the set is scfd");
        (await ScalarAsync<bool>("SELECT to_regclass('public.scfd_migration_history') IS NOT NULL AND to_regclass('scfd.pk_runs') IS NOT NULL "
            + "AND to_regclass('scfd.ux_runs_active') IS NOT NULL AND to_regclass('scfd.captures_default_pkey') IS NOT NULL")).Should().BeTrue();
    }

    [Fact]
    public async Task ApplyPending_ShouldReadTheOldStageKindsAsTheNewOnes_AndRollbackShouldRestoreThem()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 34, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings", "060-publisher-update-time-required", "059-publisher-snake-keys", "058-declared-flag", "057-update-times", "056-drop-post-source-defaults", "055-post-source-publisher-required", "054-source-native-enums", "053-source-string-bounds", "052-post-source-json", "051-post-sources", "050-post-publisher-key", "049-post-publishers", "048-drop-source-pool-shareable", "047-drop-source-coverage-completeness-consent", "046-drop-group-short-name", "045-drop-source-ai-allowed", "044-drop-source-external-ref", "043-drop-source-scopes", "042-drop-containers", "041-subjects", "040-wire-casing", "039-discovery-attempts", "038-processing-results-link", "037-drop-post-verdict", "036-scfd-data-keys", "035-stage-names");
        const string OldFrozen = """{"kind":"harvest","pipeline":{"schedules":[{"kind":"discover"},{"kind":"harvest"},{"kind":"process"}]},"adapter":{"plans":{"discover":["list"],"harvest":["detail"],"process":["process"]}}}""";
        Guid pool = Guid.NewGuid(), source = Guid.NewGuid(), pipeline = Guid.NewGuid();
        await ExecuteAsync($$"""
            INSERT INTO scfd.containers(id,kind,created_at) VALUES('{{pool}}','pool',now());
            INSERT INTO scfd.sources(id,container_id,family,handle,coverage,completeness,posture,state_since,created_at)
            VALUES('{{source}}','{{pool}}','site','www.afisha.uz','whole','complete','own_fetch',now(),now());
            INSERT INTO scfd.pipelines(id,container_id,source_id,scope_key,state,state_since,created_at)
            VALUES('{{pipeline}}','{{pool}}','{{source}}','stages','active',now(),now());
            INSERT INTO scfd.schedules(id,container_id,pipeline_id,kind,mode,created_at)
            VALUES(gen_random_uuid(),'{{pool}}','{{pipeline}}','discover','manual',now()),
                  (gen_random_uuid(),'{{pool}}','{{pipeline}}','harvest','manual',now()),
                  (gen_random_uuid(),'{{pool}}','{{pipeline}}','process','manual',now()),
                  (gen_random_uuid(),'{{pool}}','{{pipeline}}','capture','manual',now());
            INSERT INTO scfd.runs(id,container_id,pipeline_id,kind,trigger,scheduled_for,queued_at,status,frozen)
            VALUES(gen_random_uuid(),'{{pool}}','{{pipeline}}','harvest','manual',now(),now(),'queued',
                   '{{OldFrozen}}'),
                  (gen_random_uuid(),'{{pool}}','{{pipeline}}','process','manual',now(),now(),'completed','{}'),
                  (gen_random_uuid(),'{{pool}}','{{pipeline}}','capture','manual',now(),now(),'completed','{"kind":"capture"}');
            """);
        const string Kinds = "SELECT string_agg(kind, ',' ORDER BY kind) FROM (SELECT kind FROM scfd.schedules UNION ALL SELECT kind FROM scfd.runs) all_kinds";
        const string Frozen = "SELECT frozen::text FROM scfd.runs WHERE kind IN ('harvest','post_follow_up_capture')";
        var before = await ScalarAsync<string>(Kinds);
        before.Should().Be("capture,capture,discover,harvest,harvest,process,process");

        await ExecuteAsync(DescribeNewPublishers);
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal("035-stage-names", "036-scfd-data-keys", "037-drop-post-verdict", "038-processing-results-link", "039-discovery-attempts", "040-wire-casing", "041-subjects", "042-drop-containers", "043-drop-source-scopes", "044-drop-source-external-ref", "045-drop-source-ai-allowed", "046-drop-group-short-name", "047-drop-source-coverage-completeness-consent", "048-drop-source-pool-shareable", "049-post-publishers", "050-post-publisher-key", "051-post-sources", "052-post-source-json", "053-source-string-bounds", "054-source-native-enums", "055-post-source-publisher-required", "056-drop-post-source-defaults", "057-update-times", "058-declared-flag", "059-publisher-snake-keys", "060-publisher-update-time-required", "061-drop-post-embeddings", "062-resource-usage", "063-capture-retention", "064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");

        (await ScalarAsync<string>(Kinds)).Should().Be(
            "capture,capture,post_content_processing,post_content_processing,post_follow_up_capture,post_follow_up_capture,post_preview_capture");
        var frozen = await ScalarAsync<string>(Frozen);
        frozen.Should().Contain("\"kind\": \"postFollowUpCapture\"").And.Contain("\"postPreviewCapture\": [").And.Contain("\"postContentProcessing\": [")
            .And.NotContain("\"discover\"").And.NotContain("\"harvest\"");
        (await ScalarAsync<string>("SELECT frozen::text FROM scfd.runs WHERE kind = 'capture'")).Should().Contain("\"kind\": \"capture\"");
        (await ScalarAsync<bool>("SELECT count(*) = 1 FROM pg_constraint WHERE conname = 'ck_runs_kind' AND convalidated")).Should().BeTrue();

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 34, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings", "060-publisher-update-time-required", "059-publisher-snake-keys", "058-declared-flag", "057-update-times", "056-drop-post-source-defaults", "055-post-source-publisher-required", "054-source-native-enums", "053-source-string-bounds", "052-post-source-json", "051-post-sources", "050-post-publisher-key", "049-post-publishers", "048-drop-source-pool-shareable", "047-drop-source-coverage-completeness-consent", "046-drop-group-short-name", "045-drop-source-ai-allowed", "044-drop-source-external-ref", "043-drop-source-scopes", "042-drop-containers", "041-subjects", "040-wire-casing", "039-discovery-attempts", "038-processing-results-link", "037-drop-post-verdict", "036-scfd-data-keys", "035-stage-names");

        (await ScalarAsync<string>(Kinds)).Should().Be(before);
        var restored = await ScalarAsync<string>(Frozen);
        restored.Should().Contain("\"kind\": \"harvest\"").And.Contain("\"discover\": [").And.Contain("\"process\": [").And.NotContain("postFollowUpCapture");
        await FluentActions.Awaiting(() => ExecuteAsync($"INSERT INTO scfd.schedules(id,container_id,pipeline_id,kind,mode,created_at) VALUES(gen_random_uuid(),'{pool}','{pipeline}','post_preview_capture','manual',now())"))
            .Should().ThrowAsync<Npgsql.PostgresException>("the old check names only the old kinds");
    }

    [Fact]
    public async Task Rollback_ShouldPutHarvestBackIntoEachName_AndApplyShouldTakeItOutAgain_AcrossTheObjectNameMigration()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        var plain = await ObjectNamesAsync();
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 41, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings", "060-publisher-update-time-required", "059-publisher-snake-keys", "058-declared-flag", "057-update-times", "056-drop-post-source-defaults", "055-post-source-publisher-required", "054-source-native-enums", "053-source-string-bounds", "052-post-source-json", "051-post-sources", "050-post-publisher-key", "049-post-publishers", "048-drop-source-pool-shareable", "047-drop-source-coverage-completeness-consent", "046-drop-group-short-name", "045-drop-source-ai-allowed", "044-drop-source-external-ref", "043-drop-source-scopes", "042-drop-containers");
        var beforeContainersWentAway = await ObjectNamesAsync();

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 32, CancellationToken.None)).Should().Equal("041-subjects", "040-wire-casing", "039-discovery-attempts", "038-processing-results-link", "037-drop-post-verdict", "036-scfd-data-keys", "035-stage-names", "034-scfd-ai-subjects", "033-scfd-object-names");
        var former = await ObjectNamesAsync();

        former.Should().OnlyContain(name => name.Contains("harvest_"), "every constraint and index at 032 holds the old prefix");
        former.Select(name => name.Remove(name.IndexOf("harvest_", StringComparison.Ordinal), "harvest_".Length))
            .Select(name => System.Text.RegularExpressions.Regex.Replace(System.Text.RegularExpressions.Regex.Replace(name, "(?<!d)entities", "subjects"), "(?<!d)entity", "subject")).Should()
            .BeEquivalentTo(beforeContainersWentAway.Where(name => name != "index ix_processing_results_link"
                && name != "constraint discoveries.discoveries_detail_attempts_not_null"),
                "038 adds an index and 039 a NOT NULL column that 032 never had, and 041 renames the entity names to subject");

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal("033-scfd-object-names", "034-scfd-ai-subjects", "035-stage-names", "036-scfd-data-keys", "037-drop-post-verdict", "038-processing-results-link", "039-discovery-attempts", "040-wire-casing", "041-subjects", "042-drop-containers", "043-drop-source-scopes", "044-drop-source-external-ref", "045-drop-source-ai-allowed", "046-drop-group-short-name", "047-drop-source-coverage-completeness-consent", "048-drop-source-pool-shareable", "049-post-publishers", "050-post-publisher-key", "051-post-sources", "052-post-source-json", "053-source-string-bounds", "054-source-native-enums", "055-post-source-publisher-required", "056-drop-post-source-defaults", "057-update-times", "058-declared-flag", "059-publisher-snake-keys", "060-publisher-update-time-required", "061-drop-post-embeddings", "062-resource-usage", "063-capture-retention", "064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");
        (await ObjectNamesAsync()).Should().BeEquivalentTo(plain);
        (await HarvestNamesAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task ApplyPending_ShouldMoveTheAiPostSubjectsAndTheLabelToScfd_AndRollbackShouldPutThemBack()
    {
        const string Subjects = "SELECT string_agg(coalesce(subject, '-'), ',' ORDER BY id) FROM ai.ai_inferences";
        const string Items = "SELECT string_agg(subject || '|' || labelled_by, ',' ORDER BY id) FROM ai.ai_eval_items";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 33, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings", "060-publisher-update-time-required", "059-publisher-snake-keys", "058-declared-flag", "057-update-times", "056-drop-post-source-defaults", "055-post-source-publisher-required", "054-source-native-enums", "053-source-string-bounds", "052-post-source-json", "051-post-sources", "050-post-publisher-key", "049-post-publishers", "048-drop-source-pool-shareable", "047-drop-source-coverage-completeness-consent", "046-drop-group-short-name", "045-drop-source-ai-allowed", "044-drop-source-external-ref", "043-drop-source-scopes", "042-drop-containers", "041-subjects", "040-wire-casing", "039-discovery-attempts", "038-processing-results-link", "037-drop-post-verdict", "036-scfd-data-keys", "035-stage-names", "034-scfd-ai-subjects");
        var post = Guid.NewGuid();
        await ExecuteAsync($"""
            CREATE SCHEMA ai;
            CREATE TABLE ai.ai_inferences (id integer PRIMARY KEY, subject varchar(256) NULL);
            CREATE TABLE ai.ai_eval_items (id integer PRIMARY KEY, subject varchar(256) NULL, labelled_by varchar(256) NULL);
            INSERT INTO ai.ai_inferences (id, subject) VALUES (1, 'harvest:post:{post:D}@3'), (2, 'harvest:capture:{post:D}'), (3, NULL);
            INSERT INTO ai.ai_eval_items (id, subject, labelled_by) VALUES (1, 'harvest:post:{post:D}', 'harvest:current-answer'), (2, 'other:1', 'operator');
            """);

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal("034-scfd-ai-subjects", "035-stage-names", "036-scfd-data-keys", "037-drop-post-verdict", "038-processing-results-link", "039-discovery-attempts", "040-wire-casing", "041-subjects", "042-drop-containers", "043-drop-source-scopes", "044-drop-source-external-ref", "045-drop-source-ai-allowed", "046-drop-group-short-name", "047-drop-source-coverage-completeness-consent", "048-drop-source-pool-shareable", "049-post-publishers", "050-post-publisher-key", "051-post-sources", "052-post-source-json", "053-source-string-bounds", "054-source-native-enums", "055-post-source-publisher-required", "056-drop-post-source-defaults", "057-update-times", "058-declared-flag", "059-publisher-snake-keys", "060-publisher-update-time-required", "061-drop-post-embeddings", "062-resource-usage", "063-capture-retention", "064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");
        (await ScalarAsync<string>(Subjects)).Should().Be($"scfd:post:{post:D}@3,scfd:capture:{post:D},-", "034 moves the post subjects and 036 the capture ones");
        (await ScalarAsync<string>(Items)).Should().Be($"scfd:post:{post:D}|scfd:current-answer,other:1|operator");

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 33, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings", "060-publisher-update-time-required", "059-publisher-snake-keys", "058-declared-flag", "057-update-times", "056-drop-post-source-defaults", "055-post-source-publisher-required", "054-source-native-enums", "053-source-string-bounds", "052-post-source-json", "051-post-sources", "050-post-publisher-key", "049-post-publishers", "048-drop-source-pool-shareable", "047-drop-source-coverage-completeness-consent", "046-drop-group-short-name", "045-drop-source-ai-allowed", "044-drop-source-external-ref", "043-drop-source-scopes", "042-drop-containers", "041-subjects", "040-wire-casing", "039-discovery-attempts", "038-processing-results-link", "037-drop-post-verdict", "036-scfd-data-keys", "035-stage-names", "034-scfd-ai-subjects");
        (await ScalarAsync<string>(Subjects)).Should().Be($"harvest:post:{post:D}@3,harvest:capture:{post:D},-");
        (await ScalarAsync<string>(Items)).Should().Be($"harvest:post:{post:D}|harvest:current-answer,other:1|operator");
    }

    [Fact]
    public async Task ApplyPending_ShouldReadTheOldCaptureSubjectsAndRowKeysAsTheNewOnes_AndRollbackShouldRestoreThem()
    {
        const string Hash = "0123456789abcdef01234567";
        const string Calendar = "https://uzexpocentre.uz/en/calendar";
        const string Subjects = "SELECT string_agg(coalesce(subject, '-'), ',' ORDER BY id) FROM ai.ai_inferences";
        const string Items = "SELECT string_agg(subject || '|' || labelled_by, ',' ORDER BY id) FROM ai.ai_eval_items";
        const string Links = "SELECT string_agg(external_key || '|' || coalesce(origin_key, '-'), ',' ORDER BY url) FROM scfd.post_links";
        const string Discoveries = "SELECT string_agg(external_key, ',' ORDER BY url) FROM scfd.discoveries";
        const string Offers = "SELECT string_agg(coalesce(offer->>'externalKey', '-') || '|' || coalesce(offer->>'link', ''), ',' ORDER BY entity_id) FROM scfd.entity_relations";
        const string OffersNow = "SELECT string_agg(coalesce(offer->>'externalKey', '-') || '|' || coalesce(offer->>'link', ''), ',' ORDER BY subject_id) FROM scfd.subject_relations";
        const string Payloads = "SELECT string_agg(coalesce(payload->>'externalKey', '-'), ',' ORDER BY target) FROM scfd.work_item";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 35, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings", "060-publisher-update-time-required", "059-publisher-snake-keys", "058-declared-flag", "057-update-times", "056-drop-post-source-defaults", "055-post-source-publisher-required", "054-source-native-enums", "053-source-string-bounds", "052-post-source-json", "051-post-sources", "050-post-publisher-key", "049-post-publishers", "048-drop-source-pool-shareable", "047-drop-source-coverage-completeness-consent", "046-drop-group-short-name", "045-drop-source-ai-allowed", "044-drop-source-external-ref", "043-drop-source-scopes", "042-drop-containers", "041-subjects", "040-wire-casing", "039-discovery-attempts", "038-processing-results-link", "037-drop-post-verdict", "036-scfd-data-keys");
        Guid pool = Guid.NewGuid(), source = Guid.NewGuid(), pipeline = Guid.NewGuid(), run = Guid.NewGuid(), post = Guid.NewGuid(), capture = Guid.NewGuid();
        string oldKey = $"{Calendar}#harvest-row-{Hash}", newKey = $"{Calendar}#row-{Hash}";
        const string Olx = "https://olx.uz/d/obyavlenie/flat-1.html";
        await ExecuteAsync($$"""
            INSERT INTO scfd.containers(id,kind,created_at) VALUES('{{pool}}','pool',now());
            INSERT INTO scfd.sources(id,container_id,family,handle,coverage,completeness,posture,state_since,created_at)
            VALUES('{{source}}','{{pool}}','site','uzexpocentre.uz','whole','complete','own_fetch',now(),now());
            INSERT INTO scfd.pipelines(id,container_id,source_id,scope_key,state,state_since,created_at)
            VALUES('{{pipeline}}','{{pool}}','{{source}}','keys','active',now(),now());
            INSERT INTO scfd.runs(id,container_id,pipeline_id,kind,trigger,scheduled_for,queued_at,status,frozen)
            VALUES('{{run}}','{{pool}}','{{pipeline}}','capture','manual',now(),now(),'completed','{}');
            INSERT INTO scfd.posts(id,container_id,kind,state_since,first_seen_at,last_changed_at) VALUES('{{post}}','{{pool}}','event',now(),now(),now());
            INSERT INTO scfd.entities(id,container_id,entity_type,name,name_key,first_seen_at,last_seen_at,created_at,updated_at)
            VALUES ('00000000-0000-7000-8000-000000000001','{{pool}}','listing','a','a',now(),now(),now(),now()),
                   ('00000000-0000-7000-8000-000000000002','{{pool}}','listing','b','b',now(),now(),now(),now()),
                   ('00000000-0000-7000-8000-000000000003','{{pool}}','event','c','c',now(),now(),now(),now());
            CREATE SCHEMA ai;
            CREATE TABLE ai.ai_inferences (id integer PRIMARY KEY, subject varchar(256) NULL);
            CREATE TABLE ai.ai_eval_items (id integer PRIMARY KEY, subject varchar(256) NULL, labelled_by varchar(256) NULL);
            INSERT INTO ai.ai_inferences (id, subject) VALUES (1, 'harvest:capture:{{capture:D}}'), (2, 'scfd:post:{{capture:D}}@3'), (3, 'other:1'), (4, NULL);
            INSERT INTO ai.ai_eval_items (id, subject, labelled_by) VALUES (1, 'harvest:capture:{{capture:D}}', 'operator'), (2, 'other:1', 'operator');
            INSERT INTO scfd.post_links(id,container_id,source_id,post_id,external_key,url,url_key,origin_key,state_since,first_seen_at,last_changed_at)
            VALUES (gen_random_uuid(),'{{pool}}','{{source}}','{{post}}','{{oldKey}}','https://x/1',decode(md5('1'),'hex'),'{{oldKey}}',now(),now(),now()),
                   (gen_random_uuid(),'{{pool}}','{{source}}','{{post}}','{{oldKey}}-2','https://x/2',decode(md5('2'),'hex'),'{{oldKey}}-2',now(),now(),now()),
                   (gen_random_uuid(),'{{pool}}','{{source}}','{{post}}','{{Olx}}','https://x/3',decode(md5('3'),'hex'),'olx.uz:ad:1',now(),now(),now()),
                   (gen_random_uuid(),'{{pool}}','{{source}}','{{post}}','{{Calendar}}#row-short','https://x/4',decode(md5('4'),'hex'),NULL,now(),now(),now());
            INSERT INTO scfd.discoveries(id,container_id,source_id,external_key,url,first_seen_at,last_seen_at,next_detail_at)
            VALUES (gen_random_uuid(),'{{pool}}','{{source}}','{{oldKey}}','https://x/1',now(),now(),now()),
                   (gen_random_uuid(),'{{pool}}','{{source}}','{{Olx}}','https://x/3',now(),now(),now());
            INSERT INTO scfd.entity_relations(post_id,entity_id,container_id,content_hash,use_case,role,offer,confidence,created_at,updated_at)
            VALUES ('{{post}}','00000000-0000-7000-8000-000000000001','{{pool}}',decode(repeat('00',32),'hex'),'extract-listing','announcement',
                    '{"link":"a","externalKey":"{{oldKey}}-2"}',0.5,now(),now()),
                   ('{{post}}','00000000-0000-7000-8000-000000000002','{{pool}}',decode(repeat('00',32),'hex'),'extract-listing','announcement',
                    '{"link":"b","externalKey":"{{Olx}}"}',0.5,now(),now()),
                   ('{{post}}','00000000-0000-7000-8000-000000000003','{{pool}}',decode(repeat('00',32),'hex'),'extract-event','announcement',NULL,0.5,now(),now());
            INSERT INTO scfd.work_item(id,container_id,run_id,pipeline_id,host_key,step,target,payload,due_at,not_before,created_at)
            VALUES (gen_random_uuid(),'{{pool}}','{{run}}','{{pipeline}}','uzexpocentre.uz','check','https://x/1','{"linkId":"1","externalKey":"{{oldKey}}"}',now(),now(),now()),
                   (gen_random_uuid(),'{{pool}}','{{run}}','{{pipeline}}','olx.uz','check','https://x/3','{"linkId":"3","externalKey":"{{Olx}}"}',now(),now(),now()),
                   (gen_random_uuid(),'{{pool}}','{{run}}','{{pipeline}}','olx.uz','list','https://x/5',NULL,now(),now(),now());
            """);
        string oldLinks = $"{oldKey}|{oldKey},{oldKey}-2|{oldKey}-2,{Olx}|olx.uz:ad:1,{Calendar}#row-short|-";
        string newLinks = $"{newKey}|{newKey},{newKey}-2|{newKey}-2,{Olx}|olx.uz:ad:1,{Calendar}#row-short|-";

        await ExecuteAsync(DescribeNewPublishers);
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal("036-scfd-data-keys", "037-drop-post-verdict", "038-processing-results-link", "039-discovery-attempts", "040-wire-casing", "041-subjects", "042-drop-containers", "043-drop-source-scopes", "044-drop-source-external-ref", "045-drop-source-ai-allowed", "046-drop-group-short-name", "047-drop-source-coverage-completeness-consent", "048-drop-source-pool-shareable", "049-post-publishers", "050-post-publisher-key", "051-post-sources", "052-post-source-json", "053-source-string-bounds", "054-source-native-enums", "055-post-source-publisher-required", "056-drop-post-source-defaults", "057-update-times", "058-declared-flag", "059-publisher-snake-keys", "060-publisher-update-time-required", "061-drop-post-embeddings", "062-resource-usage", "063-capture-retention", "064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");

        (await ScalarAsync<string>(Subjects)).Should().Be($"scfd:capture:{capture:D},scfd:post:{capture:D}@3,other:1,-");
        (await ScalarAsync<string>(Items)).Should().Be($"scfd:capture:{capture:D}|operator,other:1|operator");
        (await ScalarAsync<string>(Links)).Should().Be(newLinks, "only a whole #harvest-row- fragment moves, in the key and in the origin");
        (await ScalarAsync<string>(Discoveries)).Should().Be($"{newKey},{Olx}");
        (await ScalarAsync<string>(OffersNow)).Should().Be($"{newKey}-2|a,{Olx}|b,-|");
        (await ScalarAsync<string>(Payloads)).Should().Be($"{newKey},{Olx},-");
        (await ScalarAsync<bool>("SELECT count(DISTINCT external_key) = count(*) FROM scfd.post_links")).Should().BeTrue("the replace is one to one");

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 35, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings", "060-publisher-update-time-required", "059-publisher-snake-keys", "058-declared-flag", "057-update-times", "056-drop-post-source-defaults", "055-post-source-publisher-required", "054-source-native-enums", "053-source-string-bounds", "052-post-source-json", "051-post-sources", "050-post-publisher-key", "049-post-publishers", "048-drop-source-pool-shareable", "047-drop-source-coverage-completeness-consent", "046-drop-group-short-name", "045-drop-source-ai-allowed", "044-drop-source-external-ref", "043-drop-source-scopes", "042-drop-containers", "041-subjects", "040-wire-casing", "039-discovery-attempts", "038-processing-results-link", "037-drop-post-verdict", "036-scfd-data-keys");

        (await ScalarAsync<string>(Subjects)).Should().Be($"harvest:capture:{capture:D},scfd:post:{capture:D}@3,other:1,-");
        (await ScalarAsync<string>(Items)).Should().Be($"harvest:capture:{capture:D}|operator,other:1|operator");
        (await ScalarAsync<string>(Links)).Should().Be(oldLinks);
        (await ScalarAsync<string>(Discoveries)).Should().Be($"{oldKey},{Olx}");
        (await ScalarAsync<string>(Offers)).Should().Be($"{oldKey}-2|a,{Olx}|b,-|");
        (await ScalarAsync<string>(Payloads)).Should().Be($"{oldKey},{Olx},-");
    }

    [Fact]
    public async Task ApplyPending_ShouldStripTheVerdictFromEveryStoredPost_KeepItsFormatAsTheEventKind_AndRollbackShouldChangeNothing()
    {
        const string Runway = """{"classifier":"model:x@post-tags:1","verdict":"relevant","confidence":0.9,"reason":"event under style-fashion","kind":"runway"}""";
        const string Typed = """{"classifier":"model:x@post-tags:1","verdict":"irrelevant","confidence":0.9,"reason":"off every wanted pair","kind":"event"}""";
        const string Bases = "SELECT string_agg(base::text, '|' ORDER BY first_seen_at) FROM scfd.posts";
        const string Provenance = "SELECT string_agg(field_prov::text, '|' ORDER BY first_seen_at) FROM scfd.posts";
        const string Readings = "SELECT fields::text || '|' || tier_map::text FROM scfd.link_readings";
        const string Payloads = "SELECT string_agg(payload::text, '|' ORDER BY id) FROM scfd.subscription_event";
        const string Revisions = "SELECT string_agg(array_to_string(updated_fields, ',') || ';', '' ORDER BY revision) FROM scfd.post_revisions";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 36, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings", "060-publisher-update-time-required", "059-publisher-snake-keys", "058-declared-flag", "057-update-times", "056-drop-post-source-defaults", "055-post-source-publisher-required", "054-source-native-enums", "053-source-string-bounds", "052-post-source-json", "051-post-sources", "050-post-publisher-key", "049-post-publishers", "048-drop-source-pool-shareable", "047-drop-source-coverage-completeness-consent", "046-drop-group-short-name", "045-drop-source-ai-allowed", "044-drop-source-external-ref", "043-drop-source-scopes", "042-drop-containers", "041-subjects", "040-wire-casing", "039-discovery-attempts", "038-processing-results-link", "037-drop-post-verdict");
        Guid tenant = Guid.NewGuid(), pool = Guid.NewGuid(), source = Guid.NewGuid(), subscription = Guid.NewGuid(), link = Guid.NewGuid();
        Guid formatted = Guid.NewGuid(), typed = Guid.NewGuid(), plain = Guid.NewGuid();
        await ExecuteAsync($$"""
            INSERT INTO scfd.tenants(id,slug,name,created_at) VALUES('{{tenant}}','events','Events',now());
            INSERT INTO scfd.containers(id,kind,created_at) VALUES('{{pool}}','pool',now());
            INSERT INTO scfd.sources(id,container_id,family,handle,coverage,completeness,posture,state_since,created_at)
            VALUES('{{source}}','{{pool}}','site','afisha.uz','whole','complete','own_fetch',now(),now());
            INSERT INTO scfd.posts(id,container_id,kind,state_since,first_seen_at,last_changed_at,base,field_prov)
            VALUES ('{{formatted}}','{{pool}}','event',now(),now(),now(),
                    '{"kind":"event","title":"Show","classification":{{Runway}},"fieldSources":{"title":{"rule":"t"},"classification":{"rule":"c"} } }',
                    '{"title":"{{link}}","classification":"{{link}}"}'),
                   ('{{typed}}','{{pool}}','event',now(),now() + interval '1 second',now(),
                    '{"kind":"event","title":"Fair","classification":{{Typed}} }','{"title":"{{link}}"}'),
                   ('{{plain}}','{{pool}}','event',now(),now() + interval '2 second',now(),'{"kind":"event","title":"Plain"}','{}');
            INSERT INTO scfd.post_links(id,container_id,source_id,post_id,external_key,url,url_key,state_since,first_seen_at,last_changed_at)
            VALUES ('{{link}}','{{pool}}','{{source}}','{{formatted}}','show','https://afisha.uz/show',decode(md5('show'),'hex'),now(),now(),now());
            INSERT INTO scfd.link_readings(link_id,container_id,capture_id,captured_at,extractor_version,fields,tier_map,updated_at)
            VALUES ('{{link}}','{{pool}}',gen_random_uuid(),now(),'rules@5','{"title":"Show","classification":{{Runway}} }',
                    '{"title":{"rule":"t"},"classification":{"rule":"c"} }',now());
            INSERT INTO scfd.subscriptions(id,tenant_id,container_id,kind,mode,created_at) VALUES('{{subscription}}','{{tenant}}','{{pool}}','tag','pull',now());
            INSERT INTO scfd.subscription_event(subscription_id,event_id,item_id,type,post_id,revision,occurred_at,payload)
            VALUES ('{{subscription}}',gen_random_uuid(),'item-1','post.new','{{formatted}}',1,now(),
                    '{"id":"{{formatted}}","revision":1,"base":{"title":"Show","classification":{{Runway}} },"fieldSources":{"classification":"{{link}}"} }'),
                   ('{{subscription}}',gen_random_uuid(),'item-2','post.new','{{typed}}',1,now(),
                    '{"id":"{{typed}}","revision":1,"base":{"title":"Fair","classification":{{Typed}} } }'),
                   ('{{subscription}}',gen_random_uuid(),'item-3','link.state','{{plain}}',1,now(),NULL);
            INSERT INTO scfd.post_revisions(container_id,post_id,revision,at,changed)
            VALUES ('{{pool}}','{{formatted}}',1,now(),'{created}'),('{{pool}}','{{formatted}}',2,now(),'{classification,extras,tags}'),
                   ('{{pool}}','{{formatted}}',3,now(),'{classification}');
            """);

        await ExecuteAsync(DescribeNewPublishers);
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal("037-drop-post-verdict", "038-processing-results-link", "039-discovery-attempts", "040-wire-casing", "041-subjects", "042-drop-containers", "043-drop-source-scopes", "044-drop-source-external-ref", "045-drop-source-ai-allowed", "046-drop-group-short-name", "047-drop-source-coverage-completeness-consent", "048-drop-source-pool-shareable", "049-post-publishers", "050-post-publisher-key", "051-post-sources", "052-post-source-json", "053-source-string-bounds", "054-source-native-enums", "055-post-source-publisher-required", "056-drop-post-source-defaults", "057-update-times", "058-declared-flag", "059-publisher-snake-keys", "060-publisher-update-time-required", "061-drop-post-embeddings", "062-resource-usage", "063-capture-retention", "064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");

        var bases = await ScalarAsync<string>(Bases);
        bases.Should().NotContain("classification").And.NotContain("verdict");
        bases.Should().Be("""{"kind": "event", "title": "Show", "eventKind": "runway", "fieldSources": {"title": {"rule": "t"}}}|"""
            + """{"kind": "event", "title": "Fair"}|{"kind": "event", "title": "Plain"}""",
            "an extract-event format becomes the event kind; a kind copied from the subject type goes with the verdict");
        (await ScalarAsync<string>(Provenance)).Should().Be($$"""{"title": "{{link}}"}|{"title": "{{link}}"}|{}""");
        (await ScalarAsync<string>(Readings)).Should().Be("""{"title": "Show"}|{"title": {"rule": "t"}}""");
        var payloads = await ScalarAsync<string>(Payloads);
        payloads.Should().NotContain("classification");
        payloads.Should().Contain("\"eventKind\": \"runway\"").And.Contain("\"fieldSources\": {}");
        (await ScalarAsync<string>(Revisions)).Should().Be("created;extras,tags;;");

        var stripped = (bases, payloads);
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().BeEmpty();
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 36, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings", "060-publisher-update-time-required", "059-publisher-snake-keys", "058-declared-flag", "057-update-times", "056-drop-post-source-defaults", "055-post-source-publisher-required", "054-source-native-enums", "053-source-string-bounds", "052-post-source-json", "051-post-sources", "050-post-publisher-key", "049-post-publishers", "048-drop-source-pool-shareable", "047-drop-source-coverage-completeness-consent", "046-drop-group-short-name", "045-drop-source-ai-allowed", "044-drop-source-external-ref", "043-drop-source-scopes", "042-drop-containers", "041-subjects", "040-wire-casing", "039-discovery-attempts", "038-processing-results-link", "037-drop-post-verdict");
        (await ScalarAsync<string>(Bases), await ScalarAsync<string>(Payloads)).Should().Be(stripped, "the verdicts cannot come back");
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal("037-drop-post-verdict", "038-processing-results-link", "039-discovery-attempts", "040-wire-casing", "041-subjects", "042-drop-containers", "043-drop-source-scopes", "044-drop-source-external-ref", "045-drop-source-ai-allowed", "046-drop-group-short-name", "047-drop-source-coverage-completeness-consent", "048-drop-source-pool-shareable", "049-post-publishers", "050-post-publisher-key", "051-post-sources", "052-post-source-json", "053-source-string-bounds", "054-source-native-enums", "055-post-source-publisher-required", "056-drop-post-source-defaults", "057-update-times", "058-declared-flag", "059-publisher-snake-keys", "060-publisher-update-time-required", "061-drop-post-embeddings", "062-resource-usage", "063-capture-retention", "064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");
        (await ScalarAsync<string>(Bases), await ScalarAsync<string>(Payloads)).Should().Be(stripped, "a rerun finds nothing left to do");
    }

    [Fact]
    public async Task ApplyPending_ShouldIndexProcessingResultsByLink_AndRollbackShouldDropOnlyTheIndex()
    {
        const string Index = "scfd.ix_processing_results_link";
        // An index that does not exist reads as an empty definition.
        const string Definition = $"SELECT coalesce(pg_get_indexdef(to_regclass('{Index}')), '')";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Guid pool = Guid.NewGuid(), source = Guid.NewGuid(), pipeline = Guid.NewGuid(), post = Guid.NewGuid(), link = Guid.NewGuid(), run = Guid.NewGuid();
        await ExecuteAsync($$"""
            {{FixturePublisher}}
            INSERT INTO scfd.post_sources(id,family,handle,posture,state_since,created_at,post_publisher_id,permission,robots_policy,authority,retention_class,capability_policy,state,model_processing,is_declared)
            VALUES('{{source}}','site','olx.uz','own_fetch',now(),now(),'00000000-0000-7000-8000-00000000beef','open','obey',50,'standard',jsonb_build_object(),'active','off',true);
            INSERT INTO scfd.pipelines(id,post_source_id,scope_key,state,state_since,created_at)
            VALUES('{{pipeline}}','{{source}}','*','active',now(),now());
            INSERT INTO scfd.runs(id,pipeline_id,kind,trigger,scheduled_for,queued_at,status)
            VALUES('{{run}}','{{pipeline}}','post_content_processing','manual',now(),now(),'completed');
            INSERT INTO scfd.posts(id,kind,state_since,first_seen_at,last_updated_at,base,field_prov)
            VALUES('{{post}}','listing',now(),now(),now(),'{"title":"Flat"}','{}');
            INSERT INTO scfd.post_links(id,post_source_id,post_id,external_key,url,url_key,state_since,first_seen_at,last_updated_at)
            VALUES('{{link}}','{{source}}','{{post}}','flat','https://olx.uz/flat',decode(md5('flat'),'hex'),now(),now(),now());
            INSERT INTO scfd.processing_results(capture_id,processor,link_id,run_id,next_ready_at,processed_at,result)
            VALUES(gen_random_uuid(),'rental-terms','{{link}}','{{run}}','infinity',now(),'{}');
            """);

        (await ScalarAsync<string>(Definition)).Should().EndWith("ON scfd.processing_results USING btree (link_id)");
        (await ScalarAsync<bool>($"SELECT indisvalid FROM pg_index WHERE indexrelid = '{Index}'::regclass")).Should().BeTrue();

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 37, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings", "060-publisher-update-time-required", "059-publisher-snake-keys", "058-declared-flag", "057-update-times", "056-drop-post-source-defaults", "055-post-source-publisher-required", "054-source-native-enums", "053-source-string-bounds", "052-post-source-json", "051-post-sources", "050-post-publisher-key", "049-post-publishers", "048-drop-source-pool-shareable", "047-drop-source-coverage-completeness-consent", "046-drop-group-short-name", "045-drop-source-ai-allowed", "044-drop-source-external-ref", "043-drop-source-scopes", "042-drop-containers", "041-subjects", "040-wire-casing", "039-discovery-attempts", "038-processing-results-link");
        (await ScalarAsync<string>(Definition)).Should().BeEmpty();
        (await ScalarAsync<long>("SELECT count(*) FROM scfd.processing_results")).Should().Be(1, "the rollback drops the index, never the results");

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal("038-processing-results-link", "039-discovery-attempts", "040-wire-casing", "041-subjects", "042-drop-containers", "043-drop-source-scopes", "044-drop-source-external-ref", "045-drop-source-ai-allowed", "046-drop-group-short-name", "047-drop-source-coverage-completeness-consent", "048-drop-source-pool-shareable", "049-post-publishers", "050-post-publisher-key", "051-post-sources", "052-post-source-json", "053-source-string-bounds", "054-source-native-enums", "055-post-source-publisher-required", "056-drop-post-source-defaults", "057-update-times", "058-declared-flag", "059-publisher-snake-keys", "060-publisher-update-time-required", "061-drop-post-embeddings", "062-resource-usage", "063-capture-retention", "064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");
        (await ScalarAsync<string>(Definition)).Should().EndWith("ON scfd.processing_results USING btree (link_id)");
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().BeEmpty();
    }

    [Fact]
    public async Task ApplyPending_ShouldCountDetailAttemptsFromZero_AndRollbackShouldMakeParkedDiscoveriesDueAgain()
    {
        const string Attempts = "SELECT string_agg(external_key || ':' || detail_state || ':' || detail_attempts, ',' ORDER BY external_key) FROM scfd.discoveries";
        const string Column = "table_name = 'scfd.discoveries' AND column_name = 'detail_attempts'";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 38, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings", "060-publisher-update-time-required", "059-publisher-snake-keys", "058-declared-flag", "057-update-times", "056-drop-post-source-defaults", "055-post-source-publisher-required", "054-source-native-enums", "053-source-string-bounds", "052-post-source-json", "051-post-sources", "050-post-publisher-key", "049-post-publishers", "048-drop-source-pool-shareable", "047-drop-source-coverage-completeness-consent", "046-drop-group-short-name", "045-drop-source-ai-allowed", "044-drop-source-external-ref", "043-drop-source-scopes", "042-drop-containers", "041-subjects", "040-wire-casing", "039-discovery-attempts");
        Guid pool = Guid.NewGuid(), source = Guid.NewGuid();
        await ExecuteAsync($$"""
            INSERT INTO scfd.containers(id,kind,created_at) VALUES('{{pool}}','pool',now());
            INSERT INTO scfd.sources(id,container_id,family,handle,coverage,completeness,posture,state_since,created_at)
            VALUES('{{source}}','{{pool}}','site','olx.uz','whole','complete','own_fetch',now(),now());
            INSERT INTO scfd.discoveries(id,container_id,source_id,external_key,url,first_seen_at,last_seen_at,next_detail_at,detail_state)
            VALUES (gen_random_uuid(),'{{pool}}','{{source}}','a','https://olx.uz/a',now(),now(),now(),'failed'),
                   (gen_random_uuid(),'{{pool}}','{{source}}','b','https://olx.uz/b',now(),now(),now(),'pending'),
                   (gen_random_uuid(),'{{pool}}','{{source}}','c','https://olx.uz/c',now(),now(),now(),'captured');
            """);

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal("039-discovery-attempts", "040-wire-casing", "041-subjects", "042-drop-containers", "043-drop-source-scopes", "044-drop-source-external-ref", "045-drop-source-ai-allowed", "046-drop-group-short-name", "047-drop-source-coverage-completeness-consent", "048-drop-source-pool-shareable", "049-post-publishers", "050-post-publisher-key", "051-post-sources", "052-post-source-json", "053-source-string-bounds", "054-source-native-enums", "055-post-source-publisher-required", "056-drop-post-source-defaults", "057-update-times", "058-declared-flag", "059-publisher-snake-keys", "060-publisher-update-time-required", "061-drop-post-embeddings", "062-resource-usage", "063-capture-retention", "064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");

        (await ScalarAsync<string>(Attempts)).Should().Be("a:failed:0,b:pending:0,c:captured:0", "existing failed rows start at 0");
        (await ColumnCountAsync($"{Column} AND data_type = 'integer' AND is_nullable = 'NO'")).Should().Be(1);
        (await ScalarAsync<string>("SELECT column_default FROM information_schema.columns WHERE table_schema = 'scfd' "
            + "AND table_name = 'discoveries' AND column_name = 'detail_attempts'")).Should().Be("0");

        await ExecuteAsync("UPDATE scfd.discoveries SET detail_attempts = 8, next_detail_at = 'infinity' WHERE external_key = 'a'");
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 38, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings", "060-publisher-update-time-required", "059-publisher-snake-keys", "058-declared-flag", "057-update-times", "056-drop-post-source-defaults", "055-post-source-publisher-required", "054-source-native-enums", "053-source-string-bounds", "052-post-source-json", "051-post-sources", "050-post-publisher-key", "049-post-publishers", "048-drop-source-pool-shareable", "047-drop-source-coverage-completeness-consent", "046-drop-group-short-name", "045-drop-source-ai-allowed", "044-drop-source-external-ref", "043-drop-source-scopes", "042-drop-containers", "041-subjects", "040-wire-casing", "039-discovery-attempts");

        (await ColumnCountAsync(Column)).Should().Be(0);
        (await ScalarAsync<string>("SELECT string_agg(external_key || ':' || detail_state, ',' ORDER BY external_key) FROM scfd.discoveries"))
            .Should().Be("a:failed,b:pending,c:captured", "the rollback forgets the counts, never the discoveries");
        (await ScalarAsync<bool>("SELECT next_detail_at > now() AND next_detail_at < 'infinity' FROM scfd.discoveries WHERE external_key = 'a'"))
            .Should().BeTrue("older code never parks, so a parked discovery comes due again");

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal("039-discovery-attempts", "040-wire-casing", "041-subjects", "042-drop-containers", "043-drop-source-scopes", "044-drop-source-external-ref", "045-drop-source-ai-allowed", "046-drop-group-short-name", "047-drop-source-coverage-completeness-consent", "048-drop-source-pool-shareable", "049-post-publishers", "050-post-publisher-key", "051-post-sources", "052-post-source-json", "053-source-string-bounds", "054-source-native-enums", "055-post-source-publisher-required", "056-drop-post-source-defaults", "057-update-times", "058-declared-flag", "059-publisher-snake-keys", "060-publisher-update-time-required", "061-drop-post-embeddings", "062-resource-usage", "063-capture-retention", "064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");
        (await ScalarAsync<string>(Attempts)).Should().Be("a:failed:0,b:pending:0,c:captured:0");
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().BeEmpty();
    }

    [Fact]
    public async Task ApplyPending_ShouldWriteHostPauseReasonsAsSnakeCaseAndAiFailureReasonsAsCamelCase_AndRollbackShouldRestoreThem()
    {
        const string Hosts = "SELECT string_agg(host_key || ':' || coalesce(pause_reason, '-'), ',' ORDER BY host_key) FROM scfd.host_state";
        const string Errors = "SELECT string_agg(last_error, '|' ORDER BY length(last_error)) FROM scfd.post_work";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 39, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings", "060-publisher-update-time-required", "059-publisher-snake-keys", "058-declared-flag", "057-update-times", "056-drop-post-source-defaults", "055-post-source-publisher-required", "054-source-native-enums", "053-source-string-bounds", "052-post-source-json", "051-post-sources", "050-post-publisher-key", "049-post-publishers", "048-drop-source-pool-shareable", "047-drop-source-coverage-completeness-consent", "046-drop-group-short-name", "045-drop-source-ai-allowed", "044-drop-source-external-ref", "043-drop-source-scopes", "042-drop-containers", "041-subjects", "040-wire-casing");
        await ExecuteAsync("""
            INSERT INTO scfd.host_state(host_key,pause_reason) VALUES ('a.example','RateLimited'),('b.example','ResponseTooLarge'),
                ('c.example','blocked'),('d.example',NULL);
            INSERT INTO scfd.containers(id,kind,created_at) VALUES('00000000-0000-0000-0000-0000000000b1','pool',now());
            INSERT INTO scfd.posts(id,container_id,kind,state_since,first_seen_at,last_changed_at)
            SELECT ('00000000-0000-0000-0000-00000000000' || n)::uuid,'00000000-0000-0000-0000-0000000000b1','event',now(),now(),now() FROM generate_series(1,4) n;
            SET session_replication_role = replica;
            INSERT INTO scfd.post_work(post_id,kind,container_id,content_hash,queued_at,not_before,last_error)
            VALUES ('00000000-0000-0000-0000-000000000001','post-tags','00000000-0000-0000-0000-0000000000b1',decode(repeat('00',32),'hex'),now(),now(),'rate-limited'),
                   ('00000000-0000-0000-0000-000000000002','post-tags','00000000-0000-0000-0000-0000000000b1',decode(repeat('00',32),'hex'),now(),now(),'use-case-incompatible'),
                   ('00000000-0000-0000-0000-000000000003','post-tags','00000000-0000-0000-0000-0000000000b1',decode(repeat('00',32),'hex'),now(),now(),'Provider said: bad-request');
            SET session_replication_role = DEFAULT;
            """);

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal("040-wire-casing", "041-subjects", "042-drop-containers", "043-drop-source-scopes", "044-drop-source-external-ref", "045-drop-source-ai-allowed", "046-drop-group-short-name", "047-drop-source-coverage-completeness-consent", "048-drop-source-pool-shareable", "049-post-publishers", "050-post-publisher-key", "051-post-sources", "052-post-source-json", "053-source-string-bounds", "054-source-native-enums", "055-post-source-publisher-required", "056-drop-post-source-defaults", "057-update-times", "058-declared-flag", "059-publisher-snake-keys", "060-publisher-update-time-required", "061-drop-post-embeddings", "062-resource-usage", "063-capture-retention", "064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");

        (await ScalarAsync<string>(Hosts)).Should().Be("a.example:rate_limited,b.example:response_too_large,c.example:blocked,d.example:-");
        (await ScalarAsync<string>(Errors)).Should().Be("rateLimited|useCaseIncompatible|Provider said: bad-request",
            "only an exact reason changes; a message that holds one stays");

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 39, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings", "060-publisher-update-time-required", "059-publisher-snake-keys", "058-declared-flag", "057-update-times", "056-drop-post-source-defaults", "055-post-source-publisher-required", "054-source-native-enums", "053-source-string-bounds", "052-post-source-json", "051-post-sources", "050-post-publisher-key", "049-post-publishers", "048-drop-source-pool-shareable", "047-drop-source-coverage-completeness-consent", "046-drop-group-short-name", "045-drop-source-ai-allowed", "044-drop-source-external-ref", "043-drop-source-scopes", "042-drop-containers", "041-subjects", "040-wire-casing");

        (await ScalarAsync<string>(Hosts)).Should().Be("a.example:RateLimited,b.example:ResponseTooLarge,c.example:Blocked,d.example:-");
        (await ScalarAsync<string>(Errors)).Should().Be("rate-limited|use-case-incompatible|Provider said: bad-request");

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal("040-wire-casing", "041-subjects", "042-drop-containers", "043-drop-source-scopes", "044-drop-source-external-ref", "045-drop-source-ai-allowed", "046-drop-group-short-name", "047-drop-source-coverage-completeness-consent", "048-drop-source-pool-shareable", "049-post-publishers", "050-post-publisher-key", "051-post-sources", "052-post-source-json", "053-source-string-bounds", "054-source-native-enums", "055-post-source-publisher-required", "056-drop-post-source-defaults", "057-update-times", "058-declared-flag", "059-publisher-snake-keys", "060-publisher-update-time-required", "061-drop-post-embeddings", "062-resource-usage", "063-capture-retention", "064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().BeEmpty();
    }

    [Fact]
    public async Task ApplyPending_ShouldWritePostTagsErrorsAsCamelCase_AndRollbackShouldRestoreThem()
    {
        const string Insert = """
            INSERT INTO scfd.containers(id,kind,created_at) VALUES('00000000-0000-0000-0000-0000000000b1','pool',now());
            INSERT INTO scfd.posts(id,container_id,kind,state_since,first_seen_at,last_changed_at)
            SELECT ('00000000-0000-0000-0000-00000000000' || n)::uuid,'00000000-0000-0000-0000-0000000000b1','event',now(),now(),now() FROM generate_series(1,4) n;
            SET session_replication_role = replica;
            INSERT INTO scfd.post_tags(post_id,content_hash,container_id,revision,status,error,created_at)
            VALUES ('00000000-0000-0000-0000-000000000001',decode(repeat('00',32),'hex'),'00000000-0000-0000-0000-0000000000b1',1,'failed','schema-invalid',now()),
                   ('00000000-0000-0000-0000-000000000002',decode(repeat('00',32),'hex'),'00000000-0000-0000-0000-0000000000b1',1,'failed','budget-exhausted',now()),
                   ('00000000-0000-0000-0000-000000000003',decode(repeat('00',32),'hex'),'00000000-0000-0000-0000-0000000000b1',1,'failed','Provider said: bad-request',now()),
                   ('00000000-0000-0000-0000-000000000004',decode(repeat('00',32),'hex'),'00000000-0000-0000-0000-0000000000b1',1,'unavailable',NULL,now());
            SET session_replication_role = DEFAULT;
            """;

        await AssertErrorReasonsRoundTripAsync("post_tags", Insert);
    }

    [Fact]
    public async Task ApplyPending_ShouldWritePostExtractionErrorsAsCamelCase_AndRollbackShouldRestoreThem()
    {
        const string Insert = """
            INSERT INTO scfd.containers(id,kind,created_at) VALUES('00000000-0000-0000-0000-0000000000b1','pool',now());
            INSERT INTO scfd.posts(id,container_id,kind,state_since,first_seen_at,last_changed_at)
            SELECT ('00000000-0000-0000-0000-00000000000' || n)::uuid,'00000000-0000-0000-0000-0000000000b1','event',now(),now(),now() FROM generate_series(1,4) n;
            SET session_replication_role = replica;
            INSERT INTO scfd.post_extractions(post_id,content_hash,use_case,container_id,revision,status,error,created_at,updated_at)
            VALUES ('00000000-0000-0000-0000-000000000001',decode(repeat('00',32),'hex'),'extract-event','00000000-0000-0000-0000-0000000000b1',1,'failed','schema-invalid',now(),now()),
                   ('00000000-0000-0000-0000-000000000002',decode(repeat('00',32),'hex'),'extract-listing','00000000-0000-0000-0000-0000000000b1',1,'failed','budget-exhausted',now(),now()),
                   ('00000000-0000-0000-0000-000000000003',decode(repeat('00',32),'hex'),'extract-event','00000000-0000-0000-0000-0000000000b1',1,'failed','Provider said: bad-request',now(),now()),
                   ('00000000-0000-0000-0000-000000000004',decode(repeat('00',32),'hex'),'extract-event','00000000-0000-0000-0000-0000000000b1',1,'unavailable',NULL,now(),now());
            SET session_replication_role = DEFAULT;
            """;

        await AssertErrorReasonsRoundTripAsync("post_extractions", Insert);
    }

    [Fact]
    public async Task ApplyPending_ShouldDropTheLinkReadingAiColumn_AndRollbackShouldAddItBackEmpty()
    {
        const string Column = "SELECT coalesce(max(data_type || ' ' || is_nullable), 'none') FROM information_schema.columns "
            + "WHERE table_schema = 'scfd' AND table_name = 'link_readings' AND column_name = 'ai'";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        (await ScalarAsync<string>(Column)).Should().Be("none");

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 72, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai");
        (await ScalarAsync<string>(Column)).Should().Be("jsonb YES");

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal("073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");
        (await ScalarAsync<string>(Column)).Should().Be("none");
    }

    [Fact]
    public async Task ApplyPending_ShouldMoveTheHistoryToScfdAndKeepItsRows_WhenTheDatabaseStoodAt032UnderTheHarvestSet()
    {
        const string Former = ScfdModuleConstants.FormerMigrationSetName;
        var harvestEra = new ServiceCollection().AddLogging();
        harvestEra.AddKeyedSingleton<IDbConnectionFactory>(Former, (_, _) => new DataSourceConnectionFactory(NpgsqlDataSource.Create(connectionString)));
        harvestEra.AddDatabaseBespokeMigrationSet(Former, _ => new ThroughBroker("032-scfd-schema"));
        await using (var formerHost = harvestEra.BuildServiceProvider())
        {
            Unwrap(await formerHost.GetRequiredService<IMigrationSetRegistry>().GetRunner(Former).ApplyPendingAsync("harvest-era", CancellationToken.None))
                .Should().Equal(Migrations.Take(32));
        }

        (await ScalarAsync<long>("SELECT count(*) FROM public.harvest_migration_history")).Should().Be(32);

        Unwrap(await Runner.ApplyPendingAsync("startup", CancellationToken.None)).Should().Equal("033-scfd-object-names", "034-scfd-ai-subjects", "035-stage-names", "036-scfd-data-keys", "037-drop-post-verdict", "038-processing-results-link", "039-discovery-attempts", "040-wire-casing", "041-subjects", "042-drop-containers", "043-drop-source-scopes", "044-drop-source-external-ref", "045-drop-source-ai-allowed", "046-drop-group-short-name", "047-drop-source-coverage-completeness-consent", "048-drop-source-pool-shareable", "049-post-publishers", "050-post-publisher-key", "051-post-sources", "052-post-source-json", "053-source-string-bounds", "054-source-native-enums", "055-post-source-publisher-required", "056-drop-post-source-defaults", "057-update-times", "058-declared-flag", "059-publisher-snake-keys", "060-publisher-update-time-required", "061-drop-post-embeddings", "062-resource-usage", "063-capture-retention", "064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");

        (await ScalarAsync<bool>("SELECT to_regclass('public.harvest_migration_history') IS NULL AND to_regclass('public.harvest_migration_history_events') IS NULL"))
            .Should().BeTrue("the set's first run moves the former name's history");
        (await ScalarAsync<long>("SELECT count(*) FROM public.scfd_migration_history WHERE applied_by = 'harvest-era'")).Should().Be(32);
        (await ScalarAsync<long>("SELECT count(*) FROM public.scfd_migration_history WHERE applied_by = 'startup'")).Should().Be(Migrations.Length - 32);
        (await ScalarAsync<long>("SELECT count(*) FROM public.scfd_migration_history_events WHERE verb = 'rename'")).Should().Be(1);
        var status = Unwrap(await Runner.GetStatusAsync(CancellationToken.None));
        status.Applied.Select(migration => migration.Ordinal).Should().Equal(Enumerable.Range(1, Migrations.Length));
        status.Pending.Should().BeEmpty();
        status.Drifted.Should().BeEmpty();
        (await HarvestNamesAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task ApplyPending_ShouldRenameTheEntityObjectsAndValuesToSubjects_AndRollbackShouldRestoreThem()
    {
        const string Left = "SELECT count(*) FROM pg_class WHERE relnamespace = 'scfd'::regnamespace AND relname ~ '(^|[^d])entit(y|ies)'";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 40, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings", "060-publisher-update-time-required", "059-publisher-snake-keys", "058-declared-flag", "057-update-times", "056-drop-post-source-defaults", "055-post-source-publisher-required", "054-source-native-enums", "053-source-string-bounds", "052-post-source-json", "051-post-sources", "050-post-publisher-key", "049-post-publishers", "048-drop-source-pool-shareable", "047-drop-source-coverage-completeness-consent", "046-drop-group-short-name", "045-drop-source-ai-allowed", "044-drop-source-external-ref", "043-drop-source-scopes", "042-drop-containers", "041-subjects");
        await ExecuteAsync("""
            INSERT INTO scfd.containers(id,kind,created_at) VALUES('00000000-0000-0000-0000-0000000000b1','pool',now());
            INSERT INTO scfd.posts(id,container_id,kind,state_since,first_seen_at,last_changed_at)
            SELECT ('00000000-0000-0000-0000-00000000000' || n)::uuid,'00000000-0000-0000-0000-0000000000b1','event',now(),now(),now() FROM generate_series(1,4) n;
            SET session_replication_role = replica;
            INSERT INTO scfd.entities(id,container_id,entity_type,name,name_key,first_seen_at,last_seen_at,created_at,updated_at)
            VALUES ('00000000-0000-0000-0000-0000000000a1','00000000-0000-0000-0000-0000000000b1','event','Fashion','fashion',now(),now(),now(),now());
            INSERT INTO scfd.entity_events(container_id,entity_id,entity_type,event_id,type,tx,payload,occurred_at)
            VALUES ('00000000-0000-0000-0000-0000000000b1','00000000-0000-0000-0000-0000000000a1','event',gen_random_uuid(),'entity.merged',pg_current_xact_id(),'{"relatedEntityId":"x"}',now());
            INSERT INTO scfd.post_work(post_id,kind,container_id,content_hash,queued_at,not_before)
            VALUES ('00000000-0000-0000-0000-000000000001','entity-resolve','00000000-0000-0000-0000-0000000000b1',decode(repeat('00',32),'hex'),now(),now());
            SET session_replication_role = DEFAULT;
            """);

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal("041-subjects", "042-drop-containers", "043-drop-source-scopes", "044-drop-source-external-ref", "045-drop-source-ai-allowed", "046-drop-group-short-name", "047-drop-source-coverage-completeness-consent", "048-drop-source-pool-shareable", "049-post-publishers", "050-post-publisher-key", "051-post-sources", "052-post-source-json", "053-source-string-bounds", "054-source-native-enums", "055-post-source-publisher-required", "056-drop-post-source-defaults", "057-update-times", "058-declared-flag", "059-publisher-snake-keys", "060-publisher-update-time-required", "061-drop-post-embeddings", "062-resource-usage", "063-capture-retention", "064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");

        (await ScalarAsync<long>(Left)).Should().Be(0, "no table, sequence, index or constraint keeps the word");
        (await ScalarAsync<string>("SELECT type || '|' || (payload ? 'relatedSubjectId') FROM scfd.subject_events")).Should().Be("subject.merged|true");
        (await ScalarAsync<string>("SELECT string_agg(kind, ',') FROM scfd.post_work")).Should().Be("subject-resolve");
        (await ConstraintAsync("ck_subject_events_type")).Should().Contain("subject.split").And.NotContain("entity.");
        (await ScalarAsync<long>("SELECT count(*) FROM information_schema.columns WHERE table_schema = 'scfd' AND column_name ~ 'entity'")).Should().Be(0);

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 40, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings", "060-publisher-update-time-required", "059-publisher-snake-keys", "058-declared-flag", "057-update-times", "056-drop-post-source-defaults", "055-post-source-publisher-required", "054-source-native-enums", "053-source-string-bounds", "052-post-source-json", "051-post-sources", "050-post-publisher-key", "049-post-publishers", "048-drop-source-pool-shareable", "047-drop-source-coverage-completeness-consent", "046-drop-group-short-name", "045-drop-source-ai-allowed", "044-drop-source-external-ref", "043-drop-source-scopes", "042-drop-containers", "041-subjects");

        (await ScalarAsync<string>("SELECT type || '|' || (payload ? 'relatedEntityId') FROM scfd.entity_events")).Should().Be("entity.merged|true");
        (await ScalarAsync<string>("SELECT string_agg(kind, ',') FROM scfd.post_work")).Should().Be("entity-resolve");
        (await ScalarAsync<long>("SELECT count(*) FROM pg_class WHERE relnamespace = 'scfd'::regnamespace AND relname ~ 'subject'")).Should().Be(0);
    }

    /// <summary>Applies 040 over rows an older writer left in a table's <c>error</c> column: an exact kebab-case reason becomes its
    /// camelCase form, a message that only holds one and a missing error stay, and the rollback restores the kebab-case reasons.</summary>
    /// <param name="table">The table in the schema scfd.</param>
    /// <param name="insert">The SQL that writes four rows: <c>schema-invalid</c>, <c>budget-exhausted</c>, a message and no error.</param>
    private async Task AssertErrorReasonsRoundTripAsync(string table, string insert)
    {
        var errors = $"SELECT string_agg(coalesce(error, '-'), '|' ORDER BY length(coalesce(error, '-')), error) FROM scfd.{table}";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 39, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings", "060-publisher-update-time-required", "059-publisher-snake-keys", "058-declared-flag", "057-update-times", "056-drop-post-source-defaults", "055-post-source-publisher-required", "054-source-native-enums", "053-source-string-bounds", "052-post-source-json", "051-post-sources", "050-post-publisher-key", "049-post-publishers", "048-drop-source-pool-shareable", "047-drop-source-coverage-completeness-consent", "046-drop-group-short-name", "045-drop-source-ai-allowed", "044-drop-source-external-ref", "043-drop-source-scopes", "042-drop-containers", "041-subjects", "040-wire-casing");
        await ExecuteAsync(insert);

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal("040-wire-casing", "041-subjects", "042-drop-containers", "043-drop-source-scopes", "044-drop-source-external-ref", "045-drop-source-ai-allowed", "046-drop-group-short-name", "047-drop-source-coverage-completeness-consent", "048-drop-source-pool-shareable", "049-post-publishers", "050-post-publisher-key", "051-post-sources", "052-post-source-json", "053-source-string-bounds", "054-source-native-enums", "055-post-source-publisher-required", "056-drop-post-source-defaults", "057-update-times", "058-declared-flag", "059-publisher-snake-keys", "060-publisher-update-time-required", "061-drop-post-embeddings", "062-resource-usage", "063-capture-retention", "064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required");

        (await ScalarAsync<string>(errors)).Should().Be("-|schemaInvalid|budgetExhausted|Provider said: bad-request",
            "only an exact reason changes; a message that holds one stays");

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 39, CancellationToken.None)).Should().Equal("076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names", "066-payload-stage-kinds", "065-drop-capture-expiry-index", "064-capture-scrub-index", "063-capture-retention", "062-resource-usage", "061-drop-post-embeddings", "060-publisher-update-time-required", "059-publisher-snake-keys", "058-declared-flag", "057-update-times", "056-drop-post-source-defaults", "055-post-source-publisher-required", "054-source-native-enums", "053-source-string-bounds", "052-post-source-json", "051-post-sources", "050-post-publisher-key", "049-post-publishers", "048-drop-source-pool-shareable", "047-drop-source-coverage-completeness-consent", "046-drop-group-short-name", "045-drop-source-ai-allowed", "044-drop-source-external-ref", "043-drop-source-scopes", "042-drop-containers", "041-subjects", "040-wire-casing");

        (await ScalarAsync<string>(errors)).Should().Be("-|schema-invalid|budget-exhausted|Provider said: bad-request");
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private async Task FailsAsync(string sql, string constraint)
    {
        var failure = await FluentActions.Awaiting(() => ExecuteAsync(sql)).Should().ThrowAsync<PostgresException>();

        failure.Which.ConstraintName.Should().Be(constraint);
    }

    /// <summary>Lists the set's non-partition tables: <c>scfd.</c>-qualified from 032 on, <c>harvest_</c>-named in public below it.</summary>
    private async Task<List<string>> ScfdTablesAsync()
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            SELECT CASE n.nspname WHEN 'scfd' THEN 'scfd.' || c.relname ELSE c.relname END
            FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
            WHERE c.relkind IN ('r', 'p') AND NOT c.relispartition
              AND (n.nspname = 'scfd'
                   OR n.nspname = 'public' AND c.relname LIKE 'harvest\_%')
            """, connection);
        var tables = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            tables.Add(reader.GetString(0));

        return tables;
    }

    /// <summary>Counts the columns of the set's non-partition tables that match a condition, whose <c>table_name</c> reads as
    /// <see cref="ScfdTablesAsync"/> names it: <c>scfd.</c>-qualified from 032 on, <c>harvest_</c>-named below it.</summary>
    private Task<long> ColumnCountAsync(string condition) => ScalarAsync<long>(
        $"""
         SELECT count(*) FROM (
             SELECT CASE table_schema WHEN 'scfd' THEN 'scfd.' || table_name ELSE table_name END AS table_name,
                    column_name, data_type, is_nullable
             FROM information_schema.columns
             WHERE table_schema = 'scfd' AND table_name NOT LIKE 'captures\_%'
                OR table_schema = 'public' AND table_name LIKE 'harvest\_%' AND table_name NOT LIKE 'harvest\_captures\_%'
         ) columns
         WHERE {condition}
         """);

    /// <summary>Returns a constraint's definition.</summary>
    private Task<string> ConstraintAsync(string name) =>
        ScalarAsync<string>($"SELECT pg_get_constraintdef(oid) FROM pg_constraint WHERE conname = '{name}'");

    /// <summary>Lists each relation, constraint, function, type and trigger in the schemas scfd and public whose name holds harvest.</summary>
    private Task<List<string>> HarvestNamesAsync() => NamesAsync(
        """
        SELECT 'relation ' || n.nspname || '.' || c.relname FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
        WHERE n.nspname IN ('scfd', 'public') AND c.relname ILIKE '%harvest%'
        UNION ALL
        SELECT 'constraint ' || n.nspname || '.' || con.conname FROM pg_constraint con JOIN pg_namespace n ON n.oid = con.connamespace
        WHERE n.nspname IN ('scfd', 'public') AND con.conname ILIKE '%harvest%'
        UNION ALL
        SELECT 'function ' || n.nspname || '.' || p.proname FROM pg_proc p JOIN pg_namespace n ON n.oid = p.pronamespace
        WHERE n.nspname IN ('scfd', 'public') AND p.proname ILIKE '%harvest%'
        UNION ALL
        SELECT 'type ' || n.nspname || '.' || t.typname FROM pg_type t JOIN pg_namespace n ON n.oid = t.typnamespace
        WHERE n.nspname IN ('scfd', 'public') AND t.typname ILIKE '%harvest%'
        UNION ALL
        SELECT 'trigger ' || n.nspname || '.' || t.tgname FROM pg_trigger t JOIN pg_class c ON c.oid = t.tgrelid
        JOIN pg_namespace n ON n.oid = c.relnamespace
        WHERE n.nspname IN ('scfd', 'public') AND t.tgname ILIKE '%harvest%'
        """);

    /// <summary>Lists the constraints and indexes in the schema scfd, as <c>constraint table.name</c> and <c>index name</c>.</summary>
    private Task<List<string>> ObjectNamesAsync() => NamesAsync(
        """
        SELECT 'constraint ' || rel.relname || '.' || con.conname FROM pg_constraint con JOIN pg_class rel ON rel.oid = con.conrelid
        WHERE con.connamespace = 'scfd'::regnamespace
        UNION ALL
        SELECT 'index ' || c.relname FROM pg_class c WHERE c.relnamespace = 'scfd'::regnamespace AND c.relkind IN ('i', 'I')
        """);

    private async Task<List<string>> NamesAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        var names = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            names.Add(reader.GetString(0));

        return names;
    }

    private async Task<T> ScalarAsync<T>(string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);

        return (T)(await command.ExecuteScalarAsync())!;
    }

    /// <summary>Returns a migrator result's value, failing the test with the migrator's own message otherwise.</summary>
    private static T Unwrap<T>(Result<T> result) where T : notnull =>
        result is Result<T>.Success success
            ? success.Value
            : throw new Xunit.Sdk.XunitException(((Result<T>.Failure)result).Error.Message);

    /// <summary>Reads the module's embedded migrations through one name, as the release that shipped that migration last did.</summary>
    /// <param name="last">The last migration the release shipped, such as <c>032-scfd-schema</c>.</param>
    private sealed class ThroughBroker(string last) : IMigrationBroker
    {
        private readonly EmbeddedResourceMigrationBroker _embedded = new(typeof(ScfdModuleAssembly).Assembly);

        public Result<IReadOnlyList<RawMigration>> Read() => _embedded.Read() switch
        {
            Result<IReadOnlyList<RawMigration>>.Success success => Result<IReadOnlyList<RawMigration>>.Ok(
                success.Value.Where(migration => string.CompareOrdinal(migration.Name, last) <= 0).ToList()),
            var failure => failure,
        };
    }
}
