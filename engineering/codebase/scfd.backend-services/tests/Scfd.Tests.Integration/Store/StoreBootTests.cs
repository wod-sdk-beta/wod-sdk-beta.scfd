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

        first.Should().Equal(ScfdTestMigrations.Names);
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
        var registered = (await broker.Declarer().DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web("enums.example") with { ContentPublisherKey = await broker.Declarer().PublisherKeyAsync("enums.example") },
        })).ValueOrThrow();
        // A multi-word enum label is written to the row directly.
        var dataSource = host.Services.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey);
        await using (var update = dataSource.CreateCommand($"UPDATE scfd.content_sources SET platform_instance_type = 'you_tube' WHERE id = '{registered.Id}'"))
            await update.ExecuteNonQueryAsync();
        var read = (await broker.GetContentSourceAsync(registered.Id)).ValueOrThrow();
        (read.PlatformInstanceType, read.ReadMethod, read.Status).Should().Be((PlatformInstanceType.YouTube, ContentSourceReadMethod.Page, ContentSourceStatus.Active));

        await using var command = dataSource.CreateCommand("SELECT c.platform_instance_type, s.status, c.read_method::text FROM scfd.content_source_settings s JOIN scfd.content_sources c ON c.id = s.content_source_id WHERE c.platform_instance_type = $1");
        command.Parameters.Add(new NpgsqlParameter<PlatformInstanceType> { TypedValue = PlatformInstanceType.YouTube });
        await using var reader = await command.ExecuteReaderAsync();
        (await reader.ReadAsync()).Should().BeTrue();
        reader.GetFieldValue<PlatformInstanceType>(0).Should().Be(PlatformInstanceType.YouTube);
        reader.GetFieldValue<ContentSourceStatus>(1).Should().Be(ContentSourceStatus.Active);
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
        (await host.ScalarAsync<string[]>(ScfdTestMigrations.TableNamesSql)).Should().BeEquivalentTo(ScfdTestMigrations.Tables);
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
                 content_source AS (INSERT INTO scfd.content_sources (id, key, name, content_publisher_id, content_publisher_key,
                     platform_instance_type, url, read_method, is_registered, created_at, updated_at)
                            VALUES (gen_random_uuid(), 'mstar_uz_website', 'mstar.uz', (SELECT id FROM publisher), 'mstar_uz',
                     'other', 'https://mstar.uz/', 'sitemap', true, now(), now()) RETURNING id),
                 source AS (INSERT INTO scfd.content_source_settings (id, content_source_id, state_since, created_at, updated_at,
                     robots_policy_type, retention_class, capability_policy, status, model_processing_mode_type)
                            VALUES (uuidv7(), (SELECT id FROM content_source), now(), now(), now(),
                     'obey', 'standard', jsonb_build_object(), 'active', 'off') RETURNING content_source_id AS id),
                 capture AS (INSERT INTO scfd.captures (id, content_source_id, captured_at, request_url, final_url, raw_hash, content_hash, retention_class)
                             SELECT gen_random_uuid(), id, now(), 'https://mstar.uz/e/1', 'https://mstar.uz/e/1',
                                    sha256('raw'), sha256('content'), 'standard' FROM source RETURNING tableoid)
            SELECT tableoid::regclass::text FROM capture
            """);

        partition.Should().MatchRegex("^scfd\\.captures_y\\d{4}m\\d{2}$");
    }
}
