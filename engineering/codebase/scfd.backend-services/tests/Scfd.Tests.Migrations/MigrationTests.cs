using System.Data.Common;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Data.Migrations.Bespoke;
using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Store;
using WoD.Sdk.Beta.Be.Testing.Data.Migrations.Lint;

namespace Scfd.Tests.Migrations;

/// <summary>The set as a whole: a fresh apply, what it seeds and the rules the next file follows.</summary>
public sealed class MigrationTests(MigrationTests.AppliedDatabase fresh) : IClassFixture<MigrationTests.AppliedDatabase>
{
    /// <summary>The last file that builds the store; the lint asks every later one to only add.</summary>
    private const int Baseline = 19;

    private const string Set = ScfdModuleConstants.MigrationSetName;

    private static IReadOnlyList<string> Names => ScfdTestMigrations.Names;

    [Fact]
    public async Task ApplyPending_ShouldCreateTheSchemaOnceOnly_WhenTheDatabaseIsFresh()
    {
        fresh.Applied.Should().Equal(Names);
        (await fresh.ScalarAsync<string[]>(ScfdTestMigrations.TableNamesSql)).Should().BeEquivalentTo(ScfdTestMigrations.Tables);
        (await fresh.ScalarAsync<long>("SELECT count(*) FROM scfd_migration_history WHERE applied_by = 'test'")).Should().Be(Names.Count);
        (await fresh.Runner.ApplyPendingAsync("test", CancellationToken.None)).ValueOrThrow().Should().BeEmpty();
    }

    [Fact]
    public async Task MigrateScfdOnStartup_ShouldApplyEveryVersion_WhenTheDatabaseIsFresh()
    {
        await using var database = (await PostgresServer.SharedAsync()).NewDatabase("startup");
        await using var services = Services(database);

        (await services.MigrateScfdOnStartupAsync("boot")).Should().Equal(Names);

        var status = (await Runner(services).GetStatusAsync(CancellationToken.None)).ValueOrThrow();
        status.Applied.Select(migration => migration.Ordinal).Should().Equal(Names.Select(name => int.Parse(name[..3])));
        status.Pending.Should().BeEmpty();
        status.Drifted.Should().BeEmpty();
    }

    [Fact]
    public async Task ApplyPending_ShouldAcceptTheStore_WhenAnotherHostBuildsItMeanwhile()
    {
        await using var database = await (await PostgresServer.SharedAsync()).CreateDatabaseAsync("two_hosts", "UTF8");
        await using var first = Services(database);
        await using var second = Services(database);
        // The first host's files commit just as the second one opens its connection to look for tables.
        var connections = new CallbackConnectionFactory(second.GetRequiredKeyedService<IDbConnectionFactory>(ScfdModuleConstants.ServiceKey),
            async () => (await Runner(first).ApplyPendingAsync("first", CancellationToken.None)).ValueOrThrow().Should().Equal(Names));

        var applied = await new StoreMigrationRunnerService(Runner(second), connections).ApplyPendingAsync("second", CancellationToken.None);

        applied.ValueOrThrow().Should().BeEmpty("the store is this release's own, and it stands at its level");
    }

    [Fact]
    public async Task MigrationConnection_ShouldOutlastTheHostsCommandTimeout()
    {
        string server = (await PostgresServer.SharedAsync()).ConnectionString;
        await using var host = Services(new NpgsqlConnectionStringBuilder(server) { CommandTimeout = 1 }.ConnectionString);

        await using var own = host.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey).CreateCommand(
            // Far past the limit: a busy machine may read an answer that comes soon after it.
            "SELECT pg_sleep(30)");
        await FluentActions.Awaiting(() => own.ExecuteNonQueryAsync()).Should().ThrowAsync<NpgsqlException>("the host's own statements keep their limit");

        await using var connection = await host.GetRequiredKeyedService<IDbConnectionFactory>(ScfdModuleConstants.ServiceKey).CreateOpenAsync();
        await using var migration = connection.CreateCommand();
        migration.CommandText = "SELECT pg_sleep(1.5)";
        await migration.ExecuteNonQueryAsync();
    }

    [Fact]
    public async Task ApplyPending_ShouldSeedTheReferenceRows_WhenTheDatabaseIsFresh()
    {
        // A raw body is kept 60 days unless its class says less.
        (await fresh.ScalarAsync<string>("SELECT string_agg(key || ' ' || raw_ttl::text, ',' ORDER BY key) FROM scfd.retention_policies"))
            .Should().Be("intake 60 days,meta 30 days,standard 60 days,telegram 60 days,x 60 days,youtube 00:00:00");
        (await fresh.ScalarAsync<string>("SELECT string_agg(key, ',' ORDER BY key) FROM scfd.check_policies")).Should().Be("none,web-direct");
        // Nothing is collected until a host sets the cutoff by its own clock.
        (await fresh.ScalarAsync<string>("SELECT concat_ws('|', post_presets, collect_after IS NULL) FROM scfd.source_image_policy"))
            .Should().Be("{s1,s2,s3,s4,s5}|t");
        (await fresh.ScalarAsync<string>("""
            SELECT concat_ws('|', count(*), count(*) FILTER (WHERE tier = 1 AND is_active),
                count(*) FILTER (WHERE key IN ('events', 'genres', 'sensitive-topics')),
                max(label) FILTER (WHERE key = 'style-fashion/womens-fashion'))
            FROM scfd.taxonomy_nodes
            """)).Should().Be("657|34|0|Women's Fashion");
        (await fresh.ScalarAsync<string>("""
            SELECT string_agg(concat_ws(' ', language, nodes, womens), ',' ORDER BY language)
            FROM (SELECT language, count(*) AS nodes, max(label) FILTER (WHERE node_key = 'style-fashion/womens-fashion') AS womens
                  FROM scfd.taxonomy_node_labels GROUP BY language) l
            """)).Should().Be("ru 657 Женская мода,uz 657 Ayollar modasi", "a label in each language stands beside every node");
        (await fresh.ScalarAsync<int>("SELECT array_length(show_trgm('привет'), 1)")).Should().BePositive("trigrams read Cyrillic");
    }

    [Fact]
    public async Task EnsureCapturePartitions_ShouldBuildTheMonthsFromTheGivenTime_WhenOnlyTheDefaultStands()
    {
        const string Partitions = """
            SELECT string_agg(c.relname, ',' ORDER BY c.relname) FROM pg_inherits i JOIN pg_class c ON c.oid = i.inhrelid
            WHERE i.inhparent = 'scfd.captures'::regclass
            """;
        // Half an hour before the new year in UTC: December, January and February are asked for.
        const string Ensure = "SELECT scfd.ensure_capture_partitions(2, '2026-12-31T23:30:00Z')";
        static string Capture(string at) => $"""
            INSERT INTO scfd.captures (id, captured_at, content_source_id, request_url, final_url, raw_hash, content_hash, retention_class)
            VALUES (gen_random_uuid(), '{at}', gen_random_uuid(), 'u', 'u', sha256('a'), sha256('a'), 'standard') RETURNING tableoid::regclass::text
            """;
        await using var connection = await fresh.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        async Task<T> ScalarAsync<T>(string sql) => (T)(await connection.ScalarAsync(null, sql, CancellationToken.None))!;

        (await ScalarAsync<string>("SELECT partstrat::text FROM pg_partitioned_table WHERE partrelid = 'scfd.captures'::regclass")).Should().Be("r");
        (await ScalarAsync<string>(Partitions)).Should().Be("captures_default");
        (await ScalarAsync<string>(Capture("2027-02-10T00:00:00Z"))).Should().Be("scfd.captures_default");
        // A month's bounds are UTC's, whatever zone the session is in.
        await connection.ExecuteAsync(null, "SET LOCAL timezone = 'Asia/Tashkent'", CancellationToken.None);

        (await ScalarAsync<int>(Ensure)).Should().Be(2, "February already sits in the default, so it gets no partition of its own");
        (await ScalarAsync<string>(Partitions)).Should().Be("captures_default,captures_y2026m12,captures_y2027m01");
        (await ScalarAsync<int>(Ensure)).Should().Be(0);
        (await ScalarAsync<string>(Capture("2027-01-31T23:59:59Z"))).Should().Be("scfd.captures_y2027m01");
    }

    [Fact]
    public void Migrations_ShouldBeNumberedFoldersEachWithARollback_WhenTheSetIsRead()
    {
        var folders = typeof(ScfdModuleAssembly).Assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith("Migrations/", StringComparison.Ordinal))
            .Select(name => name.Split('/'))
            .ToLookup(parts => parts[1], parts => parts[2]);
        var labels = folders.Select(folder => folder.Key).Order(StringComparer.Ordinal).ToList();

        labels.Should().Equal(Names, "the shared list names every file, so a new one reaches each suite");
        labels.Should().OnlyContain(label => Regex.IsMatch(label, "^[0-9]{3}-[a-z0-9]+(-[a-z0-9]+)*$"));
        labels.Select(label => label[..3]).Should().OnlyHaveUniqueItems("a number is taken once");
        folders.Should().AllSatisfy(folder => folder.Should().BeEquivalentTo("Apply.sql", "Rollback.sql"));
    }

    [Fact]
    public async Task ObjectNames_ShouldStartWithTheirKindAndTable_WhenTheSetIsApplied()
    {
        var wrong = await fresh.ScalarAsync<string[]>("""
            WITH named AS (
                SELECT t.relname AS table_name, c.conname AS name,
                    CASE c.contype WHEN 'p' THEN 'pk_' WHEN 'f' THEN 'fk_' WHEN 'c' THEN 'ck_' WHEN 'u' THEN 'ux_' END AS prefix
                FROM pg_constraint c JOIN pg_class t ON t.oid = c.conrelid
                WHERE t.relnamespace = 'scfd'::regnamespace AND NOT t.relispartition AND c.contype <> 'n'
                UNION ALL
                SELECT t.relname, i.relname, CASE WHEN x.indisprimary THEN 'pk_' WHEN x.indisunique THEN 'ux_' ELSE 'ix_' END
                FROM pg_index x JOIN pg_class i ON i.oid = x.indexrelid JOIN pg_class t ON t.oid = x.indrelid
                WHERE t.relnamespace = 'scfd'::regnamespace AND NOT t.relispartition
                UNION ALL
                SELECT t.relname, g.tgname, 'trg_' FROM pg_trigger g JOIN pg_class t ON t.oid = g.tgrelid
                WHERE t.relnamespace = 'scfd'::regnamespace AND NOT t.relispartition AND NOT g.tgisinternal
            )
            SELECT ARRAY(SELECT table_name || '.' || name FROM named
                WHERE prefix IS NULL OR NOT starts_with(name, prefix || table_name) ORDER BY 1)
            """);

        wrong.Should().BeEmpty("a name says its kind and its table, and none is left to Postgres");
    }

    [Fact]
    public async Task Lint_ShouldFindNothing_WhenItReadsTheWholeSet()
    {
        // The set makes its own schema while its journal stays in public, so the lint is told which schema is the set's.
        var collection = new ServiceCollection().AddLogging();
        collection.AddScfd();
        collection.Configure<MigrationOptions>(Set, options => options.SchemaName = "scfd");
        await using var services = collection.BuildServiceProvider();

        var findings = await MigrationLint.CheckAsync(services, lint => lint.ExpandOnlyAfter(Set, Baseline));

        findings.Should().BeEmpty(string.Join('\n', findings));
    }

    /// <summary>Runs a callback before it opens the first connection.</summary>
    private sealed class CallbackConnectionFactory(IDbConnectionFactory inner, Func<Task> onFirstOpen) : IDbConnectionFactory
    {
        private Func<Task>? _onFirstOpen = onFirstOpen;

        public DbConnection Create() => inner.Create();

        public async ValueTask<DbConnection> CreateOpenAsync(CancellationToken cancellationToken = default)
        {
            if (Interlocked.Exchange(ref _onFirstOpen, null) is { } callback)
                await callback();

            return await inner.CreateOpenAsync(cancellationToken);
        }
    }

    private static ServiceProvider Services(string database)
    {
        var collection = new ServiceCollection().AddLogging();
        collection.AddScfd().Configure(options => options.ConnectionString = database);
        collection.AddFakeFiles();

        return collection.BuildServiceProvider();
    }

    private static IMigrationRunnerService Runner(IServiceProvider services) =>
        services.GetRequiredService<IMigrationSetRegistry>().GetRunner(Set);

    /// <summary>Holds a database the set was applied to as the migrate step does it, with no host start.</summary>
    public sealed class AppliedDatabase : IAsyncLifetime
    {
        private TestDatabase _database = null!;
        private ServiceProvider _services = null!;

        /// <summary>Gets the labels the first apply answered with.</summary>
        public IReadOnlyList<string> Applied { get; private set; } = [];

        /// <summary>Gets the set's runner over this database.</summary>
        public IMigrationRunnerService Runner => MigrationTests.Runner(_services);

        public async Task InitializeAsync()
        {
            _database = (await PostgresServer.SharedAsync()).NewDatabase("fresh");
            _services = Services(_database);
            await _services.GetRequiredKeyedService<IMigrationDialect>(Set).EnsureDatabaseExistsAsync(_database);
            Applied = (await Runner.ApplyPendingAsync("test", CancellationToken.None)).ValueOrThrow();
        }

        public async Task DisposeAsync()
        {
            await _services.DisposeAsync();
            await _database.DisposeAsync();
        }

        /// <summary>Opens a connection to the database.</summary>
        public async Task<NpgsqlConnection> OpenAsync()
        {
            var connection = new NpgsqlConnection(_database);
            await connection.OpenAsync();

            return connection;
        }

        /// <summary>Reads the first value a statement answers with.</summary>
        public async Task<T> ScalarAsync<T>(string sql)
        {
            await using var connection = await OpenAsync();

            return (T)(await connection.ScalarAsync(null, sql, CancellationToken.None))!;
        }
    }
}
