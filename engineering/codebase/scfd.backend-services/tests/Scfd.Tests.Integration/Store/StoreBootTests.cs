using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace Scfd.Tests.Integration.Store;

/// <summary>The store's boot: create, check, migrate, check — and the refusal of a database SCFD cannot use.</summary>
public sealed class StoreBootTests
{
    [Fact]
    public async Task MigrateScfdOnStartup_ShouldCreateTheDatabaseAndApplyTheSetOnce_WhenTheDatabaseIsMissing()
    {
        await using var host = await ModuleHost.CreateAsync();

        var first = await host.Services.MigrateScfdOnStartupAsync("test");
        var second = await host.Services.MigrateScfdOnStartupAsync("test");

        first.Should().Equal("001-baseline", "002-drop-escalation", "003-fetching", "004-posts-delivery", "005-subscription-filter",
            "006-source-groups", "007-source-assets", "008-pipeline-stages", "009-step-operations", "010-post-unmatched",
            "011-taxonomy", "012-post-tags", "013-post-extractions", "014-entities", "015-entity-events",
            "016-model-processing", "017-processing-reruns", "018-subscription-selectors", "019-source-catalog", "020-asset-outcomes",
            "021-pipeline-auto-off", "022-post-duplicates", "023-source-image-policy", "024-enable-image-presets", "025-post-search",
            "026-search-snapshots", "027-search-event-dates", "028-group-short-name", "029-search-request-hashes",
            "030-run-history-keyset", "031-run-finished-index", "032-scfd-schema", "033-scfd-object-names",
            "034-scfd-ai-subjects", "035-stage-names", "036-scfd-data-keys", "037-drop-post-verdict",
            "038-processing-results-link", "039-discovery-attempts", "040-wire-casing", "041-subjects", "042-drop-containers", "043-drop-source-scopes", "044-drop-source-external-ref", "045-drop-source-ai-allowed", "046-drop-group-short-name", "047-drop-source-coverage-completeness-consent", "048-drop-source-pool-shareable", "049-post-publishers", "050-post-publisher-key", "051-post-sources", "052-post-source-json", "053-source-string-bounds", "054-source-native-enums",
            "055-post-source-publisher-required", "056-drop-post-source-defaults", "057-update-times", "058-declared-flag",
            "059-publisher-snake-keys",
            "060-publisher-update-time-required", "061-drop-post-embeddings", "062-resource-usage", "063-capture-retention",
            "064-capture-scrub-index", "065-drop-capture-expiry-index", "066-payload-stage-kinds", "067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required", "077-post-publisher-logo", "078-publisher-registration-flag", "079-source-asset-uuid-v7", "080-enum-member-names", "081-post-source-shape", "082-drop-source-check-policy", "083-wod-schema-ids", "084-run-change-notify", "085-post-publisher-logo-required", "086-content-source-categories", "087-content-source-category-member-identity", "088-entity-updates");
        second.Should().BeEmpty();
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd_migration_history")).Should().Be(first.Count);
        (await host.ScalarAsync<bool>("SELECT EXISTS (SELECT 1 FROM pg_extension WHERE extname = 'pg_trgm')")).Should().BeTrue();
    }

    [Fact]
    public async Task MigrateScfdOnStartup_ShouldServeTheEnumColumns_InTheProcessThatMadeTheirTypes()
    {
        await using var host = await ModuleHost.CreateAsync();
        await host.Services.MigrateScfdOnStartupAsync("test");

        await using var scope = host.Services.CreateAsyncScope();
        var broker = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var registered = (await broker.Declarer().DeclarePostSourceAsync(new PostSourceRegistration
        {
            Spec = PostSourceSpecs.Web("enums.example") with { ContentPublisherKey = await broker.Declarer().PublisherKeyAsync("enums.example") },
        })).ValueOrThrow();
        // A multi-word enum label is written to the row directly.
        var dataSource = host.Services.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey);
        await using (var update = dataSource.CreateCommand($"UPDATE scfd.post_sources SET platform_instance_type = 'you_tube' WHERE id = '{registered.Id}'"))
            await update.ExecuteNonQueryAsync();
        var read = (await broker.GetPostSourceAsync(registered.Id)).ValueOrThrow();
        (read.PlatformInstanceType, read.ReadMethod, read.Status).Should().Be((PlatformInstanceType.YouTube, ContentSourceReadMethod.Page, PostSourceStatus.Active));

        await using var command = dataSource.CreateCommand("SELECT platform_instance_type, status, read_method::text FROM scfd.post_sources WHERE platform_instance_type = $1");
        command.Parameters.Add(new NpgsqlParameter<PlatformInstanceType> { TypedValue = PlatformInstanceType.YouTube });
        await using var reader = await command.ExecuteReaderAsync();
        (await reader.ReadAsync()).Should().BeTrue();
        reader.GetFieldValue<PlatformInstanceType>(0).Should().Be(PlatformInstanceType.YouTube);
        reader.GetFieldValue<PostSourceStatus>(1).Should().Be(PostSourceStatus.Active);
        reader.GetString(2).Should().Be("page");
    }

    [Fact]
    public async Task MigrateScfdOnStartup_ShouldKeepItsHistoryApart_WhenTheConsumerHasItsOwnTables()
    {
        await using var host = await ModuleHost.CreateAsync();
        await host.Services.MigrateScfdOnStartupAsync("test");

        (await host.ScalarAsync<bool>("SELECT to_regclass('public.migration_history') IS NULL")).Should().BeTrue();
        (await host.ScalarAsync<long>("SELECT count(*) FROM pg_tables WHERE schemaname = 'public' AND tablename NOT LIKE 'scfd\\_migration\\_history%'"))
            .Should().Be(0, "public keeps only the migrator's history");
        (await host.ScalarAsync<long>("SELECT count(*) FROM pg_tables WHERE schemaname = 'scfd' AND tablename NOT LIKE 'captures\\_%'"))
            .Should().Be(62, "every SCFD table sits in the scfd schema beside a consumer's own");
    }

    [Fact]
    public async Task MigrateScfdOnStartup_ShouldRefuseAndApplyNothing_WhenTheDatabaseIsNotUtf8()
    {
        var connectionString = await (await PostgresServer.SharedAsync()).CreateDatabaseAsync("ascii", "SQL_ASCII");
        await using var host = await ModuleHost.CreateAsync(connectionString);

        var boot = () => host.Services.MigrateScfdOnStartupAsync("test");

        (await boot.Should().ThrowAsync<InvalidOperationException>())
            .WithMessage("SCFD refuses to start on this database: the database encoding is SQL_ASCII, not UTF8*");
        (await host.ScalarAsync<bool>("SELECT to_regclass('public.harvest_tenants') IS NULL AND to_regnamespace('scfd') IS NULL")).Should().BeTrue();
    }

    [Fact]
    public async Task EnsureCapturePartitions_ShouldCreateOnlyTheMissingMonths_WhenRunAgainWithMoreMonths()
    {
        await using var host = await ModuleHost.StartAsync();

        var created = await host.ScalarAsync<int>("SELECT scfd.ensure_capture_partitions(5)");
        var again = await host.ScalarAsync<int>("SELECT scfd.ensure_capture_partitions(5)");

        created.Should().Be(2, "001 already made the current month and three ahead");
        again.Should().Be(0);
        (await host.ScalarAsync<long>("SELECT count(*) FROM pg_inherits WHERE inhparent = 'scfd.captures'::regclass")).Should().Be(7);
    }

    [Fact]
    public async Task Captures_ShouldLandInTheMonthsPartition_WhenTheMonthExists()
    {
        await using var host = await ModuleHost.StartAsync();

        var partition = await host.ScalarAsync<string>(
            """
            WITH publisher AS (INSERT INTO scfd.content_publishers (id, key, name, description, created_at, updated_at, is_registered, logo_file_id)
                               VALUES (gen_random_uuid(), 'mstar_uz', 'mstar.uz', 'The mstar.uz site.', now(), now(), true, gen_random_uuid()) RETURNING id),
                 source AS (INSERT INTO scfd.post_sources (id, state_since, created_at, post_publisher_id,
                     robots_policy_type, retention_class, capability_policy, status, model_processing_mode_type, is_declared, key, name, platform_instance_type, url, read_method)
                            VALUES (gen_random_uuid(), now(), now(), (SELECT id FROM publisher),
                     'obey', 'standard', jsonb_build_object(), 'active', 'off', true, 'mstar_uz_website', 'mstar.uz', 'other', 'https://mstar.uz/', 'sitemap') RETURNING id),
                 capture AS (INSERT INTO scfd.captures (id, post_source_id, captured_at, request_url, final_url, raw_hash, content_hash, retention_class)
                             SELECT gen_random_uuid(), id, now(), 'https://mstar.uz/e/1', 'https://mstar.uz/e/1',
                                    sha256('raw'), sha256('content'), 'standard' FROM source RETURNING tableoid)
            SELECT tableoid::regclass::text FROM capture
            """);

        partition.Should().MatchRegex("^scfd\\.captures_y\\d{4}m\\d{2}$");
    }
}
