using System.Security.Cryptography;
using AwesomeAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Scfd.Api.Sources;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Data.Migrations.Bespoke;
using WoD.Sdk.Beta.Be.Files.Store;
using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Files.Uploads;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.ContentPublishers;

namespace ScfdSources.Tests.E2E;

/// <summary>Exercises the offline preparation verb between two ordinary SDK migration runs.</summary>
public sealed class PublisherUpgradeTests
{
    private const string Old037 = "94868a8ecf2a667f7cb121c7137779be85b8543942b48ff1be826e7ce44a7f8c";
    private const string Current037 = "adabf1104b29fcb33593acae7c304a45944379dcdf6b03acc1f9f646e3fd86fa";
    private const string Journal = "SELECT array_agg(checksum::text ORDER BY ordinal) FROM public.scfd_migration_history";
    private const string PreparedLogos = "SELECT array_agg(logo_file_id ORDER BY name) FROM scfd.post_publishers";
    private static readonly string[] Keys = ["afisha", "birbir_uz", "hata_uz", "joymee_uz", "olx_uz"];

    [Fact]
    public async Task PrepareUpgrade_ShouldRefuseInvalidArgumentsWrongDatabaseAndMissingRepairConsent_BeforeWriting()
    {
        await using var host = await LegacyHostAsync(oldComment: true);
        var before = await SyncGateHost.ScalarAsync<string[]>(host, Journal);
        var database = DatabaseName(host);

        (await RunAsync(host, "prepare-upgrade")).Exit.Should().Be(2);
        (await RunAsync(host, "prepare-upgrade", "--confirm", database, "--repair")).Exit.Should().Be(2);
        var wrong = await RunAsync(host, "prepare-upgrade", "--confirm", database + "_other", "--repair-037");
        wrong.Exit.Should().Be(1);
        wrong.Error.Should().Contain("--confirm");
        var missing = await RunAsync(host, "prepare-upgrade", "--confirm", database);
        missing.Exit.Should().Be(1);
        missing.Error.Should().Contain("--repair-037");

        (await SyncGateHost.ScalarAsync<string[]>(host, Journal)).Should().Equal(before);
        (await SyncGateHost.ScalarAsync<long>(host, "SELECT count(*) FROM scfd.source_groups")).Should().Be(Keys.Length);
        (await FilesAsync(host)).Should().BeEmpty();
    }

    [Theory]
    [InlineData(37)]
    [InlineData(38)]
    public async Task PrepareUpgrade_ShouldRejectUnknownDrift_EvenWithRepairConsent(int changedOrdinal)
    {
        await using var host = await LegacyHostAsync(oldComment: true, changedOrdinal: changedOrdinal);
        var before = await SyncGateHost.ScalarAsync<string[]>(host, Journal);

        var result = await RunAsync(host, "prepare-upgrade", "--confirm", DatabaseName(host), "--repair-037");

        result.Exit.Should().Be(1);
        result.Error.Should().Contain("checksum drift");
        (await SyncGateHost.ScalarAsync<string[]>(host, Journal)).Should().Equal(before);
        (await FilesAsync(host)).Should().BeEmpty();
    }

    [Fact]
    public async Task PrepareUpgrade_ShouldRefuseAnotherPreparation_BeforeRepairing037()
    {
        await using var host = await LegacyHostAsync(oldComment: true);
        var before = await SyncGateHost.ScalarAsync<string[]>(host, Journal);
        await using var other = new NpgsqlConnection(host.Configuration["DatabaseSettings:ConnectionString"]);
        await other.OpenAsync();
        await using var transaction = await other.BeginTransactionAsync();
        await using var command = new NpgsqlCommand(
            "SELECT pg_try_advisory_xact_lock(hashtext('scfd.sources'), hashtext('prepare-upgrade'))", other, transaction);
        (await command.ExecuteScalarAsync()).Should().Be(true);

        var blocked = await RunAsync(host, "prepare-upgrade", "--confirm", DatabaseName(host), "--repair-037");

        blocked.Exit.Should().Be(1);
        blocked.Error.Should().Contain("holds the lock");
        (await SyncGateHost.ScalarAsync<string[]>(host, Journal)).Should().Equal(before);
        (await FilesAsync(host)).Should().BeEmpty();
    }

    [Theory]
    [InlineData("Unmapped publisher", "No unique shipped logo was found for publisher unmapped_publisher")]
    [InlineData("OLX UZ", "Multiple publishers claim the logo for olx_uz")]
    public async Task PrepareUpgrade_ShouldStopAt084BeforeUploading_WhenALogoCannotBeResolved(string name, string reason)
    {
        await using var host = await LegacyHostAsync();
        var extra = await SyncGateHost.ScalarAsync<Guid>(host, """
            INSERT INTO scfd.source_groups (id, container_id, name, description, created_at)
            SELECT gen_random_uuid(), id, @name, @name, now() FROM scfd.containers RETURNING id
            """, ("name", name));

        var failed = await RunAsync(host, "prepare-upgrade", "--confirm", DatabaseName(host));

        failed.Exit.Should().Be(1);
        failed.Error.Should().Contain(reason);
        (await SyncGateHost.ScalarAsync<string[]>(host, Journal)).Should().HaveCount(84);
        (await SyncGateHost.ScalarAsync<Guid[]>(host, "SELECT array_agg(id) FROM scfd.post_publishers WHERE logo_file_id IS NULL"))
            .Should().HaveCount(Keys.Length + 1).And.Contain(extra);
        (await FilesAsync(host)).Should().BeEmpty();
    }

    [Fact]
    public async Task PrepareUpgrade_ShouldRepairOnly037_PreservePublisherIdsAndStopBefore085()
    {
        await using var host = await LegacyHostAsync(oldComment: true);
        var database = DatabaseName(host);
        var publishers = await SyncGateHost.ScalarAsync<Guid[]>(host, "SELECT array_agg(id ORDER BY name) FROM scfd.source_groups");
        var expected = await SyncGateHost.ScalarAsync<string[]>(host, Journal);
        expected[36].Should().Be(Old037);
        expected[36] = Current037;

        var result = await RunAsync(host, "prepare-upgrade", "--confirm", database, "--repair-037");

        result.Exit.Should().Be(0, result.Error);
        var prepared = await SyncGateHost.ScalarAsync<string[]>(host, Journal);
        prepared.Should().HaveCount(84);
        prepared.Take(39).Should().Equal(expected);
        var logos = await SyncGateHost.ScalarAsync<Guid[]>(host, PreparedLogos);
        logos.Should().HaveCount(Keys.Length).And.OnlyHaveUniqueItems();
        var store = host.Services.GetRequiredService<IFileStoreBroker>();
        foreach (var (logo, key) in logos.Zip(Keys))
        {
            var file = (await store.GetAsync(new FileId(logo))).ValueOrThrow();
            file.Visibility.Should().Be(FileVisibility.Public);
            file.Sha256.Should().Be(Convert.ToHexStringLower(SHA256.HashData(ContentPublisherLogoResources.Load(key).Content.Span)));
        }

        var repeat = await RunAsync(host, "prepare-upgrade", "--confirm", database, "--repair-037");
        repeat.Exit.Should().Be(0, repeat.Error);
        (await SyncGateHost.ScalarAsync<string[]>(host, Journal)).Should().Equal(prepared);
        (await SyncGateHost.ScalarAsync<Guid[]>(host, PreparedLogos)).Should().Equal(logos);
        (await FilesAsync(host)).Should().HaveCount(Keys.Length);
        (await SyncGateHost.ScalarAsync<string[]>(host, """
            SELECT array_agg(ordinals::text) FROM public.scfd_migration_history_events WHERE verb = 'repair'
            """)).Should().Equal("037");

        (await host.Services.MigrateScfdOnStartupAsync()).Should().Equal(ScfdTestMigrations.Names.Skip(84));
        (await host.Services.MigrateScfdOnStartupAsync()).Should().BeEmpty();

        const string audit = "SELECT count(*) FROM public.scfd_migration_history_events";
        var events = await SyncGateHost.ScalarAsync<long>(host, audit);
        var current = await SyncGateHost.ScalarAsync<string[]>(host, Journal);
        var after = await RunAsync(host, "prepare-upgrade", "--confirm", database, "--repair-037");
        after.Exit.Should().Be(0, after.Error);
        (await SyncGateHost.ScalarAsync<long>(host, audit)).Should().Be(events);
        (await SyncGateHost.ScalarAsync<string[]>(host, Journal)).Should().Equal(current);
        (await FilesAsync(host)).Should().HaveCount(Keys.Length);
        (await SyncGateHost.ScalarAsync<Guid[]>(host, "SELECT array_agg(id ORDER BY name) FROM scfd.content_publishers"))
            .Should().Equal(publishers);
        (await SyncGateHost.ScalarAsync<string[]>(host, "SELECT array_agg(key::text ORDER BY name) FROM scfd.content_publishers"))
            .Should().Equal(Keys);
        (await SyncGateHost.ScalarAsync<Guid[]>(host, "SELECT array_agg(logo_file_id ORDER BY name) FROM scfd.content_publishers"))
            .Should().Equal(logos);
    }

    [Fact]
    public async Task PrepareUpgrade_ShouldResumeAt084_AfterFilesDeclinesTheSecondUpload()
    {
        await using var host = await LegacyHostAsync(configure: services => services.AddSingleton<IFileUploadsBroker>(
            provider => new FailSecondUpload(provider.GetRequiredService<InMemoryFiles>().Uploads)));
        var database = DatabaseName(host);

        var failed = await RunAsync(host, "prepare-upgrade", "--confirm", database);

        failed.Exit.Should().Be(1);
        failed.Error.Should().Contain("Files");
        (await SyncGateHost.ScalarAsync<string[]>(host, Journal)).Should().HaveCount(84);
        (await SyncGateHost.ScalarAsync<long>(host, "SELECT count(logo_file_id) FROM scfd.post_publishers")).Should().Be(0);
        var first = (await FilesAsync(host)).Should().ContainSingle().Which;

        var resumed = await RunAsync(host, "prepare-upgrade", "--confirm", database);
        resumed.Exit.Should().Be(0, resumed.Error);
        var logos = await SyncGateHost.ScalarAsync<Guid[]>(host, PreparedLogos);
        logos.Should().HaveCount(Keys.Length).And.Contain(first.Id.Value);
        (await FilesAsync(host)).Should().HaveCount(Keys.Length);

        var files = host.Services.GetRequiredService<IFileStoreBroker>();
        (await files.DeleteAsync(first.Id)).ValueOrThrow();
        var missing = await RunAsync(host, "prepare-upgrade", "--confirm", database);
        missing.Exit.Should().Be(1);
        missing.Error.Should().Contain("Files");
        (await SyncGateHost.ScalarAsync<Guid[]>(host, PreparedLogos)).Should().Equal(logos);
        (await SyncGateHost.ScalarAsync<string[]>(host, Journal)).Should().HaveCount(84);
    }

    private static async Task<WebApplication> LegacyHostAsync(bool oldComment = false, int changedOrdinal = 0,
        Action<IServiceCollection>? configure = null)
    {
        var database = (await PostgresServer.SharedAsync()).NewDatabase("publisher_upgrade");
        var settings = new Dictionary<string, string?> { ["DB_CONNECTION"] = database };
        await using var former = await SyncGateHost.BuildAsync(new FakeContentPackageSync(), database, "internal", settings,
            services => services.AddKeyedSingleton<IMigrationBroker>(ScfdModuleConstants.MigrationSetName,
                new Through039Broker(oldComment, changedOrdinal)));
        // The migrations alone: today's start also reads and writes what later ones add.
        await former.Services.GetRequiredKeyedService<IMigrationDialect>(ScfdModuleConstants.MigrationSetName).EnsureDatabaseExistsAsync(database);
        (await former.Services.GetRequiredService<IMigrationSetRegistry>().GetRunner(ScfdModuleConstants.MigrationSetName)
            .ApplyPendingAsync("test", CancellationToken.None)).ValueOrThrow().Should().Equal(ScfdTestMigrations.Names.Take(39));
        (await SyncGateHost.ScalarAsync<long>(former, """
            WITH pool AS (
                INSERT INTO scfd.containers (id, kind, created_at) VALUES (gen_random_uuid(), 'pool', now()) RETURNING id
            ), publishers AS (
                INSERT INTO scfd.source_groups (id, container_id, name, description, created_at)
                SELECT gen_random_uuid(), pool.id, name, name, now() FROM pool
                CROSS JOIN unnest(ARRAY['Afisha','BirBir','HATA','Joymee','OLX']) AS groups(name)
                RETURNING id
            )
            SELECT count(*) FROM publishers
            """)).Should().Be(Keys.Length);

        return await SyncGateHost.BuildAsync(new FakeContentPackageSync(), database, "internal", settings, services =>
        {
            services.AddSingleton(_ => database);
            configure?.Invoke(services);
        });
    }

    private static string DatabaseName(WebApplication host) =>
        new NpgsqlConnectionStringBuilder(host.Configuration["DatabaseSettings:ConnectionString"]!).Database!;

    private static async Task<IReadOnlyList<FileModel>> FilesAsync(WebApplication host) =>
        (await host.Services.GetRequiredService<IFileStoreBroker>().ListAsync(new FileQuery())).ValueOrThrow().Items;

    private static async Task<(int Exit, string Error)> RunAsync(WebApplication host, params string[] arguments)
    {
        using var error = new StringWriter();
        var exit = await ContentSourcesVerb.RunAsync(host.Services, arguments, TextWriter.Null, error, CancellationToken.None);
        return (exit, error.ToString());
    }

    /// <summary>Recreates the old release in memory. Only the SDK writes the migration journal.</summary>
    private sealed class Through039Broker(bool oldComment, int changedOrdinal) : IMigrationBroker
    {
        public Result<IReadOnlyList<RawMigration>> Read()
        {
            var embedded = new EmbeddedResourceMigrationBroker(typeof(ScfdStoreStartupExtensions).Assembly);
            var scripts = embedded.Read().ValueOrThrow().OrderBy(script => script.Name, StringComparer.Ordinal).Take(39).ToArray();
            if (oldComment)
                scripts[36] = scripts[36] with
                {
                    ApplySql = scripts[36].ApplySql.Replace("replayed wod.event.v1", "replayed wow2.event.v1", StringComparison.Ordinal),
                };
            if (changedOrdinal > 0)
            {
                var script = scripts[changedOrdinal - 1];
                scripts[changedOrdinal - 1] = script with { ApplySql = script.ApplySql + "\n-- Unexpected change" };
            }

            return Result<IReadOnlyList<RawMigration>>.Ok(scripts);
        }
    }

    private sealed class FailSecondUpload(IFileUploadsBroker files) : IFileUploadsBroker
    {
        private int attempts;

        public Task<Result<FileModel>> UploadAsync(Stream content, UploadSpec spec, CancellationToken cancellationToken = default) =>
            ++attempts == 2
                ? Task.FromResult(Result<FileModel>.Fail(AppErrorFactory.Conflict("Second upload refused.")))
                : files.UploadAsync(content, spec, cancellationToken);
    }
}
