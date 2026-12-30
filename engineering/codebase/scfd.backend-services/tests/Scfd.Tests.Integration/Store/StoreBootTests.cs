using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using Scfd.Tests.Integration.ContentPackages;
using Scfd.Tests.Integration.Posts;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace Scfd.Tests.Integration.Store;

/// <summary>The store's boot: create, check, migrate, check — and the refusal of a database SCFD cannot use.</summary>
public sealed class StoreBootTests
{
    private const string PartitionsSql = """
        SELECT array_agg(relid::regclass::text ORDER BY relid::regclass::text) FROM pg_partition_tree('scfd.captures')
        WHERE relid::regclass::text LIKE 'scfd.captures\_y2031%'
        """;

    /// <summary>Holds the time on the clock of the partition tests: no month of it is near the database's own.</summary>
    private static readonly DateTimeOffset FarOff = new(2031, 5, 20, 9, 0, 0, TimeSpan.Zero);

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
    public async Task MigrateScfdOnStartup_ShouldTakeItsTimesFromScfdsClock_WhenItIsYearsFromTheDatabases()
    {
        await using var host = await ModuleHost.CreateAsync();
        host.Clock.SetUtcNow(FarOff);

        await host.Services.MigrateScfdOnStartupAsync("test");

        (await host.ScalarAsync<string[]>(PartitionsSql)).Should().Equal(
            "scfd.captures_y2031m05", "scfd.captures_y2031m06", "scfd.captures_y2031m07", "scfd.captures_y2031m08");
        (await host.ScalarAsync<DateTime>("SELECT collect_after FROM scfd.source_image_policy")).Should().Be(FarOff.UtcDateTime);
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
        await using var connectionString = await (await PostgresServer.SharedAsync()).CreateDatabaseAsync("ascii", "SQL_ASCII");
        await using var host = await ModuleHost.CreateAsync(connectionString);

        var boot = () => host.Services.MigrateScfdOnStartupAsync("test");

        (await boot.Should().ThrowAsync<InvalidOperationException>())
            .WithMessage("SCFD refuses to start on this database: the database encoding is SQL_ASCII, not UTF8*");
        (await host.ScalarAsync<bool>("SELECT to_regclass('public.harvest_tenants') IS NULL AND to_regnamespace('scfd') IS NULL")).Should().BeTrue();
    }

    [Fact]
    public async Task MigrateScfdOnStartup_ShouldNameTheSchema_WhenPgTrgmLiesOutsideTheSearchPath()
    {
        var server = await PostgresServer.SharedAsync();
        await using var database = server.NewDatabase("trgm");
        var name = new NpgsqlConnectionStringBuilder(database).Database;
        await ExecuteAsync(server.ConnectionString, $"CREATE DATABASE \"{name}\"");
        await ExecuteAsync(database, "CREATE SCHEMA extensions; CREATE EXTENSION pg_trgm SCHEMA extensions");
        await using var host = await ModuleHost.CreateAsync(database);

        var boot = () => host.Services.MigrateScfdOnStartupAsync("test");

        (await boot.Should().ThrowAsync<InvalidOperationException>())
            .WithMessage("SCFD refuses to start on this database: pg_trgm is installed in schema extensions*search_path*");
        (await host.ScalarAsync<bool>("SELECT to_regnamespace('scfd') IS NULL")).Should().BeTrue("nothing is applied");

        // What the message asks for is enough; a session takes a database's search_path when it starts.
        await ExecuteAsync(database, $"ALTER DATABASE \"{name}\" SET search_path = public, extensions");
        await using (var pooled = new NpgsqlConnection(database))
            NpgsqlConnection.ClearPool(pooled);
        await using var repaired = await ModuleHost.CreateAsync(database);
        await repaired.Services.MigrateScfdOnStartupAsync("test");
        await repaired.Services.VerifyScfdStoreAsync();
    }

    [Fact]
    public async Task EnsureCapturePartitions_ShouldAddOnlyTheMissingMonths_WhenAskedFurtherAhead()
    {
        await using var host = await StartFarOffAsync();
        const string count = "SELECT count(*) FROM pg_inherits WHERE inhparent = 'scfd.captures'::regclass";
        long before = await host.ScalarAsync<long>(count);

        string further = $"SELECT scfd.ensure_capture_partitions(5, '{FarOff:yyyy-MM-dd HH:mm:ss}Z')";

        var created = await host.ScalarAsync<int>(further);
        var again = await host.ScalarAsync<int>(further);

        created.Should().Be(2, "startup already made the month of its clock and three ahead");
        again.Should().Be(0);
        (await host.ScalarAsync<long>(count)).Should().Be(before + 2);
    }

    [Fact]
    public async Task Startup_ShouldCreateNextMonthsPartition_WhenTheStoreIsCurrent()
    {
        await using var host = await StartFarOffAsync();
        var partitions = await host.ScalarAsync<string[]>(PartitionsSql);
        await ExecuteAsync(host, $"DROP TABLE {partitions[^1]}");

        (await host.Services.MigrateScfdOnStartupAsync("test")).Should().BeEmpty("no migration is pending");

        (await host.ScalarAsync<string[]>(PartitionsSql)).Should().Equal(partitions);
    }

    [Fact]
    public async Task Startup_ShouldWarnOnceAndGoOn_WhenTheDefaultPartitionHoldsAMonth()
    {
        await using var host = await StartFarOffAsync();
        using var recorder = new SyncEventRecorder();
        host.Services.GetRequiredService<ILoggerFactory>().AddProvider(recorder);
        var partitions = await host.ScalarAsync<string[]>(PartitionsSql);
        string covered = partitions[^2], last = partitions[^1];
        await ExecuteAsync(host, $"DROP TABLE {covered}, {last}");
        // Replica mode skips the foreign keys of a capture; the month is the one before the last partition's.
        await ExecuteAsync(host, """
            SET session_replication_role = replica;
            INSERT INTO scfd.captures (id, content_source_id, captured_at, request_url, final_url, raw_hash, content_hash, retention_class)
            VALUES (gen_random_uuid(), gen_random_uuid(), timestamptz '2031-07-02 00:00Z',
                'https://mstar.uz/e/1', 'https://mstar.uz/e/1', sha256('raw'), sha256('content'), 'standard');
            RESET session_replication_role
            """);

        await host.Services.MigrateScfdOnStartupAsync("test");
        await host.Services.MigrateScfdOnStartupAsync("test");

        (await host.ScalarAsync<string[]>(PartitionsSql)).Should().Equal(partitions.Where(partition => partition != covered));
        (await host.ScalarAsync<string>("SELECT tableoid::regclass::text FROM scfd.captures")).Should().Be("scfd.captures_default");
        recorder.Events.Where(item => item.Level >= LogLevel.Warning).Should().ContainSingle()
            .Which.Message.Should().Contain($"captures_default already holds captures of {covered[^7..].Replace('m', '-')}");
    }

    [Fact]
    public async Task EnsureCapturePartitions_ShouldLeaveTheWorkToTheOtherHost_WhenTwoCallAtOnce()
    {
        await using var host = await StartFarOffAsync();
        var partitions = await host.ScalarAsync<string[]>(PartitionsSql);
        await ExecuteAsync(host, $"DROP TABLE {partitions[^1]}");
        await using var connection = new NpgsqlConnection(host.ConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using var first = new NpgsqlCommand("SELECT scfd.ensure_capture_partitions(3, @now)", connection, transaction);
        first.Parameters.AddWithValue("now", FarOff);
        (await first.ExecuteScalarAsync()).Should().Be(1);

        var (created, warnings) = await EnsureAsync(host);

        created.Should().Be(0);
        warnings.Should().BeEmpty("the second caller leaves the work alone; it does not wait for captures and give up");
        await transaction.CommitAsync();
        (await host.ScalarAsync<string[]>(PartitionsSql)).Should().Equal(partitions);
    }

    [Fact]
    public async Task EnsureCapturePartitions_ShouldStopAtTheFirstMonth_WhenCapturesStaysInUse()
    {
        await using var host = await StartFarOffAsync();
        var partitions = await host.ScalarAsync<string[]>(PartitionsSql);
        await ExecuteAsync(host, $"DROP TABLE {partitions[^2]}, {partitions[^1]}");
        await using var connection = new NpgsqlConnection(host.ConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using (var hold = new NpgsqlCommand("LOCK TABLE scfd.captures IN ACCESS EXCLUSIVE MODE", connection, transaction))
            await hold.ExecuteNonQueryAsync();

        var (created, warnings) = await EnsureAsync(host);

        created.Should().Be(0);
        warnings.Should().ContainSingle("a try for each month left would hold the writers back once more")
            .Which.Should().Contain($"the partitions from {partitions[^2][^7..].Replace('m', '-')} on wait for the next call");
        await transaction.RollbackAsync();
        (await EnsureAsync(host)).Created.Should().Be(2);
        (await host.ScalarAsync<string[]>(PartitionsSql)).Should().Equal(partitions);
    }

    [Fact]
    public async Task Startup_ShouldLeaveAFailedUpkeepToTheDailyOne_UnlessThisMonthHasNoPartition()
    {
        await using var host = await StartFarOffAsync();
        using var recorder = new SyncEventRecorder();
        host.Services.GetRequiredService<ILoggerFactory>().AddProvider(recorder);
        var partitions = await host.ScalarAsync<string[]>(PartitionsSql);
        await ExecuteAsync(host, """
            CREATE OR REPLACE FUNCTION scfd.ensure_capture_partitions(months_ahead integer, at_time timestamptz) RETURNS integer
            LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'the upkeep is broken'; END $$
            """);

        await host.Services.MigrateScfdOnStartupAsync("test");

        recorder.Events.Where(item => item.Level >= LogLevel.Warning).Should().ContainSingle()
            .Which.Message.Should().Contain("the daily upkeep tries again");
        await ExecuteAsync(host, $"DROP TABLE {partitions[0]}");
        var boot = () => host.Services.MigrateScfdOnStartupAsync("test");

        (await boot.Should().ThrowAsync<PostgresException>("this month's captures would go to the default partition"))
            .WithMessage("*the upkeep is broken*");
    }

    [Fact]
    public async Task Startup_ShouldRefuseUntilThisMonthHasAPartition_WhenCapturesStaysInUse()
    {
        await using var host = await StartFarOffAsync();
        var partitions = await host.ScalarAsync<string[]>(PartitionsSql);
        await ExecuteAsync(host, $"DROP TABLE {partitions[0]}");
        await using var connection = new NpgsqlConnection(host.ConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using (var read = new NpgsqlCommand("SELECT count(*) FROM scfd.captures", connection, transaction))
            await read.ExecuteScalarAsync();
        var boot = () => host.Services.MigrateScfdOnStartupAsync("test");

        (await boot.Should().ThrowAsync<InvalidOperationException>("the upkeep gave up without an error"))
            .WithMessage("*scfd.captures has no partition for this month*");
        await transaction.RollbackAsync();
        await boot.Should().NotThrowAsync();

        (await host.ScalarAsync<string[]>(PartitionsSql)).Should().Equal(partitions);
    }

    [Fact]
    public async Task Startup_ShouldWaitForTheOtherHost_WhenThatOneIsCreatingThisMonth()
    {
        await using var host = await StartFarOffAsync();
        var partitions = await host.ScalarAsync<string[]>(PartitionsSql);
        await ExecuteAsync(host, $"DROP TABLE {partitions[0]}");
        await using var connection = new NpgsqlConnection(host.ConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using (var other = new NpgsqlCommand("SELECT scfd.ensure_capture_partitions(3, @now)", connection, transaction))
        {
            other.Parameters.AddWithValue("now", FarOff);
            (await other.ExecuteScalarAsync()).Should().Be(1);
        }

        var boot = host.Services.MigrateScfdOnStartupAsync("test");
        using var patience = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (!boot.IsCompleted && !await host.ScalarAsync<bool>("""
            SELECT EXISTS (SELECT 1 FROM pg_locks WHERE locktype = 'advisory' AND NOT granted
                AND database = (SELECT oid FROM pg_database WHERE datname = current_database()))
            """))
            await Task.Delay(20, patience.Token);

        await transaction.CommitAsync();

        await FluentActions.Awaiting(() => boot).Should().NotThrowAsync("the other host made the partition");
        (await host.ScalarAsync<string[]>(PartitionsSql)).Should().Equal(partitions);
    }

    [Fact]
    public async Task Startup_ShouldGoOn_WhenThisMonthsCapturesAlreadyLieInTheDefaultPartition()
    {
        await using var host = await StartFarOffAsync();
        var partitions = await host.ScalarAsync<string[]>(PartitionsSql);
        await ExecuteAsync(host, $"DROP TABLE {partitions[0]}");
        await ExecuteAsync(host, """
            SET session_replication_role = replica;
            INSERT INTO scfd.captures (id, content_source_id, captured_at, request_url, final_url, raw_hash, content_hash, retention_class)
            VALUES (gen_random_uuid(), gen_random_uuid(), timestamptz '2031-05-20 09:00Z',
                'https://mstar.uz/e/1', 'https://mstar.uz/e/1', sha256('raw'), sha256('content'), 'standard');
            RESET session_replication_role
            """);

        var boot = () => host.Services.MigrateScfdOnStartupAsync("test");

        await boot.Should().NotThrowAsync("that month can never get its partition, so refusing would never end");
        (await host.ScalarAsync<string[]>(PartitionsSql)).Should().Equal(partitions[1..]);
    }

    [Fact]
    public async Task Captures_ShouldLandInTheMonthsPartition_WhenTheMonthExists()
    {
        await using var host = await ModuleHost.StartAsync();

        var partition = await host.ScalarAsync<string>(
            """
            WITH publisher AS (INSERT INTO scfd.content_publishers (id, key, name, description, created_at, updated_at, logo_file_id)
                               VALUES (gen_random_uuid(), 'mstar_uz', 'mstar.uz', 'The mstar.uz site.', now(), now(), gen_random_uuid()) RETURNING id),
                 content_source AS (INSERT INTO scfd.content_sources (id, key, name, content_publisher_id, content_publisher_key,
                     platform_instance_type, url, read_method, created_at, updated_at)
                            VALUES (gen_random_uuid(), 'mstar_uz_website', 'mstar.uz', (SELECT id FROM publisher), 'mstar_uz',
                     'other', 'https://mstar.uz/', 'sitemap', now(), now()) RETURNING id),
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

    [Fact]
    public async Task Startup_ShouldRefuseARestoredStore_UntilTheDocumentedRepairPassesItsEventNumbers()
    {
        await using var posts = await PostHost.StartAsync();
        var subscription = await PullSubscriptionAsync(posts);
        await SeedEventsAsync(posts.ConnectionString, subscription, "written-here", ahead: 0);
        // A restored dump keeps each event's transaction number, and the new server's counter starts below it.
        await SeedEventsAsync(posts.ConnectionString, subscription, "restored", ahead: 100_000);
        await using var host = await ModuleHost.CreateAsync(posts.ConnectionString);
        var boot = () => host.Services.MigrateScfdOnStartupAsync("test");
        var verify = () => host.Services.VerifyScfdStoreAsync();

        (await boot.Should().ThrowAsync<InvalidOperationException>()).WithMessage(
            "SCFD refuses to start*scfd.subject_events is * and scfd.subscription_event is * ahead*engineering/deployment/deployment.md*");
        await verify.Should().ThrowAsync<InvalidOperationException>().WithMessage("SCFD refuses to start*");

        foreach (var statement in DocumentedRepair())
            await ExecuteAsync(posts.ConnectionString, statement);

        await boot.Should().NotThrowAsync();
        await verify.Should().NotThrowAsync();
        (await posts.PullUntilAsync(subscription, page => page.Data.Count == 2)).Data.Select(item => item.ItemId)
            .Should().Equal("written-here", "restored");
        (await SubjectFeedAsync(posts.ConnectionString, count: 2)).Should().HaveCount(2);
    }

    [Fact]
    public async Task Startup_ShouldGoOn_WhenAnotherTransactionIsStillOpenBelowTheStoredEventNumbers()
    {
        await using var posts = await PostHost.StartAsync();
        var subscription = await PullSubscriptionAsync(posts);
        await using var other = new NpgsqlConnection(posts.ConnectionString);
        await other.OpenAsync();
        await using var transaction = await other.BeginTransactionAsync();
        await using (var write = new NpgsqlCommand("SELECT pg_current_xact_id()", other, transaction))
            await write.ExecuteScalarAsync();
        await SeedEventsAsync(posts.ConnectionString, subscription, "beside", ahead: 0);
        (await posts.ScalarAsync<bool>("SELECT tx > pg_snapshot_xmin(pg_current_snapshot()) FROM scfd.subject_events"))
            .Should().BeTrue("the feed holds the row back until the older transaction ends");
        await using var host = await ModuleHost.CreateAsync(posts.ConnectionString);

        var boot = () => host.Services.MigrateScfdOnStartupAsync("test");

        await boot.Should().NotThrowAsync();
    }

    /// <summary>Boots a host over a migrated store, then again years later on its own clock.</summary>
    private static async Task<ModuleHost> StartFarOffAsync()
    {
        var host = await ModuleHost.StartAsync();
        host.Clock.SetUtcNow(FarOff);
        await host.Services.MigrateScfdOnStartupAsync("test");

        return host;
    }

    /// <summary>Calls the upkeep on a connection of its own and returns its count with the warnings it raised.</summary>
    private static async Task<(int Created, List<string> Warnings)> EnsureAsync(ModuleHost host)
    {
        var warnings = new List<string>();
        await using var connection = new NpgsqlConnection(host.ConnectionString);
        connection.Notice += (_, raised) => warnings.Add(raised.Notice.MessageText);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT scfd.ensure_capture_partitions(3, @now)", connection);
        command.Parameters.AddWithValue("now", FarOff);

        return ((int)(await command.ExecuteScalarAsync())!, warnings);
    }

    private static async Task<Guid> PullSubscriptionAsync(PostHost host) => (await host.Delivery.SubscribeAsync(
        new SubscriptionDeclaration { TenantId = host.TenantId, PipelineId = host.PipelineId, BackfillModeType = BackfillModeType.None })).ValueOrThrow().Id;

    /// <summary>Stores one row in each event feed, numbered <paramref name="ahead"/> past the writing transaction.</summary>
    private static Task SeedEventsAsync(
        string connectionString,
        Guid subscriptionId,
        string item,
        int ahead)
    {
        var number = $"(pg_current_xact_id()::text::numeric + {ahead})::text::xid8";

        return ExecuteAsync(connectionString, $$"""
            SET session_replication_role = replica;
            INSERT INTO scfd.subject_events (tx, event_id, subject_id, subject_type, type, occurred_at)
            VALUES ({{number}}, gen_random_uuid(), gen_random_uuid(), 'event', 'subject.created', now());
            INSERT INTO scfd.subscription_event (tx, subscription_id, event_id, item_id, type, revision, occurred_at, payload)
            VALUES ({{number}}, '{{subscriptionId}}', gen_random_uuid(), '{{item}}', 'post.changed', 1, now(), '{}');
            RESET session_replication_role
            """);
    }

    /// <summary>Reads the subject feed from its start until it holds <paramref name="count"/> events.</summary>
    private static async Task<IReadOnlyList<SubjectEvent>> SubjectFeedAsync(string connectionString, int count)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        using var patience = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (true)
        {
            var (events, _) = await PostgresSubjectRepository.ReadFeedAsync(connection, 0, 0, 100, null, null, patience.Token);
            if (events.Count >= count)
                return [.. events.Select(read => read.Event)];

            // Another test's open transaction holds the horizon back for a moment.
            await Task.Delay(20, patience.Token);
        }
    }

    /// <summary>Reads a restored store's repair from <c>deployment.md</c>, one statement each, as psql runs them.</summary>
    private static string[] DocumentedRepair()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "engineering", "deployment", "deployment.md")))
            folder = folder.Parent ?? throw new FileNotFoundException("No deployment.md above the test output.");
        var sql = File.ReadAllText(Path.Combine(folder.FullName, "engineering", "deployment", "deployment.md"))
            .Split("```sql").Skip(1).Select(block => block.Split("```")[0])
            .Single(block => block.Contains("pg_current_xact_id()", StringComparison.Ordinal));
        var loop = sql.IndexOf("DO $$", StringComparison.Ordinal);

        return [sql[..loop], sql[loop..]];
    }

    private static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task ExecuteAsync(ModuleHost host, string sql)
    {
        await using var command = host.Services.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey).CreateCommand(sql);
        await command.ExecuteNonQueryAsync();
    }
}
