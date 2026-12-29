using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using System.Text.Json;
using AwesomeAssertions;
using Scfd.Tests.Shared;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Data.Migrations.Bespoke;
using WoD.Sdk.Beta.Be.Data.Migrations.Bespoke.Parsers;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Serialization;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Testing.Data.Migrations.Lint;

namespace Scfd.Tests.Migrations;

/// <summary>The migration set over a fresh PostgreSQL database: apply, rerun, round trip, lint and shapes.</summary>
public sealed class MigrationTests : IAsyncLifetime
{
    private static IReadOnlyList<string> Migrations => ScfdTestMigrations.Names;

    /// <summary>The ordinal each name starts with; two releases may leave a number out.</summary>
    private static IEnumerable<int> Ordinals => Migrations.Select(name => int.Parse(name[..3], System.Globalization.CultureInfo.InvariantCulture));

    /// <summary>Holds the escalation columns 002 drops.</summary>
    private const string EscalationColumns =
        "'rung', 'rung_since', 'probe_due_at', 'cost_per_success_usd', 'egress', 'egress_lease_id', 'session_lease_id'";

    /// <summary>The last ordinal applied before the lint ran in this tier.</summary>
    private const int LintCutoff = 10;

    private ServiceProvider services = null!;
    private TestDatabase connectionString = null!;

    private IMigrationRunnerService Runner =>
        services.GetRequiredService<IMigrationSetRegistry>().GetRunner(ScfdModuleConstants.MigrationSetName);

    public async Task InitializeAsync()
    {
        connectionString = (await PostgresServer.SharedAsync()).NewDatabase("migrations");
        var collection = new ServiceCollection().AddLogging();
        collection.AddScfd().Configure(options => options.ConnectionString = connectionString);
        collection.AddFakeFiles();
        collection.Configure<MigrationOptions>(ScfdModuleConstants.MigrationSetName, options => options.AllowRollback = true);
        services = collection.BuildServiceProvider();
        await services.GetRequiredKeyedService<IMigrationDialect>(ScfdModuleConstants.MigrationSetName).EnsureDatabaseExistsAsync(connectionString);
        // A forward run from an older shape reaches 085 with publishers that have no logo; give each one, as the app's declare does.
        await ExecuteAsync(FillPublisherLogos);
    }

    public async Task DisposeAsync()
    {
        await services.DisposeAsync();
        await connectionString.DisposeAsync();
    }

    [Fact]
    public async Task ApplyPending_ShouldCreateTheSliceSchemaAndBeIdempotent_WhenTheDatabaseIsFresh()
    {
        var applied = Unwrap(await Runner.ApplyPendingAsync("startup", CancellationToken.None));

        applied.Should().Equal(Migrations);
        (await ScfdTablesAsync()).Should().BeEquivalentTo(ScfdTestMigrations.Tables);
        (await ScalarAsync<string[]>("SELECT post_presets FROM scfd.source_image_policy")).Should()
            .Equal("s1", "s2", "s3", "s4", "s5");
        (await ScalarAsync<long>("SELECT count(*) FROM scfd_migration_history WHERE applied_by = 'startup'")).Should().Be(Migrations.Count);
        Unwrap(await Runner.ApplyPendingAsync("startup", CancellationToken.None)).Should().BeEmpty();
    }

    [Fact]
    public async Task MigrationConnection_ShouldOutlastTheHostsCommandTimeout()
    {
        var collection = new ServiceCollection().AddLogging();
        collection.AddScfd().Configure(options => options.ConnectionString =
            new NpgsqlConnectionStringBuilder(connectionString) { CommandTimeout = 1 }.ConnectionString);
        await using var host = collection.BuildServiceProvider();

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
    public async Task ApplyPending_ShouldDropTheEscalationColumnsAndKeepTheLaneBackoff_WhenTheLadderIsGone()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));

        (await ColumnCountAsync($"column_name IN ({EscalationColumns})")).Should().Be(0);
        (await ColumnCountAsync("table_name = 'scfd.host_lane' AND column_name IN ('paused_until', 'consecutive_failures', "
            + "'last_challenge_type', 'max_concurrency', 'in_flight')")).Should().Be(5);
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
        (await ScfdTablesAsync()).Should().BeEquivalentTo(ScfdTestMigrations.Tables);

        var status = Unwrap(await Runner.GetStatusAsync(CancellationToken.None));

        status.Applied.Select(migration => migration.Ordinal).Should().Equal(Ordinals);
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
            {{FixtureSource(source, "www.afisha.uz")}}
            INSERT INTO scfd.pipelines(id,content_source_id,scope_key,status,state_since,created_at)
            VALUES('{{staged}}','{{source}}','staged','active',now(),now()),
                  ('{{legacy}}','{{source}}','legacy','active',now(),now());
            INSERT INTO scfd.schedules(id,pipeline_id,type,mode_type,created_at,stage_options)
            VALUES(gen_random_uuid(),'{{staged}}','post_preview_capture','manual',now(),'{"batchSize":5}'),
                  (gen_random_uuid(),'{{legacy}}','post_preview_capture','manual',now(),NULL);
            INSERT INTO scfd.runs(id,pipeline_id,type,trigger_type,scheduled_for,queued_at,status,frozen)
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
    public async Task ApplyPending_ShouldRenameSourceGroupsToContentPublishers_AndRewriteTheStoredJson()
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

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(48));

        (await ScalarAsync<Guid>($"SELECT content_publisher_id FROM scfd.content_sources WHERE id='{source}'")).Should().Be(publisher);
        (await ScalarAsync<long>("""
            SELECT (SELECT count(*) FROM pg_class WHERE relnamespace='scfd'::regnamespace AND relname ~ 'source_group|sources_group')
                + (SELECT count(*) FROM pg_constraint WHERE connamespace='scfd'::regnamespace AND conname ~ 'source_group|sources_group')
            """)).Should().Be(0, "no index or constraint keeps the old name");
        foreach (var table in new[] { "subscriptions", "subscription_selectors" })
            (await ScalarAsync<bool>($$$"""
                SELECT selector = '{"contentSources":{"include":[{"contentPublisherId":"g1","context":{"contentPublisher":"afisha","sourceName":"Afisha"}},{"contentSourceId":"s1"}],"exclude":[{"contentPublisherId":"g2"}]}}'::jsonb
                FROM scfd.{{{table}}}
                """)).Should().BeTrue("the selector refs of {0} keep their order under the new names", table);
        (await ScalarAsync<string>("SELECT context->>'contentPublisher' FROM scfd.subscriptions")).Should().Be("afisha");
        (await ScalarAsync<string>("SELECT matched->'context'->>'contentPublisher' FROM scfd.subscription_event")).Should().Be("afisha");
        (await ScalarAsync<bool>("SELECT criteria ?& array['includeContentPublisherIds','excludeContentPublisherIds'] FROM scfd.search_snapshots")).Should().BeTrue();

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 48, CancellationToken.None)).Should().Equal(Migrations.Skip(48).Reverse());
        (await ScalarAsync<string>("SELECT context->>'sourceGroup' FROM scfd.subscriptions")).Should().Be("afisha");
        (await ScalarAsync<Guid>($"SELECT group_id FROM scfd.sources WHERE id='{source}'")).Should().Be(publisher);
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(48));
    }

    [Fact]
    public async Task ApplyPending_ShouldKeyEveryPublisher_FromItsCatalogSourcesElseItsName_NumberingTheTakenKeys()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 49, CancellationToken.None)).Should().Equal(Migrations.Skip(49).Reverse());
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

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(49));

        static string Keys(string table) => $"SELECT array_agg(key::text ORDER BY created_at) FROM scfd.{table}";
        var expected = publishers.Select(publisher => publisher.Key).ToArray();
        var snake = expected.Select(key => key.Replace('-', '_')).ToArray();
        (await ScalarAsync<string[]>(Keys("content_publishers"))).Should().Equal(snake, "059 rewrites what 050 keyed");
        (await ColumnCountAsync("table_name = 'scfd.content_publishers' AND column_name = 'key' AND is_nullable = 'NO'")).Should().Be(1);
        (await ScalarAsync<int>("""
            SELECT character_maximum_length::int FROM information_schema.columns
            WHERE table_schema = 'scfd' AND table_name = 'content_publishers' AND column_name = 'key'
            """)).Should().Be(64);
        (await ScalarAsync<long>("SELECT count(*) FROM scfd.content_source_settings WHERE catalog_key IS NOT NULL")).Should().Be(handle, "the catalog keys stay");
        // 050 reads the sources under the name they had before 051.
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 50, CancellationToken.None)).Should().Equal(Migrations.Skip(50).Reverse());
        await ExecuteAsync(MigrationSql("050-post-publisher-key", "Apply"));
        (await ScalarAsync<string[]>(Keys("post_publishers"))).Should().Equal(expected, "a rerun changes no key");

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 49, CancellationToken.None)).Should().Equal("050-post-publisher-key");
        await ExecuteAsync(MigrationSql("050-post-publisher-key", "Rollback"));
        (await ColumnCountAsync("table_name = 'scfd.post_publishers' AND column_name = 'key'")).Should().Be(0);
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(49));
        (await ScalarAsync<string[]>(Keys("content_publishers"))).Should().Equal(snake);
    }

    [Fact]
    public async Task ApplyPending_ShouldSayContentSourceInTheStoredJson_AndRollbackShouldRestoreIt()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 51, CancellationToken.None)).Should().Equal(Migrations.Skip(51).Reverse());
        Guid tenant = Guid.NewGuid(), selector = Guid.NewGuid();
        (string Table, string Column, string Old, string New, string Head)[] documents =
        [
            ("subscriptions", "selector",
                """{"sources":{"include":[{"sourceId":"s1","context":{"sourceChannel":"c1","sourceName":"Afisha"}},{"postPublisherId":"p1"}],"exclude":[{"sourceId":"s2"}]}}""",
                """{"postSources":{"include":[{"postSourceId":"s1","context":{"postSourceChannel":"c1","sourceName":"Afisha"}},{"postPublisherId":"p1"}],"exclude":[{"postSourceId":"s2"}]}}""",
                """{"contentSources":{"include":[{"contentSourceId":"s1","context":{"contentSourceChannel":"c1","sourceName":"Afisha"}},{"contentPublisherId":"p1"}],"exclude":[{"contentSourceId":"s2"}]}}"""),
            ("subscriptions", "context", """{"sourceChannel":"c1","sourceName":"Afisha"}""", """{"postSourceChannel":"c1","sourceName":"Afisha"}""",
                """{"contentSourceChannel":"c1","sourceName":"Afisha"}"""),
            ("subscription_event", "matched",
                """{"context":{"sourceChannel":"c1"},"clauses":["sources","type:event","no-source"]}""",
                """{"context":{"postSourceChannel":"c1"},"clauses":["postSources","type:event","no-post-source"]}""",
                """{"context":{"contentSourceChannel":"c1"},"clauses":["contentSources","type:event","no-content-source"]}"""),
            ("subscription_event", "payload",
                """{"context":{"sourceChannel":"c1"},"links":[{"sourceId":"s1","duplicate":{"referenceSourceId":"s2","groupId":"g"}},{"url":"u"}]}""",
                """{"context":{"postSourceChannel":"c1"},"links":[{"postSourceId":"s1","duplicate":{"referencePostSourceId":"s2","groupId":"g"}},{"url":"u"}]}""",
                """{"context":{"contentSourceChannel":"c1"},"links":[{"contentSourceId":"s1","duplicate":{"referenceContentSourceId":"s2","groupId":"g"}},{"url":"u"}]}"""),
            ("runs", "frozen",
                """{"source":{"id":"s1"},"pipeline":{"sourceId":"s1"},"adapter":{"sourceUrl":"u"}}""",
                """{"postSource":{"id":"s1"},"pipeline":{"postSourceId":"s1"},"adapter":{"sourceUrl":"u"}}""",
                """{"contentSource":{"id":"s1"},"pipeline":{"contentSourceId":"s1"},"adapter":{"sourceUrl":"u"}}"""),
            ("search_snapshots", "criteria", """{"includeSourceIds":["s1"],"excludeSourceIds":[]}""", """{"includePostSourceIds":["s1"],"excludePostSourceIds":[]}""",
                """{"includeContentSourceIds":["s1"],"excludeContentSourceIds":[]}"""),
            ("subject_relations", "offer", """{"sourceId":"s1","source":"olx","link":"u"}""", """{"postSourceId":"s1","postSource":"olx","link":"u"}""",
                """{"contentSourceId":"s1","contentSource":"olx","link":"u"}"""),
        ];
        string Old(int index) => documents[index].Old;
        // The migrations read one JSON column of the run and relation tables; the run stand-in also holds what its trigger, 080 and 105 read.
        await ExecuteAsync($$$"""
            DROP TABLE scfd.runs CASCADE;
            CREATE TABLE scfd.runs(id uuid NOT NULL DEFAULT gen_random_uuid(), pipeline_id uuid, kind text, status text, failed integer NOT NULL DEFAULT 0,
                completion_reason text, started_at timestamptz, finished_at timestamptz, frozen jsonb NOT NULL);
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

        async Task ShouldHold(bool atHead)
        {
            foreach (var document in documents)
            {
                var expected = atHead ? document.Head : document.Old;
                (await ScalarAsync<bool>($"SELECT {document.Column} = '{expected}'::jsonb FROM scfd.{document.Table}"))
                    .Should().BeTrue("{0}.{1} reads {2}", document.Table, document.Column, expected);
            }
        }

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(51));
        await ShouldHold(atHead: true);
        await ExecuteAsync(MigrationSql("052-post-source-json", "Apply"));
        await ShouldHold(atHead: true);

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 51, CancellationToken.None)).Should().Equal(Migrations.Skip(51).Reverse());
        await ShouldHold(atHead: false);
    }

    [Fact]
    public async Task ApplyPending_ShouldRenameSourcesToContentSources_KeepingTheRows_AndRollbackShouldRestoreTheNames()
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
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 50, CancellationToken.None)).Should().Equal(Migrations.Skip(50).Reverse());
        var former = await ScalarAsync<string[]>(names);
        Guid source = Guid.NewGuid(), pipeline = Guid.NewGuid();
        await ExecuteAsync($"""
            INSERT INTO scfd.sources(id,family,handle,posture,state_since,created_at)
            VALUES('{source}','site','www.afisha.uz','own_fetch',now(),now());
            INSERT INTO scfd.pipelines(id,source_id,scope_key,state,state_since,created_at)
            VALUES('{pipeline}','{source}','all','active',now(),now());
            """);

        await ExecuteAsync(DescribeNewPublishers);
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(50));

        (await ScalarAsync<Guid>($"SELECT content_source_id FROM scfd.pipelines WHERE id='{pipeline}'")).Should().Be(source);
        (await ScalarAsync<long>("SELECT count(*) FROM scfd.content_source_settings")).Should().Be(1);
        (await ColumnCountAsync("column_name IN ('source_id', 'source_ids')")).Should().Be(0, "no column keeps the old name, a partition's included");
        (await ScalarAsync<long>("""
            SELECT (SELECT count(*) FROM pg_class WHERE relnamespace='scfd'::regnamespace
                    AND relname ~ '^(sources$|(pk|ux)_sources|ix_sources_)|(^|[^t])_source_id|ix_enumerations_source$|post_post')
                + (SELECT count(*) FROM pg_constraint WHERE connamespace='scfd'::regnamespace
                    AND conname ~ '^(sources_|(pk|ux|ck|fk)_sources)|(^|[^t])_source_id|^fk_[a-z_]+(?<!post)(?<!content)_source$|post_post')
            """)).Should().Be(0, "no index or constraint keeps the old name");
        // 051 reads the source store under the name it had before 090.
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 89, CancellationToken.None)).Should().Equal(Migrations.Skip(89).Reverse());
        await ExecuteAsync(MigrationSql("051-post-sources", "Apply"));
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(89));
        (await ScalarAsync<string[]>(names)).Should().Equal(renamed, "a rerun renames nothing again");

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 50, CancellationToken.None)).Should().Equal(Migrations.Skip(50).Reverse());
        await ExecuteAsync(MigrationSql("051-post-sources", "Rollback"));
        (await ScalarAsync<string[]>(names)).Should().Equal(former);
        (await ScalarAsync<Guid>($"SELECT source_id FROM scfd.pipelines WHERE id='{pipeline}'")).Should().Be(source);
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(50));
        (await ScalarAsync<string[]>(names)).Should().Equal(renamed);
    }

    [Fact]
    public async Task ApplyPending_ShouldFileEverySourceUnderAPublisher_AndRequireOne()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 54, CancellationToken.None)).Should().Equal(Migrations.Skip(54).Reverse());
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
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(54));

        const string filed = """
            SELECT string_agg(s.name || '=' || p.name || '/' || p.key, ',' ORDER BY s.created_at)
            FROM scfd.content_sources s JOIN scfd.content_publishers p ON p.id = s.content_publisher_id
            """;
        const string expected = "mstar.uz=mstar.uz/mstar-uz,mstar.uz=mstar.uz/mstar-uz,held.uz=Held/held-uz,named.uz=Named.UZ/other,"
            + "tg:anons_uz=tg:anons_uz/tg-anons-uz,афиша=афиша/publisher,ярмарка=ярмарка/publisher-2,filed.uz=Kept/kept";
        var snake = expected.Replace("mstar-uz", "mstar_uz").Replace("held-uz", "held_uz").Replace("tg-anons-uz", "tg_anons_uz")
            .Replace("publisher-2", "publisher_2");
        (await ScalarAsync<string>(filed)).Should().Be(snake, "059 rewrites what 055 keyed");
        const string required = "table_name = 'scfd.content_sources' AND column_name = 'content_publisher_id' AND is_nullable = 'NO'";
        (await ColumnCountAsync(required)).Should().Be(1);
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 80, CancellationToken.None)).Should().Equal(Migrations.Skip(80).Reverse());
        await ExecuteAsync(MigrationSql("055-post-source-publisher-required", "Apply"));
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(80));
        (await ScalarAsync<string>(filed)).Should().Be(snake, "a rerun files nothing again");

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 54, CancellationToken.None)).Should().Equal(Migrations.Skip(54).Reverse());
        (await ColumnCountAsync(required)).Should().Be(0);
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(54));
        (await ScalarAsync<string>(filed)).Should().Be(snake);
    }

    [Fact]
    public async Task ApplyPending_ShouldMarkEveryStandingRowDeclared_AndRefuseBlankPublisherText()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 57, CancellationToken.None)).Should().Equal(Migrations.Skip(57).Reverse());
        await ExecuteAsync("""
            INSERT INTO scfd.post_publishers(id,key,name,description,created_at) VALUES('00000000-0000-7000-8000-000000000058','afisha','Afisha','  ',now());
            INSERT INTO scfd.post_sources(id,family,handle,posture,state_since,created_at,post_publisher_id,permission,robots_policy,authority,retention_class,capability_policy,state,model_processing)
            VALUES(gen_random_uuid(),'site','afisha.uz','own_fetch',now(),now(),'00000000-0000-7000-8000-000000000058','open','obey',50,'standard',jsonb_build_object(),'active','off');
            """);

        // The flags stand up to 091; 092 drops them.
        (await ApplyThroughAsync("091-category-route-transfers")).Should().Equal(Migrations.Take(91).Skip(57));

        (await ScalarAsync<bool>("SELECT bool_and(in_registry) FROM (SELECT is_registered AS in_registry FROM scfd.content_publishers UNION ALL SELECT is_registered FROM scfd.content_sources) AS standing"))
            .Should().BeTrue();
        (await ScalarAsync<long>("SELECT count(*) FROM information_schema.columns WHERE table_schema = 'scfd' AND (table_name, column_name) IN (('content_publishers', 'is_registered'), ('content_sources', 'is_registered')) AND is_nullable = 'NO' AND column_default IS NULL"))
            .Should().Be(2);
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(91));
        (await ScalarAsync<bool>("SELECT description IS NOT NULL FROM scfd.content_publishers WHERE key = 'afisha'")).Should().BeTrue();
        (await ScalarAsync<string>("SELECT string_agg(conname, ',' ORDER BY conname) FROM pg_constraint WHERE conrelid = 'scfd.content_publishers'::regclass AND contype = 'c'"))
            .Should().Be("ck_content_publishers_description,ck_content_publishers_key,ck_content_publishers_name");
        await FailsAsync("UPDATE scfd.content_publishers SET name = '  '", "ck_content_publishers_name");
        await FailsAsync("UPDATE scfd.content_publishers SET description = ' '", "ck_content_publishers_description");
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 77, CancellationToken.None)).Should().Equal(Migrations.Skip(77).Reverse());
        await ExecuteAsync(MigrationSql("058-declared-flag", "Apply"));
    }

    [Fact]
    public async Task ApplyPending_ShouldDropTheContentSourceColumnDefaultsAndCreatedBy_AndRollbackShouldRestoreThem()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 55, CancellationToken.None)).Should().Equal(Migrations.Skip(55).Reverse());
        const string defaulted = """
            SELECT coalesce(string_agg(column_name::text, ',' ORDER BY column_name::text COLLATE "C"), '') FROM information_schema.columns
            WHERE table_schema = 'scfd' AND table_name IN ('post_sources', 'content_source_settings') AND column_default IS NOT NULL
              AND column_name IN ('permission', 'robots_policy', 'authority', 'retention_class', 'capability_policy', 'state', 'model_processing',
                  'robots_policy_type', 'status', 'model_processing_mode_type')
            """;
        const string all = "authority,capability_policy,model_processing,permission,retention_class,robots_policy,state";
        const string createdBy = "table_name IN ('scfd.post_sources', 'scfd.content_source_settings') AND column_name = 'created_by'";
        const string values = """
            SELECT concat_ws('|', robots_policy_type, retention_class, capability_policy, status, model_processing_mode_type)
            FROM scfd.content_source_settings s JOIN scfd.content_sources c ON c.id = s.content_source_id WHERE name = 'before.uz'
            """;
        static string UnstatedAtHead(string handle) => $"""
            WITH source AS (
                INSERT INTO scfd.content_sources(id,key,name,content_publisher_id,content_publisher_key,
                    platform_instance_type,url,read_method,created_at,updated_at)
                VALUES(gen_random_uuid(),'{handle.Replace('.', '_')}_source','{handle}','00000000-0000-7000-8000-000000000056',
                    'before','other','https://{handle}/','page',now(),now()) RETURNING id
            )
            INSERT INTO scfd.content_source_settings(id,content_source_id,state_since,created_at,updated_at) SELECT gen_random_uuid(),id,now(),now(),now() FROM source
            """;
        static string Unstated(string handle) => $"""
            INSERT INTO scfd.post_sources(id,family,handle,posture,state_since,created_at,post_publisher_id)
            VALUES(gen_random_uuid(),'site','{handle}','own_fetch',now(),now(),'00000000-0000-7000-8000-000000000056')
            """;
        (await ScalarAsync<string>(defaulted)).Should().Be(all);
        (await ColumnCountAsync(createdBy)).Should().Be(1);
        await ExecuteAsync("INSERT INTO scfd.post_publishers(id,key,name,description,created_at) VALUES('00000000-0000-7000-8000-000000000056','before','Before','A publisher.',now())");
        await ExecuteAsync(Unstated("before.uz"));

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(55));

        (await ScalarAsync<string>(defaulted)).Should().BeEmpty();
        (await ColumnCountAsync(createdBy)).Should().Be(0);
        (await ScalarAsync<string>(values)).Should().Be("obey|standard|{}|active|off", "a standing row keeps what the defaults gave it");
        (await FluentActions.Awaiting(() => ExecuteAsync(UnstatedAtHead("unstated.uz"))).Should().ThrowAsync<PostgresException>())
            .Which.SqlState.Should().Be(PostgresErrorCodes.NotNullViolation);
        // 056 names the columns as they stood, so its rerun waits for the schema 080 renames them in
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 79, CancellationToken.None)).Should().Equal(Migrations.Skip(79).Reverse());
        await ExecuteAsync(MigrationSql("056-drop-post-source-defaults", "Apply"));
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(79));

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 55, CancellationToken.None)).Should().Equal(Migrations.Skip(55).Reverse());
        (await ScalarAsync<string>(defaulted)).Should().Be(all);
        (await ColumnCountAsync(createdBy + " AND data_type = 'text' AND is_nullable = 'YES'")).Should().Be(1);
        (await ScalarAsync<long>("SELECT count(*) FROM scfd.post_sources WHERE created_by IS NULL")).Should().Be(1, "it comes back empty");
        await ExecuteAsync(Unstated("after.uz"));

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(55));
        (await ScalarAsync<string>(defaulted)).Should().BeEmpty();
        (await ColumnCountAsync(createdBy)).Should().Be(0);
    }

    [Fact]
    public async Task ApplyPending_ShouldRewritePublisherKeysToSnakeCase_KeepingATurnedOffEntryOff()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 58, CancellationToken.None)).Should().Equal(Migrations.Skip(58).Reverse());
        Guid tenant = Guid.NewGuid(), subscription = Guid.NewGuid();
        const string selectorBefore = """{"postSources":{"include":[{"postPublisherId":"p1","context":{"postPublisher":"uz-tourism","sourceName":"Uz-Tourism"}},{"postPublisherId":"p2"}],"exclude":[{"postPublisherId":"p3","context":{"postPublisher":"olx-uz","postSourceChannel":"committee-telegram"}}]},"domains":[{"key":"style-fashion"}]}""";
        const string selectorAfter = """{"contentSources":{"include":[{"contentPublisherId":"p1","context":{"contentPublisher":"uz_tourism","sourceName":"Uz-Tourism"}},{"contentPublisherId":"p2"}],"exclude":[{"contentPublisherId":"p3","context":{"contentPublisher":"olx_uz","contentSourceChannel":"committee-telegram"}}]},"domains":[{"key":"style-fashion"}]}""";
        const string contextBefore = """{"catalog":"ocharo-fashion","postPublisher":"uz-tourism","postSourceChannel":"committee-telegram"}""";
        const string contextAfter = """{"catalog":"ocharo-fashion","contentPublisher":"uz_tourism","contentSourceChannel":"committee-telegram"}""";
        const string delivered = """{"context":{"postPublisher":"uz-tourism"}}""";
        const string deliveredAtHead = """{"context":{"contentPublisher":"uz-tourism"}}""";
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

        const string keys = "SELECT string_agg(key, ',' ORDER BY created_at) FROM scfd.{table}";
        const string entries = """SELECT string_agg(key || ':' || {flag}, ',' ORDER BY key COLLATE "C") FROM scfd.catalog_sources""";
        const string off = """
            SELECT string_agg({label} || '=' || c.key, ',' ORDER BY {label} COLLATE "C")
            FROM scfd.{settings} s {identity} JOIN scfd.catalog_sources c ON c.key = s.catalog_key
            WHERE NOT c.{flag}
            """;

        async Task ShouldHold(bool snake)
        {
            string Form(string value) => snake ? value.Replace('-', '_') : value;
            var flag = snake ? "is_turned_on" : "turned_on";
            (await ScalarAsync<string>(keys.Replace("{table}", snake ? "content_publishers" : "post_publishers"))).Should().Be(snake
                ? "uz_tourism,olx_uz,etagi_tashkent,afisha,twin_key,twin_key_2"
                : "uz-tourism,olx-uz,etagi-tashkent,afisha,twin-key,twin-key-2");
            (await ScalarAsync<string>(entries.Replace("{flag}", flag))).Should().Be(
                $"marketplace.{Form("etagi-tashkent")}:true,marketplace.{Form("olx-uz")}:false,ocharo.afisha:false,ocharo.{Form("uz-tourism")}:false");
            (await ScalarAsync<string>(off.Replace("{flag}", flag).Replace("{label}", snake ? "cs.name" : "s.handle")
                .Replace("{settings}", snake ? "content_source_settings" : "post_sources")
                .Replace("{identity}", snake ? "JOIN scfd.content_sources cs ON cs.id=s.content_source_id" : ""))).Should().Be(
                $"afisha.uz=ocharo.afisha,tourism.uz=ocharo.{Form("uz-tourism")},www.olx.uz=marketplace.{Form("olx-uz")}",
                "a turned-off entry stays off for its sources");
            var selector = snake ? selectorAfter : selectorBefore;
            (await ScalarAsync<bool>($"SELECT selector = '{selector}'::jsonb AND context = '{(snake ? contextAfter : contextBefore)}'::jsonb FROM scfd.subscriptions"))
                .Should().BeTrue();
            (await ScalarAsync<bool>($"SELECT selector = '{selector}'::jsonb FROM scfd.subscription_selectors")).Should().BeTrue();
            (await ScalarAsync<bool>($"SELECT matched = '{(snake ? deliveredAtHead : delivered)}'::jsonb AND payload = '{(snake ? deliveredAtHead : delivered)}'::jsonb FROM scfd.subscription_event"))
                .Should().BeTrue("the delivered history stays");
        }

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(58));
        await ShouldHold(snake: true);
        (await ScalarAsync<string>("SELECT string_agg(key, ',' ORDER BY created_at) FROM scfd.content_publishers WHERE updated_at = created_at"))
            .Should().Be("afisha", "only a rewritten publisher is updated");
        foreach (var refused in new[] { "afisha-uz", "ocharo/afisha", "_afisha", "afisha_", "afisha__uz", "Afisha", "" })
            await FailsAsync($"UPDATE scfd.content_publishers SET key = '{refused}' WHERE key = 'afisha'", "ck_content_publishers_key");
        // 059 names the publisher store as it stood, so its rerun waits for the schema 088 renames it in
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 87, CancellationToken.None)).Should().Equal(Migrations.Skip(87).Reverse());
        await ExecuteAsync(MigrationSql("059-publisher-snake-keys", "Apply"));
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(87));
        await ShouldHold(snake: true);

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 58, CancellationToken.None)).Should().Equal(Migrations.Skip(58).Reverse());
        await ShouldHold(snake: false);
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(58));
        await ShouldHold(snake: true);
    }

    [Fact]
    public async Task ApplyPending_ShouldRequireThePublisherUpdateTime_TakingTheCreationTimeWhereThereIsNone()
    {
        static string UpdateTime(string table) => $"table_name = 'scfd.{table}' AND column_name = 'updated_at' AND is_nullable = ";
        static string Times(string table) => $"""
            SELECT string_agg(key || '=' || to_char(updated_at AT TIME ZONE 'UTC', 'YYYY-MM-DD'), ',' ORDER BY key)
            FROM scfd.{table}
            """;
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 59, CancellationToken.None)).Should().Equal(Migrations.Skip(59).Reverse());
        await ExecuteAsync("""
            INSERT INTO scfd.post_publishers(id,key,name,description,created_at,updated_at,is_declared) VALUES
                (gen_random_uuid(),'saved','Saved','A publisher.',timestamptz '2026-01-01Z',timestamptz '2026-02-01Z',true),
                (gen_random_uuid(),'unsaved','Unsaved','A publisher.',timestamptz '2026-01-01Z',NULL,true);
            """);

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(59));

        (await ScalarAsync<string>(Times("content_publishers"))).Should().Be("saved=2026-02-01,unsaved=2026-01-01");
        (await ColumnCountAsync(UpdateTime("content_publishers") + "'NO'")).Should().Be(1);
        (await ColumnCountAsync("table_name = 'scfd.content_source_settings' AND column_name = 'updated_at' AND is_nullable = 'NO'")).Should().Be(1);
        (await FluentActions.Awaiting(() => ExecuteAsync("UPDATE scfd.content_publishers SET updated_at = NULL")).Should().ThrowAsync<PostgresException>())
            .Which.SqlState.Should().Be(PostgresErrorCodes.NotNullViolation);
        // 060 names the publisher store as it stood, so its rerun waits for the schema 088 renames it in
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 87, CancellationToken.None)).Should().Equal(Migrations.Skip(87).Reverse());
        await ExecuteAsync(MigrationSql("060-publisher-update-time-required", "Apply"));
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(87));

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 59, CancellationToken.None)).Should().Equal(Migrations.Skip(59).Reverse());
        (await ColumnCountAsync(UpdateTime("post_publishers") + "'YES'")).Should().Be(1);
        (await ScalarAsync<string>(Times("post_publishers"))).Should().Be("saved=2026-02-01,unsaved=2026-01-01");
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

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(60));

        (await ScalarAsync<bool>(exists)).Should().BeFalse();
        (await ScalarAsync<bool>("SELECT to_regclass('scfd.post_texts') IS NOT NULL")).Should().BeTrue();
        (await ScalarAsync<long>("SELECT count(*) FROM scfd.posts")).Should().Be(1);
        await ExecuteAsync(MigrationSql("061-drop-post-embeddings", "Apply"));

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 60, CancellationToken.None)).Should().Equal(Migrations.Skip(60).Reverse());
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
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 61, CancellationToken.None)).Should().Equal(Migrations.Skip(61).Reverse());
        (await ScalarAsync<string>(shape)).Should().Be(former);
        await ExecuteAsync("""
            INSERT INTO scfd.usage (id, at, meter, units, source)
            VALUES ('00000000-0000-0000-0000-0000000000a1', now(), 'bytes', 42, 'estimate')
            """);

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(61));

        (await ScalarAsync<string>(shape)).Should().Be(renamed);
        (await ScalarAsync<string>("SELECT resource || ' ' || units::bigint FROM scfd.resource_usage")).Should().Be("bytes 42");
        await ExecuteAsync(MigrationSql("062-resource-usage", "Apply"));
        (await ScalarAsync<string>(shape)).Should().Be(renamed);

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 61, CancellationToken.None)).Should().Equal(Migrations.Skip(61).Reverse());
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
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 62, CancellationToken.None)).Should().Equal(Migrations.Skip(62).Reverse());
        (await ScalarAsync<string>(limits)).Should().Be(seeded);
        await ExecuteAsync("""
            INSERT INTO scfd.captures (id, post_source_id, captured_at, request_url, final_url, posture, raw_hash, content_hash,
                body_inline, retention_class, expires_at)
            SELECT gen_random_uuid(), gen_random_uuid(), timestamptz '2026-10-01Z', 'https://a.test', 'https://a.test', 'ownfetch',
                decode(repeat('00', 32), 'hex'), decode(repeat('00', 32), 'hex'),
                CASE WHEN key = 'youtube' THEN NULL ELSE decode('01', 'hex') END, key, timestamptz '2026-10-01Z' + raw_ttl
            FROM scfd.retention_policies
            """);

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(62));

        (await ScalarAsync<string>(limits)).Should().Be(moved);
        (await ScalarAsync<string>(expiries)).Should().Be(moved);
        await ExecuteAsync(MigrationSql("063-capture-retention", "Apply"));
        (await ScalarAsync<string>(expiries)).Should().Be(moved);

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 62, CancellationToken.None)).Should().Equal(Migrations.Skip(62).Reverse());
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

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 63, CancellationToken.None)).Should().Equal(Migrations.Skip(63).Reverse());
        (await ScalarAsync<string>(index)).Should().BeEmpty();

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(63));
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

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 64, CancellationToken.None)).Should().Equal(Migrations.Skip(64).Reverse());
        (await ScalarAsync<string>(index)).Should().Contain("(expires_at) WHERE (scrubbed_at IS NULL)");
        (await ScalarAsync<long>(partitionIndexes)).Should().Be(await ScalarAsync<long>(partitions));

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(64));
        await ExecuteAsync(MigrationSql("065-drop-capture-expiry-index", "Apply"));
        (await ScalarAsync<string>(index)).Should().BeEmpty();
    }

    [Fact]
    public async Task ApplyPending_ShouldReadTheOldStageKindsInDeliveredLinksAsWorkKinds_AndRollbackShouldRestoreOnlyThose()
    {
        const string migration = "066-payload-stage-kinds";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 65, CancellationToken.None)).Should().Equal(Migrations.Skip(65).Reverse());
        static string Link(int index, string? kind) =>
            $$"""{"id":"00000000-0000-7000-8000-00000000000{{index}}","postSourceId":"00000000-0000-7000-8000-0000000000aa","externalKey":"{{index}}","url":"https://afisha.uz/{{index}}","state":"live","role":"primary"{{(kind is null ? "" : $",\"lastCheckRunKind\":\"{kind}\"")}}}""";
        // The base repeats an old word, which is no link's run kind and stays.
        static string Payload(params string?[] kinds) =>
            $$"""{"revision":1,"base":{"title":"Show","eventKind":"discover"},"links":[{{string.Join(',', kinds.Select((kind, index) => Link(index, kind)))}}]}""";
        // 090 and 106 give an old document the names the model reads.
        static string AtHead(string payload) => payload.Replace("\"postSourceId\":", "\"contentSourceId\":").Replace("\"eventKind\":", "\"formatType\":")
            .Replace("\"state\":", "\"status\":").Replace("\"role\":", "\"roleType\":").Replace("\"lastCheckRunKind\":", "\"lastCheckRunType\":");
        static PostLinkModel[] Links(string payload) =>
            JsonDocument.Parse(AtHead(payload))
                .RootElement.GetProperty("links").Deserialize<PostLinkModel[]>(JsonOptionsConstants.Default)!;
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
        // 090 renames the source key of every link, so only the events without links keep their row version.
        const string Untouched = "SELECT string_agg(item_id || ':' || xmin::text, ',' ORDER BY item_id) FROM scfd.subscription_event WHERE item_id IN ('unlinked', 'empty')";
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

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(65));

        var links = Links(await ScalarAsync<string>(Stored));
        links.Select(link => link.LastCheckRunType).Should().Equal(
            WorkType.PostPreviewCapture, WorkType.PostFollowUpCapture, WorkType.PostContentProcessing, WorkType.Capture, null);
        links.Select(link => link.ExternalKey).Should().Equal("0", "1", "2", "3", "4");
        (await IsHolding("old", AtHead(renamed))).Should().BeTrue("the links' run kinds change, and the names");
        (await ScalarAsync<string>(Untouched)).Should().Be(untouched, "an event without an old value is not rewritten");
        (await IsHolding("renamed", AtHead(renamed))).Should().BeTrue("a link without an old run kind keeps it");
        (await IsHolding("settled", AtHead(settled))).Should().BeTrue("a link without an old run kind keeps it");
        (await ScalarAsync<string>(Records)).Should().Be(
            "mixed links.1.lastCheckRunKind=harvest, "
            + "old links.0.lastCheckRunKind=discover, old links.1.lastCheckRunKind=harvest, old links.2.lastCheckRunKind=process, "
            + "purged links.0.lastCheckRunKind=discover, purged links.1.lastCheckRunKind=harvest, purged links.2.lastCheckRunKind=process");

        // An event written since 035 arrives, and a recorded one goes.
        await ExecuteAsync(Event("later", AtHead(renamed)) + "DELETE FROM scfd.subscription_event WHERE item_id = 'purged';");
        var versions = await ScalarAsync<string>(Versions);
        var records = await ScalarAsync<string>(RecordVersions);
        await ExecuteAsync(MigrationSql(migration, "Apply"));
        (await ScalarAsync<string>(Versions)).Should().Be(versions, "a rerun finds nothing left to do");
        (await ScalarAsync<string>(RecordVersions)).Should().Be(records, "a rerun records nothing new and loses no record");

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 65, CancellationToken.None)).Should().Equal(Migrations.Skip(65).Reverse());

        (await IsHolding("old", old)).Should().BeTrue();
        (await IsHolding("mixed", mixed)).Should().BeTrue("only the recorded path takes its old name");
        (await IsHolding("renamed", renamed)).Should().BeTrue("Apply did not change it");
        (await IsHolding("later", AtHead(renamed).Replace("\"contentSourceId\":", "\"postSourceId\":"))).Should().BeTrue("only 090 renames without a record");
        Links(await ScalarAsync<string>("SELECT payload::text FROM scfd.subscription_event WHERE item_id = 'later'"))
            .Select(link => link.LastCheckRunType).Should().Equal(
                WorkType.PostPreviewCapture, WorkType.PostFollowUpCapture, WorkType.PostContentProcessing, WorkType.Capture, null);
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
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 67, CancellationToken.None)).Should().Equal(Migrations.Skip(67).Reverse());
        // 080 renames the timeframe column, so a row written after it names the column as the head schema spells it.
        static string Tag(int post, string flags, string timeframe = "timeframe") =>
            $"INSERT INTO scfd.post_tags(post_id,content_hash,revision,subject_type,{timeframe},flags,status,created_at) "
            + $"VALUES('00000000-0000-7000-8000-00000000000{post}',decode(repeat('ab',32),'hex'),1,'event','past','{flags}','done',now());";
        static string Flag(string field) => $$"""{"field":"{{field}}","reason":"unsure","proposed":null}""";
        static string Answer(string key) =>
            $$"""{"{{key}}":"event","about":"entityType","flags":[{{Flag("timeframe")}},{{Flag(key)}}]}""";
        // The eval tables are the AI module's own, cut to the columns the migration reads.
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
        // Whatever holds the old name as a key, a flag, a score or a miss; the about text repeats it and stays.
        static long Old(string text) => System.Text.RegularExpressions.Regex.Count(text, "\"entityType\":|\"field\": \"entityType\"|[{,]entityType[,}:]");
        var flagsBefore = await ScalarAsync<string>(Flags);
        var evalsBefore = await ScalarAsync<string>(Evals);

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(67));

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
            {{Tag(4, $"[{Flag("subjectType")}]", "timeframe_type")}}
            UPDATE scfd.post_tags SET created_at = created_at + interval '1 minute' WHERE post_id = '00000000-0000-7000-8000-000000000003';
            INSERT INTO ai.ai_eval_items VALUES (3, 'tags', '{{Answer("subjectType")}}');
            """);
        const string Written = "SELECT expected::text FROM ai.ai_eval_items WHERE id = 3";
        var written = await ScalarAsync<string>(Written);
        var records = await ScalarAsync<string>(RecordVersions);
        await ExecuteAsync(MigrationSql(migration, "Apply"));
        (await ScalarAsync<string>(RecordVersions)).Should().Be(records, "a rerun records nothing new and loses no record");
        (await ScalarAsync<string>(Evals)).Should().Be(evals, "a rerun finds nothing left to do");

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 67, CancellationToken.None)).Should().Equal(Migrations.Skip(67).Reverse());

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
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 68, CancellationToken.None)).Should().Equal(Migrations.Skip(68).Reverse());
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
        // Rows written twice in the migration transaction recheck these two keys; replica mode skips the others.
        await ExecuteAsync($"""
            ALTER TABLE scfd.runs DROP CONSTRAINT fk_runs_pipeline;
            ALTER TABLE scfd.subject_events DROP CONSTRAINT fk_subject_events_subject;
            SET session_replication_role = replica;
            INSERT INTO scfd.post_publishers(id,key,name,description,created_at,updated_at,is_declared) VALUES('{Id(96)}','scope','Scope','A publisher.',now(),now(),true);
            INSERT INTO scfd.post_sources(id,family,handle,posture,state_since,created_at,updated_at,post_publisher_id,permission,robots_policy,authority,retention_class,capability_policy,state,model_processing,is_declared)
            VALUES('{Id(95)}','site','a.uz','own_fetch',now(),now(),now(),'{Id(96)}','open','obey',50,'standard',jsonb_build_object(),'active','off',true);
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
                    AND relname <> 'ix_posts_last_updated' -- built by 095, named after the column
                    AND (relname LIKE '%last_changed%' OR relname LIKE '%last_updated%')) AS names
            """;
        const string Records = "SELECT string_agg(target || ' ' || array_to_string(path, '.') || ' ' || new_key, ', ' ORDER BY target COLLATE \"C\", path) FROM scfd.predicate_key_rewrites";
        var before = await ScalarAsync<string>(Documents);
        var namesBefore = await ScalarAsync<string>(Names);

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(68));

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

        await ExecuteAsync(AtLatest($"""
            SET session_replication_role = replica;
            {Delivered(3, "lastUpdatedAtUtc")}
            {Event(4, "isPredicted")}
            {Run(7, "isPinned", "isTurnedOn", "isEnabled", "isAiAllowed", "isRestrictedToPath", "isDisabled", "isOptional")}
            {Pipeline(8, "isEnabled")}
            {Scope(11, "isRestrictedToPath")}
            {Schedule(12, "isDisabled")}
            SET session_replication_role = origin;
            """));
        const string Written = Documents + " WHERE line ~ '^[a-z]+ (03|04|07|08|11|12) '";
        var written = await ScalarAsync<string>(Written);

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 68, CancellationToken.None)).Should().Equal(Migrations.Skip(68).Reverse());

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
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 69, CancellationToken.None)).Should().Equal(Migrations.Skip(69).Reverse());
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

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(69));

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
        await ExecuteAsync(AtLatest(Seed(2, newEnvelope, "shouldQueueAtHostPace", "updates", "updated", "updated_fields")));
        string Written(string documents) => string.Join('\n', documents.Split('\n').Where(line => line.StartsWith("02 ") || line.StartsWith("52 ")));
        var written = Written(await ScalarAsync<string>(Documents));

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 69, CancellationToken.None)).Should().Equal(Migrations.Skip(69).Reverse());

        var restored = await ScalarAsync<string>(Documents);
        restored.Split('\n').Except(written.Split('\n')).Should().Equal(before.Split('\n'), "only the recorded names revert");
        Written(restored).Should().Be(written, "Apply did not change it");
        (await ScalarAsync<string>(Column)).Should().Be("changed");
        (await ScalarAsync<bool>("SELECT to_regclass('scfd.stored_name_rewrites') IS NULL")).Should().BeTrue();
        await ExecuteAsync(MigrationSql(migration, "Rollback"));
        (await ScalarAsync<string>(Documents)).Should().Be(restored, "a second rollback changes nothing");
    }

    /// <summary>Gives each publisher an older migration files a description, so 076 finds no NULL.</summary>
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

    /// <summary>Gives each publisher with no logo a Files id whenever a table changes, so 085 finds no NULL.</summary>
    internal const string FillPublisherLogos = """
        CREATE OR REPLACE FUNCTION public.test_fill_publisher_logos() RETURNS void LANGUAGE plpgsql AS $$ BEGIN
            IF to_regclass('scfd.post_publishers') IS NOT NULL AND EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = 'scfd' AND table_name = 'post_publishers' AND column_name = 'logo_file_id') THEN
                UPDATE scfd.post_publishers SET logo_file_id = gen_random_uuid() WHERE logo_file_id IS NULL;
            END IF;
        END $$;
        CREATE OR REPLACE FUNCTION public.test_fill_publisher_logos_event() RETURNS event_trigger LANGUAGE plpgsql AS $$ BEGIN PERFORM public.test_fill_publisher_logos(); END $$;
        DROP EVENT TRIGGER IF EXISTS test_fill_publisher_logos;
        CREATE EVENT TRIGGER test_fill_publisher_logos ON ddl_command_end WHEN TAG IN ('CREATE TABLE', 'ALTER TABLE') EXECUTE FUNCTION public.test_fill_publisher_logos_event();
        """;

    private const string FixturePublisher = "INSERT INTO scfd.content_publishers(id,key,name,description,created_at,updated_at,logo_file_id) VALUES('00000000-0000-7000-8000-00000000beef','fixture','Fixture','A publisher.',now(),now(),gen_random_uuid()) ON CONFLICT DO NOTHING;";

    /// <summary>Seeds the identity and SCFD settings linked by the same source id.</summary>
    private static string FixtureSource(Guid id, string host, string mode = "off") => $"""
        INSERT INTO scfd.content_sources(id,key,name,content_publisher_id,content_publisher_key,platform_instance_type,
            url,read_method,created_at,updated_at)
        VALUES('{id}','seed_{host.Replace('.', '_').Replace('-', '_')}','{host}','00000000-0000-7000-8000-00000000beef',
            'fixture','other','https://{host}/','page',now(),now());
        INSERT INTO scfd.content_source_settings(id,content_source_id,state_since,created_at,updated_at,robots_policy_type,retention_class,
            capability_policy,status,model_processing_mode_type)
        VALUES(gen_random_uuid(),'{id}',now(),now(),now(),'obey','standard',jsonb_build_object(),'active','{mode}');
        """;

    /// <summary>Applies the pending migrations through one, as the release that shipped it last did.</summary>
    private async Task<IReadOnlyList<string>> ApplyThroughAsync(string last)
    {
        var release = new ServiceCollection().AddLogging();
        release.AddKeyedSingleton<IDbConnectionFactory>(ScfdModuleConstants.MigrationSetName,
            (_, _) => new DataSourceConnectionFactory(NpgsqlDataSource.Create(connectionString)));
        release.AddDatabaseBespokeMigrationSet(ScfdModuleConstants.MigrationSetName, _ => new ThroughBroker(last));
        await using var host = release.BuildServiceProvider();

        return Unwrap(await host.GetRequiredService<IMigrationSetRegistry>().GetRunner(ScfdModuleConstants.MigrationSetName)
            .ApplyPendingAsync("release", CancellationToken.None));
    }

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
            INSERT INTO scfd.content_publishers(id,key,name,description,created_at,updated_at,logo_file_id) VALUES('{group}','afisha','Afisha','A publisher.',now(),now(),gen_random_uuid());
            INSERT INTO scfd.content_sources(id,key,name,content_publisher_id,content_publisher_key,platform_instance_type,url,read_method,created_at,updated_at)
            VALUES('{source}','seed_www_afisha_uz','Afisha.uz','{group}','afisha','other','https://www.afisha.uz/','page',now(),now());
            INSERT INTO scfd.content_source_settings(id,content_source_id,state_since,created_at,updated_at,robots_policy_type,retention_class,capability_policy,status,model_processing_mode_type)
            VALUES(gen_random_uuid(),'{source}',now(),now(),now(),'obey','standard',jsonb_build_object(),'active','off');
            """);

        (await ScalarAsync<string>($"SELECT name FROM scfd.content_sources WHERE id='{source}'")).Should().Be("Afisha.uz");

        await FailsAsync($"INSERT INTO scfd.content_publishers(id,key,name,description,created_at,updated_at,logo_file_id) VALUES(gen_random_uuid(),'afisha_2','AFISHA','A publisher.',now(),now(),gen_random_uuid())",
            "ux_content_publishers_name");
        await FailsAsync($"INSERT INTO scfd.content_publishers(id,key,name,description,created_at,updated_at,logo_file_id) VALUES(gen_random_uuid(),'afisha','Another','A publisher.',now(),now(),gen_random_uuid())",
            "ux_content_publishers_key");
        await FailsAsync($"UPDATE scfd.content_sources SET name='' WHERE id='{source}'", "ck_content_sources_name");

        (await ScalarAsync<string>("SELECT indexdef FROM pg_indexes WHERE indexname = 'pk_post_revisions'")).Should().Contain("(post_id, revision)");
    }

    [Fact]
    public async Task ApplyPending_ShouldDropTheContainersAndEveryContainerColumn_AndRollbackShouldRestoreThem()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));

        (await ScalarAsync<bool>("SELECT to_regclass('scfd.containers') IS NULL")).Should().BeTrue();
        (await ColumnCountAsync("column_name = 'container_id'")).Should().Be(0);

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 41, CancellationToken.None)).Should().Equal(Migrations.Skip(41).Reverse());
        (await ScalarAsync<bool>("SELECT to_regclass('scfd.containers') IS NOT NULL")).Should().BeTrue();
        (await ColumnCountAsync("column_name = 'container_id'")).Should().Be(35);

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(41));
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

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 42, CancellationToken.None)).Should().Equal(Migrations.Skip(42).Reverse());
        (await ScalarAsync<string>(shape)).Should().Be(
            "fk_source_scopes_source,pk_source_scopes,ux_source_scopes;ix_source_scopes_route,pk_source_scopes,ux_source_scopes");

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(42));
        (await ScalarAsync<bool>("SELECT to_regclass('scfd.source_scopes') IS NULL")).Should().BeTrue();
    }

    [Fact]
    public async Task ApplyPending_ShouldDropTheSourceExternalReference_AndRollbackShouldAddItBackEmpty()
    {
        const string column = "table_name IN ('scfd.sources', 'scfd.post_sources', 'scfd.content_source_settings') AND column_name = 'external_ref'";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));

        (await ColumnCountAsync(column)).Should().Be(0);

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 43, CancellationToken.None)).Should().Equal(Migrations.Skip(43).Reverse());
        (await ColumnCountAsync(column + " AND data_type = 'text' AND is_nullable = 'YES'")).Should().Be(1);

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(43));
        (await ColumnCountAsync(column)).Should().Be(0);
    }

    [Fact]
    public async Task ApplyPending_ShouldDropTheStoredAiSwitch_AndRollbackShouldRefillItFromTheMode()
    {
        const string column = "table_name IN ('scfd.sources', 'scfd.post_sources', 'scfd.content_source_settings') AND column_name = 'ai_allowed'";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        (await ColumnCountAsync(column)).Should().Be(0);
        await ExecuteAsync($"""
            {FixturePublisher}
            {FixtureSource(Guid.NewGuid(), "off.example")}
            {FixtureSource(Guid.NewGuid(), "manual.example", "manual")}
            {FixtureSource(Guid.NewGuid(), "auto.example", "auto")}
            """);

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 44, CancellationToken.None)).Should().Equal(Migrations.Skip(44).Reverse());
        (await ScalarAsync<string>("SELECT string_agg(model_processing, ',') FROM scfd.sources WHERE ai_allowed")).Should().Be("auto");

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(44));
        (await ColumnCountAsync(column)).Should().Be(0);
    }

    [Fact]
    public async Task ApplyPending_ShouldDropTheGroupShortName_AndRollbackShouldRestoreItEmptyKeepingTheGroups()
    {
        const string column = "table_name = 'scfd.source_groups' AND column_name = 'short_name'";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        (await ColumnCountAsync(column)).Should().Be(0);
        await ExecuteAsync("""
            INSERT INTO scfd.content_publishers(id,key,name,description,created_at,updated_at,logo_file_id)
            SELECT gen_random_uuid(),lower(replace(name,' ','_')),name,'A publisher.',now(),now(),gen_random_uuid() FROM unnest(ARRAY['Afisha Uzbekistan','Uzexpocentre']) AS name
            """);

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 45, CancellationToken.None)).Should().Equal(Migrations.Skip(45).Reverse());
        (await ColumnCountAsync(column + " AND data_type = 'text' AND is_nullable = 'YES'")).Should().Be(1);
        (await ScalarAsync<long>("SELECT count(*) FROM scfd.source_groups WHERE short_name IS NULL")).Should().Be(2);
        await FailsAsync("UPDATE scfd.source_groups SET short_name=''", "ck_source_groups_short_name");
        await FailsAsync($"UPDATE scfd.source_groups SET short_name='{new string('s', 41)}'", "ck_source_groups_short_name");
        await ExecuteAsync($"UPDATE scfd.source_groups SET short_name='{new string('s', 40)}'");

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(45));
        (await ColumnCountAsync(column)).Should().Be(0);
        (await ScalarAsync<long>("SELECT count(*) FROM scfd.content_publishers")).Should().Be(2, "dropping the column keeps the groups");
    }

    [Fact]
    public async Task ApplyPending_ShouldBoundEverySourceLayerString()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));

        (await ScalarAsync<string>("""
            SELECT string_agg(table_name || '.' || column_name || ':' || character_maximum_length, ',' ORDER BY table_name, column_name)
            FROM information_schema.columns
            WHERE table_schema = 'scfd' AND table_name IN ('content_source_settings', 'content_sources', 'content_publishers') AND data_type = 'character varying'
            """)).Should().Be("content_publishers.description:1000,content_publishers.key:64,content_publishers.name:200,"
            + "content_source_settings.catalog_key:200,"
            + "content_sources.content_publisher_key:64,content_sources.key:64,content_sources.name:200,content_sources.url:2048");
    }

    [Fact]
    public async Task ApplyPending_ShouldStoreTheSourceEnumsAsNativeTypes()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));

        (await ScalarAsync<string>("""
            SELECT string_agg(column_name || ':' || udt_schema || '.' || udt_name, ',' ORDER BY column_name)
            FROM information_schema.columns
            WHERE table_schema = 'scfd' AND table_name IN ('content_source_settings', 'content_sources') AND data_type = 'USER-DEFINED'
            """)).Should().Be("platform_instance_type:scfd.platform_instance_type,"
            + "read_method:scfd.content_source_read_method,robots_policy_type:scfd.robots_policy_type,status:scfd.content_source_status");
    }

    [Fact]
    public async Task ApplyPending_ShouldDropTheSourceCheckPolicyColumn_AndRollbackShouldRestoreItWithItsForeignKey()
    {
        static string Column(string table) => $"table_name = 'scfd.{table}' AND column_name = 'check_policy_id'";
        static string ForeignKey(string table) => $"SELECT count(*) FROM pg_constraint WHERE conrelid = 'scfd.{table}'::regclass AND contype = 'f' "
            + "AND confrelid = 'scfd.check_policies'::regclass";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));

        (await ColumnCountAsync(Column("content_source_settings"))).Should().Be(0);
        (await ScalarAsync<long>(ForeignKey("content_source_settings"))).Should().Be(0);
        (await ScalarAsync<long>("SELECT count(*) FROM scfd.check_policies")).Should().Be(2, "the table stays for the re-check contract");

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 81, CancellationToken.None)).Should().Equal(Migrations.Skip(81).Reverse());

        (await ColumnCountAsync(Column("post_sources") + " AND is_nullable = 'YES'")).Should().Be(1);
        (await ScalarAsync<long>(ForeignKey("post_sources"))).Should().Be(1);

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(81));
        (await ColumnCountAsync(Column("content_source_settings"))).Should().Be(0);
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
            INSERT INTO scfd.subject_occurrences(id,subject_id,label,starts,precision_level,certainty_type,is_predicted,created_at,updated_at)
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
        const string columns = "table_name IN ('scfd.sources', 'scfd.post_sources', 'scfd.content_source_settings') AND column_name IN ('coverage', 'completeness', 'consent_basis')";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        (await ColumnCountAsync(columns)).Should().Be(0);
        await ExecuteAsync($"""
            {FixturePublisher}
            {FixtureSource(Guid.NewGuid(), "kept.example")}
            """);

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 46, CancellationToken.None)).Should().Equal(Migrations.Skip(46).Reverse());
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

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(46));
        (await ColumnCountAsync(columns)).Should().Be(0);
    }

    [Fact]
    public async Task ApplyPending_ShouldDropTheSourcePoolFlag_AndRollbackShouldRestoreItOffForTheRowsThatStand()
    {
        const string column = "table_name IN ('scfd.sources', 'scfd.post_sources', 'scfd.content_source_settings') AND column_name = 'pool_shareable'";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        (await ColumnCountAsync(column)).Should().Be(0);
        await ExecuteAsync($"""
            {FixturePublisher}
            {FixtureSource(Guid.NewGuid(), "kept.example")}
            """);

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 47, CancellationToken.None)).Should().Equal(Migrations.Skip(47).Reverse());
        (await ColumnCountAsync(column + " AND data_type = 'boolean' AND is_nullable = 'NO'")).Should().Be(1);
        (await ScalarAsync<bool>("SELECT pool_shareable FROM scfd.sources WHERE handle = 'kept.example'")).Should().BeFalse();
        (await ScalarAsync<bool>("""
            INSERT INTO scfd.sources(id,family,handle,posture,state_since,created_at)
            VALUES(gen_random_uuid(),'site','new.example','own_fetch',now(),now()) RETURNING pool_shareable
            """)).Should().BeTrue();

        await ExecuteAsync(DescribeNewPublishers);
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(47));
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
        (await ScalarAsync<string>($"SELECT model_processing_mode_type FROM scfd.content_source_settings WHERE content_source_id='{open}'")).Should().Be("auto");
        (await ScalarAsync<string>($"SELECT model_processing_mode_type FROM scfd.content_source_settings WHERE content_source_id='{closed}'")).Should().Be("off");

        await FailsAsync($"UPDATE scfd.content_source_settings SET model_processing_mode_type='sometimes' WHERE content_source_id='{open}'", "ck_content_source_settings_model_processing");
        await ExecuteAsync($"UPDATE scfd.content_source_settings SET model_processing_mode_type='manual' WHERE content_source_id='{open}'");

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
            INSERT INTO scfd.subscriptions(id,tenant_id,type,mode_type,name,selector,selector_version,created_at)
            VALUES('{{selector}}','{{tenant}}','selector','pull','ocharo-events','{"subjectTypes":["event"]}',1,now());
            INSERT INTO scfd.subscriptions(id,tenant_id,type,mode_type,created_at) VALUES('{{tag}}','{{tenant}}','tag','pull',now());
            INSERT INTO scfd.subscription_selectors(subscription_id,version,selector,created_at)
            VALUES('{{selector}}',1,'{"subjectTypes":["event"]}',now());
            INSERT INTO scfd.subscription_event(subscription_id,event_id,item_id,type,occurred_at,matched)
            VALUES('{{selector}}',gen_random_uuid(),'item-1','post.new',now(),'{"selectorVersion":1,"verdict":"match","clauses":[],"context":{} }');
            """);

        (await ConstraintAsync("ck_subscriptions_kind")).Should().Contain("selector");

        await FailsAsync($$"""
            INSERT INTO scfd.subscriptions(id,tenant_id,type,mode_type,selector,selector_version,created_at)
            VALUES(gen_random_uuid(),'{{tenant}}','selector','pull','{}',1,now())
            """, "ck_subscriptions_selector");
        await FailsAsync($$"""
            INSERT INTO scfd.subscriptions(id,tenant_id,type,mode_type,name,created_at)
            VALUES(gen_random_uuid(),'{{tenant}}','selector','pull','without-selector',now())
            """, "ck_subscriptions_selector");
        await FailsAsync($$"""
            INSERT INTO scfd.subscriptions(id,tenant_id,type,mode_type,name,selector,selector_version,filter_key,created_at)
            VALUES(gen_random_uuid(),'{{tenant}}','selector','pull','with-filter','{}',1,'a-filter',now())
            """, "ck_subscriptions_selector");
        await FailsAsync($$"""
            INSERT INTO scfd.subscriptions(id,tenant_id,type,mode_type,name,created_at)
            VALUES(gen_random_uuid(),'{{tenant}}','tag','pull','Not A Slug',now())
            """, "ck_subscriptions_name");
        await FailsAsync($$"""
            INSERT INTO scfd.subscriptions(id,tenant_id,type,mode_type,name,selector,selector_version,created_at)
            VALUES(gen_random_uuid(),'{{tenant}}','selector','pull','ocharo-events','{}',1,now())
            """, "ux_subscriptions_tenant_name");
        await FailsAsync($$"""
            INSERT INTO scfd.subscriptions(id,tenant_id,type,mode_type,name,selector,selector_version,created_at)
            VALUES(gen_random_uuid(),'{{tenant}}','selector','pull','bad-version','{}',0,now())
            """, "ck_subscriptions_selector");
        await FailsAsync($"INSERT INTO scfd.subscription_selectors(subscription_id,version,selector,created_at) VALUES('{selector}',1,'{{}}',now())",
            "pk_subscription_selectors");
        await FailsAsync($$"""
            INSERT INTO scfd.subscription_event(subscription_id,event_id,item_id,type,occurred_at,matched)
            VALUES('{{selector}}',gen_random_uuid(),'item-2','post.new',now(),'[]')
            """, "ck_subscription_event_matched");
        await ExecuteAsync($"UPDATE scfd.subscriptions SET status='archived' WHERE id='{selector}'");
        await ExecuteAsync($$"""
            INSERT INTO scfd.subscriptions(id,tenant_id,type,mode_type,name,selector,selector_version,created_at)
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
            {{FixtureSource(keyed, "afisha.uz")}}
            {{FixtureSource(manual, "by-hand.example")}}
            UPDATE scfd.content_source_settings SET catalog_key='ocharo.afisha' WHERE content_source_id='{{keyed}}';
            INSERT INTO scfd.catalog_sources(key,is_turned_on,updated_by) VALUES('ocharo.afisha',false,'operator-key');
            """);

        (await ScalarAsync<bool>("SELECT updated_at <= now() FROM scfd.catalog_sources WHERE key='ocharo.afisha'")).Should().BeTrue("updated_at defaults to now()");
        (await ScalarAsync<string>($"SELECT catalog_key FROM scfd.content_source_settings WHERE content_source_id='{keyed}'")).Should().Be("ocharo.afisha");
        (await ScalarAsync<bool>($"SELECT catalog_key IS NULL FROM scfd.content_source_settings WHERE content_source_id='{manual}'")).Should().BeTrue("a source registered by hand stays outside the catalog");
        (await ScalarAsync<string>("SELECT indexdef FROM pg_indexes WHERE indexname = 'ix_content_source_settings_catalog_key'")).Should().Contain("catalog_key");

        await FailsAsync("INSERT INTO scfd.catalog_sources(key,is_turned_on,updated_by) VALUES('ocharo.afisha',true,'setup')", "pk_catalog_sources");
        await FailsAsync("INSERT INTO scfd.catalog_sources(key,is_turned_on,updated_by) VALUES('ocharo.anons',true,'')", "ck_catalog_sources_updated_by");

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 18, CancellationToken.None)).Should().Equal(Migrations.Skip(18).Reverse());
        (await ScalarAsync<bool>("SELECT to_regclass('harvest_catalog_sources') IS NULL AND to_regclass('ix_harvest_sources_catalog_key') IS NULL")).Should().BeTrue();
        (await ColumnCountAsync("table_name = 'harvest_sources' AND column_name = 'catalog_key'")).Should().Be(0);
        (await ScalarAsync<long>("SELECT count(*) FROM harvest_sources")).Should().Be(2, "the rollback forgets the choices, never the sources");

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(18));
        (await ScalarAsync<bool>("SELECT to_regclass('scfd.catalog_sources') IS NOT NULL")).Should().BeTrue();
        (await ColumnCountAsync("table_name = 'scfd.content_source_settings' AND column_name = 'catalog_key'")).Should().Be(1);
    }

    [Fact]
    public async Task ApplyPending_ShouldRecordEachCopysOutcomeAndSize_AndDropThemOnRollbackKeepingTheCopies()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Guid pool = Guid.NewGuid(), source = Guid.NewGuid(), copied = Guid.NewGuid(), file = Guid.NewGuid();
        var queued = await ScalarAsync<Guid>("SELECT scfd.new_uuid_v7()");
        queued.Version.Should().Be(7);
        (queued.ToByteArray(bigEndian: true)[8] & 0xc0).Should().Be(0x80);
        await ExecuteAsync($$"""
            {{FixturePublisher}}
            {{FixtureSource(source, "assets.example")}}
            INSERT INTO scfd.source_assets(id,content_source_id,kind,origin_url,file_id,bytes,outcome,finished_at)
            VALUES('{{copied}}','{{source}}','image','https://assets.example/a.png','{{file}}',1234,'copied',now());
            INSERT INTO scfd.source_assets(id,content_source_id,kind,origin_url) VALUES('{{queued}}','{{source}}','image','https://assets.example/b.png');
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
            INSERT INTO scfd.pipelines(id,content_source_id,scope_key,status,state_since,created_at)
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
            {{FixtureSource(source, "www.afisha.uz")}}
            INSERT INTO scfd.pipelines(id,content_source_id,scope_key,status,state_since,created_at)
            VALUES('{{pipeline}}','{{source}}','*','active',now(),now());
            INSERT INTO scfd.runs(id,pipeline_id,type,trigger_type,scheduled_for,queued_at,status)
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
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 34, CancellationToken.None)).Should().Equal(Migrations.Skip(34).Reverse());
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
        const string KindsNow = "SELECT string_agg(type, ',' ORDER BY type) FROM (SELECT type FROM scfd.schedules UNION ALL SELECT type FROM scfd.runs) all_kinds";
        const string Frozen = "SELECT frozen::text FROM scfd.runs WHERE type IN ('harvest','post_follow_up_capture')";
        const string FrozenBefore = "SELECT frozen::text FROM scfd.runs WHERE kind IN ('harvest','post_follow_up_capture')";
        var before = await ScalarAsync<string>(Kinds);
        before.Should().Be("capture,capture,discover,harvest,harvest,process,process");

        await ExecuteAsync(DescribeNewPublishers);
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(34));

        (await ScalarAsync<string>(KindsNow)).Should().Be(
            "capture,capture,post_content_processing,post_content_processing,post_follow_up_capture,post_follow_up_capture,post_preview_capture");
        var frozen = await ScalarAsync<string>(Frozen);
        frozen.Should().Contain("\"type\": \"postFollowUpCapture\"").And.Contain("\"postPreviewCapture\": [").And.Contain("\"postContentProcessing\": [")
            .And.NotContain("\"discover\"").And.NotContain("\"harvest\"");
        (await ScalarAsync<string>("SELECT frozen::text FROM scfd.runs WHERE type = 'capture'")).Should().Contain("\"type\": \"capture\"");
        (await ScalarAsync<bool>("SELECT count(*) = 1 FROM pg_constraint WHERE conname = 'ck_runs_kind' AND convalidated")).Should().BeTrue();

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 34, CancellationToken.None)).Should().Equal(Migrations.Skip(34).Reverse());

        (await ScalarAsync<string>(Kinds)).Should().Be(before);
        var restored = await ScalarAsync<string>(FrozenBefore);
        restored.Should().Contain("\"kind\": \"harvest\"").And.Contain("\"discover\": [").And.Contain("\"process\": [").And.NotContain("postFollowUpCapture");
        await FluentActions.Awaiting(() => ExecuteAsync($"INSERT INTO scfd.schedules(id,container_id,pipeline_id,kind,mode,created_at) VALUES(gen_random_uuid(),'{pool}','{pipeline}','post_preview_capture','manual',now())"))
            .Should().ThrowAsync<Npgsql.PostgresException>("the old check names only the old kinds");
    }

    [Fact]
    public async Task Rollback_ShouldPutHarvestBackIntoEachName_AndApplyShouldTakeItOutAgain_AcrossTheObjectNameMigration()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        var plain = await ObjectNamesAsync();
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 41, CancellationToken.None)).Should().Equal(Migrations.Skip(41).Reverse());
        var beforeContainersWentAway = await ObjectNamesAsync();

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 32, CancellationToken.None)).Should().Equal("041-subjects", "040-wire-casing", "039-discovery-attempts", "038-processing-results-link", "037-drop-post-verdict", "036-scfd-data-keys", "035-stage-names", "034-scfd-ai-subjects", "033-scfd-object-names");
        var former = await ObjectNamesAsync();

        former.Should().OnlyContain(name => name.Contains("harvest_"), "every constraint and index at 032 holds the old prefix");
        former.Select(name => name.Remove(name.IndexOf("harvest_", StringComparison.Ordinal), "harvest_".Length))
            .Select(name => System.Text.RegularExpressions.Regex.Replace(System.Text.RegularExpressions.Regex.Replace(name, "(?<!d)entities", "subjects"), "(?<!d)entity", "subject")).Should()
            .BeEquivalentTo(beforeContainersWentAway.Where(name => name != "index ix_processing_results_link"
                && name != "constraint discoveries.discoveries_detail_attempts_not_null"),
                "038 adds an index and 039 a NOT NULL column that 032 never had, and 041 renames the entity names to subject");

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(32));
        (await ObjectNamesAsync()).Should().BeEquivalentTo(plain);
        (await HarvestNamesAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task ApplyPending_ShouldMoveTheAiPostSubjectsAndTheLabelToScfd_AndRollbackShouldPutThemBack()
    {
        const string Subjects = "SELECT string_agg(coalesce(subject, '-'), ',' ORDER BY id) FROM ai.ai_inferences";
        const string Items = "SELECT string_agg(subject || '|' || labelled_by, ',' ORDER BY id) FROM ai.ai_eval_items";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 33, CancellationToken.None)).Should().Equal(Migrations.Skip(33).Reverse());
        var post = Guid.NewGuid();
        await ExecuteAsync($"""
            CREATE SCHEMA ai;
            CREATE TABLE ai.ai_inferences (id integer PRIMARY KEY, subject varchar(256) NULL);
            CREATE TABLE ai.ai_eval_items (id integer PRIMARY KEY, subject varchar(256) NULL, labelled_by varchar(256) NULL);
            INSERT INTO ai.ai_inferences (id, subject) VALUES (1, 'harvest:post:{post:D}@3'), (2, 'harvest:capture:{post:D}'), (3, NULL);
            INSERT INTO ai.ai_eval_items (id, subject, labelled_by) VALUES (1, 'harvest:post:{post:D}', 'harvest:current-answer'), (2, 'other:1', 'operator');
            """);

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(33));
        (await ScalarAsync<string>(Subjects)).Should().Be($"scfd:post:{post:D}@3,scfd:capture:{post:D},-", "034 moves the post subjects and 036 the capture ones");
        (await ScalarAsync<string>(Items)).Should().Be($"scfd:post:{post:D}|scfd:current-answer,other:1|operator");

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 33, CancellationToken.None)).Should().Equal(Migrations.Skip(33).Reverse());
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
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 35, CancellationToken.None)).Should().Equal(Migrations.Skip(35).Reverse());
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
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(35));

        (await ScalarAsync<string>(Subjects)).Should().Be($"scfd:capture:{capture:D},scfd:post:{capture:D}@3,other:1,-");
        (await ScalarAsync<string>(Items)).Should().Be($"scfd:capture:{capture:D}|operator,other:1|operator");
        (await ScalarAsync<string>(Links)).Should().Be(newLinks, "only a whole #harvest-row- fragment moves, in the key and in the origin");
        (await ScalarAsync<string>(Discoveries)).Should().Be($"{newKey},{Olx}");
        (await ScalarAsync<string>(OffersNow)).Should().Be($"{newKey}-2|a,{Olx}|b,-|");
        (await ScalarAsync<string>(Payloads)).Should().Be($"{newKey},{Olx},-");
        (await ScalarAsync<bool>("SELECT count(DISTINCT external_key) = count(*) FROM scfd.post_links")).Should().BeTrue("the replace is one to one");

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 35, CancellationToken.None)).Should().Equal(Migrations.Skip(35).Reverse());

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
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 36, CancellationToken.None)).Should().Equal(Migrations.Skip(36).Reverse());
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
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(36));

        var bases = await ScalarAsync<string>(Bases);
        bases.Should().NotContain("classification").And.NotContain("verdict");
        bases.Should().Be("""{"type": "event", "title": "Show", "formatType": "runway", "fieldSources": {"title": {"rule": "t"}}}|"""
            + """{"type": "event", "title": "Fair"}|{"type": "event", "title": "Plain"}""",
            "an extract-event format becomes the event kind; a kind copied from the subject type goes with the verdict");
        (await ScalarAsync<string>(Provenance)).Should().Be($$"""{"title": "{{link}}"}|{"title": "{{link}}"}|{}""");
        (await ScalarAsync<string>(Readings)).Should().Be("""{"title": "Show"}|{"title": {"rule": "t"}}""");
        var payloads = await ScalarAsync<string>(Payloads);
        payloads.Should().NotContain("classification");
        payloads.Should().Contain("\"formatType\": \"runway\"").And.Contain("\"fieldSources\": {}");
        (await ScalarAsync<string>(Revisions)).Should().Be("created;extras,tags;;");

        var stripped = (bases, payloads);
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().BeEmpty();
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 36, CancellationToken.None)).Should().Equal(Migrations.Skip(36).Reverse());
        (await ScalarAsync<string>(Bases), await ScalarAsync<string>(Payloads)).Should().Be((Before106(bases), Before106(payloads)), "the verdicts cannot come back");
        static string Before106(string documents) => documents.Replace("\"type\":", "\"kind\":").Replace("\"formatType\":", "\"eventKind\":");
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(36));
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
            {{FixtureSource(source, "olx.uz")}}
            INSERT INTO scfd.pipelines(id,content_source_id,scope_key,status,state_since,created_at)
            VALUES('{{pipeline}}','{{source}}','*','active',now(),now());
            INSERT INTO scfd.runs(id,pipeline_id,type,trigger_type,scheduled_for,queued_at,status)
            VALUES('{{run}}','{{pipeline}}','post_content_processing','manual',now(),now(),'completed');
            INSERT INTO scfd.posts(id,kind,state_since,first_seen_at,last_updated_at,base,field_prov)
            VALUES('{{post}}','listing',now(),now(),now(),'{"title":"Flat"}','{}');
            INSERT INTO scfd.post_links(id,content_source_id,post_id,external_key,url,url_key,state_since,first_seen_at,last_updated_at)
            VALUES('{{link}}','{{source}}','{{post}}','flat','https://olx.uz/flat',decode(md5('flat'),'hex'),now(),now(),now());
            INSERT INTO scfd.processing_results(capture_id,processor,link_id,run_id,next_ready_at,processed_at,result)
            VALUES(gen_random_uuid(),'rental-terms','{{link}}','{{run}}','infinity',now(),'{}');
            """);

        (await ScalarAsync<string>(Definition)).Should().EndWith("ON scfd.processing_results USING btree (link_id)");
        (await ScalarAsync<bool>($"SELECT indisvalid FROM pg_index WHERE indexrelid = '{Index}'::regclass")).Should().BeTrue();

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 37, CancellationToken.None)).Should().Equal(Migrations.Skip(37).Reverse());
        (await ScalarAsync<string>(Definition)).Should().BeEmpty();
        (await ScalarAsync<long>("SELECT count(*) FROM scfd.processing_results")).Should().Be(1, "the rollback drops the index, never the results");

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(37));
        (await ScalarAsync<string>(Definition)).Should().EndWith("ON scfd.processing_results USING btree (link_id)");
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().BeEmpty();
    }

    [Fact]
    public async Task ApplyPending_ShouldCountDetailAttemptsFromZero_AndRollbackShouldMakeParkedDiscoveriesDueAgain()
    {
        const string Attempts = "SELECT string_agg(external_key || ':' || detail_state || ':' || detail_attempts, ',' ORDER BY external_key) FROM scfd.discoveries";
        const string Column = "table_name = 'scfd.discoveries' AND column_name = 'detail_attempts'";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 38, CancellationToken.None)).Should().Equal(Migrations.Skip(38).Reverse());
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

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(38));

        (await ScalarAsync<string>(Attempts)).Should().Be("a:failed:0,b:pending:0,c:captured:0", "existing failed rows start at 0");
        (await ColumnCountAsync($"{Column} AND data_type = 'integer' AND is_nullable = 'NO'")).Should().Be(1);
        (await ScalarAsync<string>("SELECT column_default FROM information_schema.columns WHERE table_schema = 'scfd' "
            + "AND table_name = 'discoveries' AND column_name = 'detail_attempts'")).Should().Be("0");

        await ExecuteAsync("UPDATE scfd.discoveries SET detail_attempts = 8, next_detail_at = 'infinity' WHERE external_key = 'a'");
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 38, CancellationToken.None)).Should().Equal(Migrations.Skip(38).Reverse());

        (await ColumnCountAsync(Column)).Should().Be(0);
        (await ScalarAsync<string>("SELECT string_agg(external_key || ':' || detail_state, ',' ORDER BY external_key) FROM scfd.discoveries"))
            .Should().Be("a:failed,b:pending,c:captured", "the rollback forgets the counts, never the discoveries");
        (await ScalarAsync<bool>("SELECT next_detail_at > now() AND next_detail_at < 'infinity' FROM scfd.discoveries WHERE external_key = 'a'"))
            .Should().BeTrue("older code never parks, so a parked discovery comes due again");

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(38));
        (await ScalarAsync<string>(Attempts)).Should().Be("a:failed:0,b:pending:0,c:captured:0");
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().BeEmpty();
    }

    [Fact]
    public async Task ApplyPending_ShouldWriteHostPauseReasonsAsSnakeCaseAndAiFailureReasonsAsCamelCase_AndRollbackShouldRestoreThem()
    {
        const string Hosts = "SELECT string_agg(host_key || ':' || coalesce(pause_reason, '-'), ',' ORDER BY host_key) FROM scfd.host_state";
        const string Errors = "SELECT string_agg(last_error, '|' ORDER BY length(last_error)) FROM scfd.post_work";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 39, CancellationToken.None)).Should().Equal(Migrations.Skip(39).Reverse());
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

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(39));

        (await ScalarAsync<string>(Hosts)).Should().Be("a.example:rate_limited,b.example:response_too_large,c.example:blocked,d.example:-");
        (await ScalarAsync<string>(Errors)).Should().Be("rateLimited|useCaseIncompatible|Provider said: bad-request",
            "only an exact reason changes; a message that holds one stays");

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 39, CancellationToken.None)).Should().Equal(Migrations.Skip(39).Reverse());

        (await ScalarAsync<string>(Hosts)).Should().Be("a.example:RateLimited,b.example:ResponseTooLarge,c.example:Blocked,d.example:-");
        (await ScalarAsync<string>(Errors)).Should().Be("rate-limited|use-case-incompatible|Provider said: bad-request");

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(39));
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

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 72, CancellationToken.None)).Should().Equal(Migrations.Skip(72).Reverse());
        (await ScalarAsync<string>(Column)).Should().Be("jsonb YES");

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(72));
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

        Unwrap(await Runner.ApplyPendingAsync("startup", CancellationToken.None)).Should().Equal(Migrations.Skip(32));

        (await ScalarAsync<bool>("SELECT to_regclass('public.harvest_migration_history') IS NULL AND to_regclass('public.harvest_migration_history_events') IS NULL"))
            .Should().BeTrue("the set's first run moves the former name's history");
        (await ScalarAsync<long>("SELECT count(*) FROM public.scfd_migration_history WHERE applied_by = 'harvest-era'")).Should().Be(32);
        (await ScalarAsync<long>("SELECT count(*) FROM public.scfd_migration_history WHERE applied_by = 'startup'")).Should().Be(Migrations.Count - 32);
        (await ScalarAsync<long>("SELECT count(*) FROM public.scfd_migration_history_events WHERE verb = 'rename'")).Should().Be(1);
        var status = Unwrap(await Runner.GetStatusAsync(CancellationToken.None));
        status.Applied.Select(migration => migration.Ordinal).Should().Equal(Ordinals);
        status.Pending.Should().BeEmpty();
        status.Drifted.Should().BeEmpty();
        (await HarvestNamesAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task ApplyPending_ShouldRenameTheEntityObjectsAndValuesToSubjects_AndRollbackShouldRestoreThem()
    {
        const string Left = "SELECT count(*) FROM pg_class WHERE relnamespace = 'scfd'::regnamespace AND relname ~ '(^|[^d])entit(y|ies)'";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 40, CancellationToken.None)).Should().Equal(Migrations.Skip(40).Reverse());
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

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(40));

        (await ScalarAsync<long>(Left)).Should().Be(0, "no table, sequence, index or constraint keeps the word");
        (await ScalarAsync<string>("SELECT type || '|' || (payload ? 'relatedSubjectId') FROM scfd.subject_events")).Should().Be("subject.merged|true");
        (await ScalarAsync<string>("SELECT string_agg(kind, ',') FROM scfd.post_work")).Should().Be("subject-resolve");
        (await ConstraintAsync("ck_subject_events_type")).Should().Contain("subject.split").And.NotContain("entity.");
        (await ScalarAsync<long>("SELECT count(*) FROM information_schema.columns WHERE table_schema = 'scfd' AND column_name ~ 'entity'")).Should().Be(0);

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 40, CancellationToken.None)).Should().Equal(Migrations.Skip(40).Reverse());

        (await ScalarAsync<string>("SELECT type || '|' || (payload ? 'relatedEntityId') FROM scfd.entity_events")).Should().Be("entity.merged|true");
        (await ScalarAsync<string>("SELECT string_agg(kind, ',') FROM scfd.post_work")).Should().Be("entity-resolve");
        (await ScalarAsync<long>("SELECT count(*) FROM pg_class WHERE relnamespace = 'scfd'::regnamespace AND relname ~ 'subject'")).Should().Be(0);
    }

    /// <summary>Applies 040 over rows an older writer left in a table's <c>error</c> column, then rolls back.</summary>
    /// <param name="table">The table in the schema scfd.</param>
    /// <param name="insert">The SQL that writes four rows: two kebab-case reasons, a message and no error.</param>
    private async Task AssertErrorReasonsRoundTripAsync(string table, string insert)
    {
        var errors = $"SELECT string_agg(coalesce(error, '-'), '|' ORDER BY length(coalesce(error, '-')), error) FROM scfd.{table}";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 39, CancellationToken.None)).Should().Equal(Migrations.Skip(39).Reverse());
        await ExecuteAsync(insert);

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(39));

        (await ScalarAsync<string>(errors)).Should().Be("-|schemaInvalid|budgetExhausted|Provider said: bad-request",
            "only an exact reason changes; a message that holds one stays");

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 39, CancellationToken.None)).Should().Equal(Migrations.Skip(39).Reverse());

        (await ScalarAsync<string>(errors)).Should().Be("-|schema-invalid|budget-exhausted|Provider said: bad-request");
    }

    [Fact]
    public async Task ApplyPending_ShouldTurnOffTheDeniedSourcesAndMoveTheTypes_AndRollbackShouldRestoreTheOldColumns()
    {
        const string publisher = "00000000-0000-7000-8000-00000000beef";
        const string sources = """SELECT string_agg(key || ':' || {type}::text{permission} || ':' || status::text, ',' ORDER BY key COLLATE "C") FROM scfd.post_sources""";
        const string catalog = """SELECT string_agg(key || ':' || is_turned_on::text, ',' ORDER BY key COLLATE "C") FROM scfd.catalog_sources""";
        const string pipelines = "SELECT string_agg(scope_key || ':' || status || ':' || coalesce(pause_reason_type, '-'), ',' ORDER BY scope_key) FROM scfd.pipelines";
        const string types = """
            SELECT string_agg(typname, ',' ORDER BY typname) FROM pg_type
            WHERE typnamespace = 'scfd'::regnamespace AND typname IN ('post_source_type', 'post_source_permission', 'platform_instance_type')
            """;
        static string Source(string key, string? catalogKey, string permission, string type, string status, string path = "/") => $"""
            INSERT INTO scfd.post_sources(id,state_since,created_at,catalog_key,post_publisher_id,permission,robots_policy_type,retention_class,capability_policy,status,model_processing_mode_type,is_declared,key,type,url,read_method,name)
            VALUES(gen_random_uuid(),now(),now(),{(catalogKey is null ? "NULL" : $"'{catalogKey}'")},'{publisher}','{permission}','obey','standard',jsonb_build_object(),'{status}','off',true,'{key}','{type}','https://{key.Replace('_', '-')}.example{path}','page','{key}');
            """;
        static string Pipeline(string scope, string source, string status, string? reason) => $"""
            INSERT INTO scfd.pipelines(id,post_source_id,scope_key,status,pause_reason_type,state_since,created_at)
            VALUES(gen_random_uuid(),(SELECT id FROM scfd.post_sources WHERE key = '{source}'),'{scope}','{status}',{(reason is null ? "NULL" : $"'{reason}'")},now(),now());
            """;
        static string Sources(bool atHead) => sources.Replace("{type}", atHead ? "platform_instance_type" : "type")
            .Replace("FROM scfd.post_sources", atHead ? "FROM scfd.content_source_settings s JOIN scfd.content_sources c ON c.id = s.content_source_id" : "FROM scfd.post_sources").Replace("{permission}", atHead ? "" : " || ':' || permission::text");
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 87, CancellationToken.None)).Should().Equal(Migrations.Skip(87).Reverse());
        await ExecuteAsync($"""
            INSERT INTO scfd.post_publishers(id,key,name,description,created_at,updated_at,is_registered,logo_file_id)
            VALUES('{publisher}','fixture','Fixture','A publisher.',now(),now(),true,gen_random_uuid());
            {Source("web_open", null, "open", "web", "active")}
            {Source("denied_catalog", "ocharo.denied", "denied", "web", "active")}
            {Source("denied_alone", null, "denied", "web", "active")}
            {Source("retired_denied", null, "denied", "x", "retired")}
            {Source("restricted_import", null, "restricted", "web", "active", ContentSourceImportConstants.Path)}
            {Source("open_catalog", "ocharo.open", "open", "telegram", "active")}
            INSERT INTO scfd.catalog_sources(key,is_turned_on,updated_by) VALUES('ocharo.denied',true,'operator'),('ocharo.open',true,'operator');
            {Pipeline("approval", "restricted_import", "pending_approval", null)}
            {Pipeline("permission", "denied_alone", "paused", "permission")}
            {Pipeline("running", "denied_alone", "active", null)}
            {Pipeline("operator", "open_catalog", "paused", "operator")}
            """);
        (await ColumnCountAsync("column_name = 'permission'")).Should().Be(3, "post_sources, host_state and host_policies hold one");
        (await ScalarAsync<string>(types)).Should().Be("post_source_permission,post_source_type");

        const string movedSources = "denied_alone:other:active,denied_catalog:other:active,open_catalog:telegram:active,"
            + "restricted_import:other:active,retired_denied:x:retired,web_open:other:active";
        const string movedPipelines = "approval:active:-,operator:paused:operator,permission:paused:operator,running:paused:operator";
        async Task ShouldHoldAtHead()
        {
            (await ScalarAsync<string>(Sources(atHead: true))).Should().Be(movedSources,
                "web is other; 114 makes the source 088 paused active again; a retired and an import source keep their status");
            (await ScalarAsync<string>(catalog)).Should().Be("ocharo.denied:false,ocharo.open:true", "only the denied source's entry turns off");
            (await ScalarAsync<string>(pipelines)).Should().Be(movedPipelines, "an approval pipeline is active; a permission pause is an operator pause; the denied source's pipeline stops with it");
            (await ColumnCountAsync("column_name = 'permission'")).Should().Be(0);
            (await ScalarAsync<string>(types)).Should().Be("platform_instance_type");
            (await ConstraintAsync("ck_pipelines_state")).Should().NotContain("pending_approval");
            (await ConstraintAsync("ck_pipelines_pause")).Should().NotContain("permission").And.Contain("operator");
        }

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(87));
        await ShouldHoldAtHead();
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 87, CancellationToken.None)).Should().Equal(Migrations.Skip(87).Reverse());

        (await ScalarAsync<string>(Sources(atHead: false))).Should().Be(
            "denied_alone:web:open:active,denied_catalog:web:open:active,open_catalog:telegram:open:active,"
            + "restricted_import:web:open:active,retired_denied:x:open:retired,web_open:web:open:active",
            "every source returns open, web returns as web, and the source 088 paused stays held by its pipelines alone");
        (await ScalarAsync<string>(catalog)).Should().Be("ocharo.denied:false,ocharo.open:true", "the entry 088 turned off stays off");
        (await ScalarAsync<string>(pipelines)).Should().Be(movedPipelines, "the pipelines 088 moved stay moved");
        (await ColumnCountAsync("column_name = 'permission'")).Should().Be(3);
        (await ScalarAsync<string>("SELECT string_agg(table_name || '.' || column_name || ':' || udt_name, ',' ORDER BY table_name) FROM information_schema.columns WHERE table_schema = 'scfd' AND column_name = 'permission'"))
            .Should().Be("host_policies.permission:text,host_state.permission:text,post_sources.permission:post_source_permission");
        (await ScalarAsync<string>("SELECT udt_name FROM information_schema.columns WHERE table_schema = 'scfd' AND table_name = 'post_sources' AND column_name = 'type'"))
            .Should().Be("post_source_type");
        (await ScalarAsync<string>(types)).Should().Be("post_source_permission,post_source_type");
        (await ConstraintAsync("ck_pipelines_state")).Should().Contain("pending_approval");
        (await ConstraintAsync("ck_pipelines_pause")).Should().Contain("permission");

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(87));
        await ShouldHoldAtHead();
    }

    [Fact]
    public async Task ApplyPending_ShouldMakeTheCategoryMemberUniquePerSource_AndRollbackShouldDropOnlyThatConstraint()
    {
        const string constraint = "ux_content_source_categories_source_external";
        const string rows = "SELECT string_agg(content_source_key || ':' || external_key || ':' || route, ',' ORDER BY route, content_source_key) FROM scfd.content_source_categories";
        const string count = $"SELECT count(*) FROM pg_constraint WHERE conname = '{constraint}'";
        static string Category(string source, string member, string route) => $"""
            INSERT INTO scfd.content_source_categories(id,content_source_key,external_key,route,created_at,updated_at)
            VALUES(gen_random_uuid(),'{source}','{member}','{route}',now(),now());
            """;
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 87, CancellationToken.None)).Should().Equal(Migrations.Skip(87).Reverse());
        await ExecuteAsync($"""
            {Category("olx", "cars", "/cars")}
            {Category("olx", "homes", "/homes")}
            {Category("other", "cars", "/cars")}
            """);
        const string seeded = "olx:cars:/cars,other:cars:/cars,olx:homes:/homes";

        (await ScalarAsync<long>(count)).Should().Be(1);
        (await ConstraintAsync(constraint)).Should().Be("UNIQUE (content_source_key, external_key)");
        await FailsAsync(Category("olx", "cars", "/cars-moved"), constraint);
        (await ScalarAsync<string>(rows)).Should().Be(seeded, "the refused insert left no row");

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 86, CancellationToken.None)).Should().Equal("087-content-source-category-member-identity");

        (await ScalarAsync<long>(count)).Should().Be(0, "the rollback drops the member constraint");
        (await ScalarAsync<long>("SELECT count(*) FROM pg_constraint WHERE conname = 'ux_content_source_categories_source_route'"))
            .Should().Be(1, "the route constraint from 086 stays");
        (await ScalarAsync<string>(rows)).Should().Be(seeded, "the rollback keeps the rows");
        await ExecuteAsync(Category("olx", "cars", "/cars-moved"));
        (await ScalarAsync<long>("SELECT count(*) FROM scfd.content_source_categories WHERE content_source_key = 'olx' AND external_key = 'cars'"))
            .Should().Be(2, "a duplicate member is allowed again");
    }

    [Fact]
    public async Task ContentSources_ShouldMoveTheIdentityAndRenameTheLegacyKeys_WhenApplied()
    {
        const string olx = "00000000-0000-0000-0000-0000000089b1";
        const string afisha = "00000000-0000-0000-0000-0000000089b2";
        const string olxPublisher = "00000000-0000-0000-0000-0000000089a1";
        const string afishaPublisher = "00000000-0000-0000-0000-0000000089a2";
        const string moved = "table_schema = 'scfd' AND table_name = 'post_sources' AND column_name IN "
            + "('key', 'platform_instance_type', 'url', 'read_method', 'name', 'post_publisher_id', 'is_declared')";
        const string tenant = "00000000-0000-0000-0000-0000000089c1";
        const string subscription = "00000000-0000-0000-0000-0000000089c2";
        const string untouched = "00000000-0000-0000-0000-0000000089c3";
        const string selectorBefore = """{"postSources":{"include":[{"postPublisherId":"p1","context":{"postPublisher":"olx","sourceName":"OLX"}},{"postPublisherId":"p2"}],"exclude":[{"postPublisherId":"p3","context":{"postPublisher":"afisha"}}]}}""";
        const string selectorAfter = """{"postSources":{"include":[{"postPublisherId":"p1","context":{"postPublisher":"olx_uz","sourceName":"OLX"}},{"postPublisherId":"p2"}],"exclude":[{"postPublisherId":"p3","context":{"postPublisher":"afisha"}}]}}""";
        const string contextBefore = """{"catalog":"marketplace","postPublisher":"olx"}""";
        const string contextAfter = """{"catalog":"marketplace","postPublisher":"olx_uz"}""";
        const string catalog = """SELECT string_agg(key, ',' ORDER BY key COLLATE "C") FROM scfd.catalog_sources""";
        var references = $"""
            SELECT string_agg(r, ',') FROM (
                SELECT (SELECT catalog_key FROM scfd.post_sources WHERE id = '{olx}') AS r
                UNION ALL SELECT (SELECT catalog_key FROM scfd.post_sources WHERE id = '{afisha}')
                UNION ALL SELECT (SELECT CASE selector WHEN '{selectorBefore}'::jsonb THEN 'before' WHEN '{selectorAfter}'::jsonb THEN 'after' END
                    FROM scfd.subscriptions WHERE id = '{subscription}')
                UNION ALL SELECT (SELECT CASE context WHEN '{contextBefore}'::jsonb THEN 'before' WHEN '{contextAfter}'::jsonb THEN 'after' END
                    FROM scfd.subscriptions WHERE id = '{subscription}')
                UNION ALL SELECT (SELECT CASE selector WHEN '{selectorBefore}'::jsonb THEN 'before' WHEN '{selectorAfter}'::jsonb THEN 'after' END
                    FROM scfd.subscription_selectors WHERE subscription_id = '{subscription}')
                UNION ALL SELECT (SELECT context ->> 'postPublisher' FROM scfd.subscriptions WHERE id = '{untouched}')) AS refs
            """;
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 88, CancellationToken.None)).Should().Equal(Migrations.Skip(88).Reverse());
        await ExecuteAsync($"""
            INSERT INTO scfd.content_publishers(id,key,name,description,created_at,updated_at,is_registered,logo_file_id) VALUES
                ('{olxPublisher}','olx','OLX','The OLX site.',now(),now(),true,gen_random_uuid()),
                ('{afishaPublisher}','afisha','Afisha','The Afisha site.',now(),now(),true,gen_random_uuid());
            INSERT INTO scfd.post_sources(id,robots_policy_type,retention_class,capability_policy,status,state_since,created_at,updated_at,
                post_publisher_id,name,model_processing_mode_type,is_declared,key,platform_instance_type,url,read_method,catalog_key) VALUES
                ('{olx}','obey','standard',jsonb_build_object(),'active',now(),now(),NULL,'{olxPublisher}','OLX','auto',true,'olx_website','other','https://www.olx.uz/','page','marketplace.olx'),
                ('{afisha}','obey','standard',jsonb_build_object(),'paused',now(),now(),now(),'{afishaPublisher}','Afisha fashion','off',false,'afisha_fashion','other','https://afisha.uz/fashion','sitemap','ocharo.afisha');
            INSERT INTO scfd.content_source_categories(id,content_source_key,external_key,route,created_at,updated_at) VALUES
                (gen_random_uuid(),'olx_website','cars','/cars',now(),now()),
                (gen_random_uuid(),'nobody','cars','/cars',now(),now());
            INSERT INTO scfd.catalog_sources(key,is_turned_on,updated_by) VALUES
                ('marketplace.olx',false,'operator'),('ocharo.hata',true,'operator'),('marketplace.joymee',false,'operator'),
                ('marketplace.joymee_uz',true,'operator'),('ocharo.afisha',true,'operator');
            INSERT INTO scfd.tenants(id,slug,name,created_at) VALUES('{tenant}','events','Events',now());
            INSERT INTO scfd.subscriptions(id,tenant_id,type,mode_type,name,selector,context,selector_version,created_at) VALUES
                ('{subscription}','{tenant}','selector','pull','olx-events','{selectorBefore}','{contextBefore}',1,now()),
                ('{untouched}','{tenant}','selector','pull','hata-events',jsonb_build_object(),jsonb_build_object('postPublisher','hata'),1,now());
            INSERT INTO scfd.subscription_selectors(subscription_id,version,selector,created_at) VALUES('{subscription}',1,'{selectorBefore}',now());
            """);

        // 089 is checked as it left the schema, before 090 renames the settings store and 092 drops the flag
        (await ApplyThroughAsync("089-content-sources")).Should().Equal(Migrations.Take(89).Skip(88));

        (await ScalarAsync<string>($"SELECT string_agg(id || ':' || key || ':' || content_publisher_id || ':' || content_publisher_key || ':' || name || ':' || url || ':' || is_registered, ',' ORDER BY id) FROM scfd.content_sources WHERE id IN ('{olx}','{afisha}')"))
            .Should().Be($"{olx}:olx_uz_website:{olxPublisher}:olx_uz:OLX:https://www.olx.uz/:true,{afisha}:afisha_website:{afishaPublisher}:afisha:Afisha fashion:https://afisha.uz/fashion:false",
                "the ids are kept, the legacy keys renamed and the publisher key follows its publisher");
        (await ScalarAsync<string>($"SELECT key FROM scfd.content_publishers WHERE id = '{olxPublisher}'")).Should().Be("olx_uz");
        (await ScalarAsync<long>($"SELECT count(*) FROM information_schema.columns WHERE {moved}")).Should().Be(0, "the identity columns moved");
        (await ScalarAsync<string>($"SELECT string_agg(id || ':' || status || ':' || model_processing_mode_type, ',' ORDER BY id) FROM scfd.post_sources WHERE id IN ('{olx}','{afisha}') AND updated_at IS NOT NULL"))
            .Should().Be($"{olx}:active:auto,{afisha}:paused:off", "the settings stay and updated_at is filled");
        (await ScalarAsync<string>("SELECT string_agg(content_source_key || ':' || content_source_id, ',') FROM scfd.content_source_categories"))
            .Should().Be($"olx_uz_website:{olx}", "a category follows its source's key and one with no source is deleted");
        (await ScalarAsync<string>(catalog)).Should().Be("marketplace.joymee,marketplace.joymee_uz,marketplace.olx_uz,ocharo.afisha,ocharo.hata_uz",
            "a legacy catalog key moves unless its declared key is taken");
        (await ScalarAsync<string>(references)).Should().Be("marketplace.olx_uz,ocharo.afisha,after,after,after,hata",
            "the source's catalog key and the postPublisher context follow the renamed publisher only");
        (await ConstraintAsync("fk_post_sources_content_source")).Should().Contain("FOREIGN KEY (id) REFERENCES").And.Contain("content_sources(id)");
        (await ConstraintAsync("fk_content_sources_content_publisher")).Should()
            .Contain("FOREIGN KEY (content_publisher_id, content_publisher_key) REFERENCES").And.Contain("content_publishers(id, key) ON UPDATE CASCADE");
        (await ConstraintAsync("fk_content_source_categories_content_source")).Should()
            .Contain("FOREIGN KEY (content_source_id, content_source_key) REFERENCES").And.Contain("content_sources(id, key) ON UPDATE CASCADE");
        (await ScalarAsync<long>("""
            SELECT count(*) FROM pg_constraint f
            JOIN pg_class target ON target.oid = f.confrelid
            WHERE f.connamespace = 'scfd'::regnamespace AND target.relnamespace = 'scfd'::regnamespace
              AND f.conname IN ('fk_post_sources_content_source','fk_content_sources_content_publisher','fk_content_source_categories_content_source')
            """)).Should().Be(3, "089 references only tables owned by the SCFD set");

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 88, CancellationToken.None)).Should().Equal(Migrations.Skip(88).Take(1));

        (await ScalarAsync<string>($"SELECT string_agg(id || ':' || key || ':' || post_publisher_id || ':' || name || ':' || url || ':' || is_declared, ',' ORDER BY id) FROM scfd.post_sources WHERE id IN ('{olx}','{afisha}')"))
            .Should().Be($"{olx}:olx_website:{olxPublisher}:OLX:https://www.olx.uz/:true,{afisha}:afisha_fashion:{afishaPublisher}:Afisha fashion:https://afisha.uz/fashion:false",
                "the rollback restores the columns and the legacy keys");
        (await ScalarAsync<string>($"SELECT key FROM scfd.content_publishers WHERE id = '{olxPublisher}'")).Should().Be("olx");
        (await ScalarAsync<long>("SELECT count(*) FROM pg_class WHERE relname = 'content_sources'")).Should().Be(0);
        (await ScalarAsync<long>("SELECT count(*) FROM information_schema.columns WHERE table_name = 'content_source_categories' AND column_name = 'content_source_id'")).Should().Be(0);
        (await ConstraintAsync("ux_post_sources_key")).Should().Be("UNIQUE (key)");
        (await ConstraintAsync("ux_post_sources_address")).Should().Be("UNIQUE (platform_instance_type, url)");
        (await ScalarAsync<string>("SELECT string_agg(content_source_key, ',') FROM scfd.content_source_categories")).Should().Be("olx_website");
        (await ScalarAsync<string>(catalog)).Should().Be("marketplace.joymee,marketplace.joymee_uz,marketplace.olx,ocharo.afisha,ocharo.hata",
            "the rollback reverts only the catalog keys 089 moved");
        (await ScalarAsync<string>(references)).Should().Be("marketplace.olx,ocharo.afisha,before,before,before,hata");

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(88));
    }

    [Fact]
    public async Task ContentSources_ShouldUndoOnlyRecordedRenames_WhenDeclaredKeysAlreadyExisted()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 88, CancellationToken.None)).Should().Equal(Migrations.Skip(88).Reverse());
        await ExecuteAsync("""
            INSERT INTO scfd.content_publishers(id,key,name,description,created_at,updated_at,is_registered,logo_file_id)
            SELECT gen_random_uuid(),key,key,'A publisher.',now(),now(),true,gen_random_uuid()
            FROM unnest(ARRAY['olx_uz','afisha','joymee','hata']) AS key;
            INSERT INTO scfd.post_sources(id,robots_policy_type,retention_class,capability_policy,status,state_since,created_at,
                post_publisher_id,name,model_processing_mode_type,is_declared,key,platform_instance_type,url,read_method)
            SELECT gen_random_uuid(),'obey','standard',jsonb_build_object(),'active',now(),now(),
                p.id,p.name,'off',true,v.key,'other','https://example.test/' || v.key,'page'
            FROM (VALUES ('olx_uz','olx_uz_website'),('afisha','afisha_exhibitions_ru')) AS v(publisher,key)
            JOIN scfd.content_publishers p ON p.key = v.publisher;
            INSERT INTO scfd.tenants(id,slug,name,created_at) VALUES('00000000-0000-0000-0000-0000000089d1','events','Events',now());
            INSERT INTO scfd.subscriptions(id,tenant_id,type,mode_type,name,selector,context,selector_version,created_at)
            VALUES('00000000-0000-0000-0000-0000000089d2','00000000-0000-0000-0000-0000000089d1','selector','pull','joymee-events',
                jsonb_build_object(),jsonb_build_object('postPublisher','joymee'),1,now());
            """);
        const string context = "SELECT context ->> 'postPublisher' FROM scfd.subscriptions";

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(88));
        // 089 is checked as it left the schema, before 090 renames the settings store
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 89, CancellationToken.None)).Should().Equal(Migrations.Skip(89).Reverse());
        await ExecuteAsync(MigrationSql("089-content-sources", "Apply"));
        (await ScalarAsync<string>("SELECT string_agg(target || ':' || old_key, ',' ORDER BY target, old_key) FROM scfd.content_key_rewrites"))
            .Should().Be("publisher:hata,publisher:joymee,source:afisha_exhibitions_ru,subscription_context:joymee");
        (await ScalarAsync<string>(context)).Should().Be("joymee_uz");
        await ExecuteAsync("""
            UPDATE scfd.content_publishers SET key='edited' WHERE key='hata_uz';
            INSERT INTO scfd.content_publishers(id,key,name,description,created_at,updated_at,is_registered,logo_file_id)
            VALUES(gen_random_uuid(),'joymee','Another publisher','A publisher.',now(),now(),true,gen_random_uuid());
            """);

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 88, CancellationToken.None)).Should().Equal(Migrations.Skip(88).Take(1));

        (await ScalarAsync<string>("SELECT string_agg(key, ',' ORDER BY key) FROM scfd.content_publishers"))
            .Should().Be("afisha,edited,joymee,joymee_uz,olx_uz");
        (await ScalarAsync<string>("SELECT string_agg(key, ',' ORDER BY key) FROM scfd.post_sources"))
            .Should().Be("afisha_exhibitions_ru,olx_uz_website");
        (await ScalarAsync<string>(context)).Should().Be("joymee_uz", "a context reverts only with its publisher's key");
        (await ScalarAsync<bool>("SELECT to_regclass('scfd.content_key_rewrites') IS NULL")).Should().BeTrue();
    }

    [Fact]
    public async Task ContentSourceRename_ShouldKeyTheSettingsByTheContentSource_WhenApplied()
    {
        const string publisher = "00000000-0000-0000-0000-0000000090a1";
        const string source = "00000000-0000-0000-0000-0000000090b1";
        const string pipeline = "00000000-0000-0000-0000-0000000090c1";
        const string tenant = "00000000-0000-0000-0000-0000000090d1";
        const string subscription = "00000000-0000-0000-0000-0000000090d2";
        const string selectorBefore = """{"postSources":{"include":[{"postPublisherId":"p1","postSourceId":"s1","context":{"postPublisher":"olx_uz"}}],"exclude":[]}}""";
        const string selectorAfter = """{"contentSources":{"include":[{"contentPublisherId":"p1","contentSourceId":"s1","context":{"contentPublisher":"olx_uz"}}],"exclude":[]}}""";
        const string contextBefore = """{"catalog":"marketplace","postPublisher":"olx_uz","note":"postPublisher"}""";
        const string contextAfter = """{"catalog":"marketplace","contentPublisher":"olx_uz","note":"postPublisher"}""";
        var documents = $"""
            SELECT (SELECT CASE WHEN selector = '{selectorBefore}'::jsonb AND context = '{contextBefore}'::jsonb THEN 'before'
                                WHEN selector = '{selectorAfter}'::jsonb AND context = '{contextAfter}'::jsonb THEN 'after' END
                    FROM scfd.subscriptions WHERE id = '{subscription}')
                || ',' || (SELECT CASE selector WHEN '{selectorBefore}'::jsonb THEN 'before' WHEN '{selectorAfter}'::jsonb THEN 'after' END
                    FROM scfd.subscription_selectors WHERE subscription_id = '{subscription}')
            """;
        const string leftovers = """
            SELECT (SELECT count(*) FROM pg_constraint WHERE connamespace = 'scfd'::regnamespace AND conname ~ 'post_source')
                + (SELECT count(*) FROM pg_class WHERE relnamespace = 'scfd'::regnamespace AND relname ~ 'post_source')
                + (SELECT count(*) FROM pg_type WHERE typnamespace = 'scfd'::regnamespace AND typname ~ 'post_source')
                + (SELECT count(*) FROM information_schema.columns WHERE table_schema = 'scfd' AND column_name ~ 'post_source')
            """;
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 89, CancellationToken.None)).Should().Equal(Migrations.Skip(89).Reverse());
        await ExecuteAsync($"""
            INSERT INTO scfd.content_publishers(id,key,name,description,created_at,updated_at,is_registered,logo_file_id)
                VALUES ('{publisher}','olx_uz','OLX','The OLX site.',now(),now(),true,gen_random_uuid());
            INSERT INTO scfd.content_sources(id,key,name,content_publisher_id,content_publisher_key,platform_instance_type,url,read_method,
                is_registered,created_at,updated_at)
                VALUES ('{source}','olx_uz_website','OLX','{publisher}','olx_uz','other','https://www.olx.uz/','page',true,now(),now());
            INSERT INTO scfd.post_sources(id,robots_policy_type,retention_class,capability_policy,status,state_since,created_at,updated_at,
                model_processing_mode_type,catalog_key)
                VALUES ('{source}','obey','standard',jsonb_build_object(),'unavailable',now(),now(),now(),'auto','marketplace.olx_uz');
            INSERT INTO scfd.pipelines(id,post_source_id,scope_key,status,state_since,created_at)
                VALUES ('{pipeline}','{source}','default','active',now(),now());
            INSERT INTO scfd.tenants(id,slug,name,created_at) VALUES('{tenant}','events','Events',now());
            INSERT INTO scfd.subscriptions(id,tenant_id,type,mode_type,name,selector,context,selector_version,created_at)
                VALUES ('{subscription}','{tenant}','selector','pull','olx-events','{selectorBefore}','{contextBefore}',1,now());
            INSERT INTO scfd.subscription_selectors(subscription_id,version,selector,created_at) VALUES('{subscription}',1,'{selectorBefore}',now());
            """);
        const string settings = "SELECT string_agg(content_source_id || ':' || status || ':' || catalog_key, ',') FROM scfd.content_source_settings";

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(89));

        (await ScalarAsync<string>(settings)).Should().Be($"{source}:unavailable:marketplace.olx_uz", "the settings stay keyed by the source id");
        var id = await ScalarAsync<string>("SELECT id::text FROM scfd.content_source_settings WHERE uuid_extract_version(id) = 7 AND id <> content_source_id");
        id.Should().NotBeNullOrEmpty("each settings row takes a UUID v7 of its own");
        (await ScalarAsync<string>($"SELECT content_source_id::text FROM scfd.pipelines WHERE id = '{pipeline}'")).Should().Be(source);
        (await ConstraintAsync("pk_content_source_settings")).Should().Be("PRIMARY KEY (id)");
        (await ConstraintAsync("ux_content_source_settings_content_source")).Should().Be("UNIQUE (content_source_id)");
        (await ConstraintAsync("fk_content_source_settings_content_source")).Should().Contain("FOREIGN KEY (content_source_id) REFERENCES").And.EndWith("content_sources(id)");
        (await ConstraintAsync("fk_pipelines_content_source")).Should().Contain("FOREIGN KEY (content_source_id) REFERENCES").And.EndWith("content_sources(id)");
        (await ConstraintAsync("source_assets_content_source_id_fkey")).Should().Contain("content_sources(id) ON DELETE CASCADE");
        (await ScalarAsync<long>(leftovers)).Should().Be(0, "every name follows the rename");
        (await ScalarAsync<string>(documents)).Should().Be("after,after", "the keys move and a string value stays");
        await FailsAsync($"""
            INSERT INTO scfd.content_source_settings(id,content_source_id,robots_policy_type,retention_class,capability_policy,status,
                state_since,created_at,updated_at,model_processing_mode_type)
            VALUES (uuidv7(),'{source}','obey','standard',jsonb_build_object(),'active',now(),now(),now(),'auto')
            """, "ux_content_source_settings_content_source");
        await ExecuteAsync(MigrationSql("090-content-source-rename", "Apply"));
        (await ScalarAsync<string>("SELECT id::text FROM scfd.content_source_settings")).Should().Be(id, "a rerun changes nothing");

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 89, CancellationToken.None)).Should().Equal(Migrations.Skip(89).Reverse());

        (await ScalarAsync<string>("SELECT string_agg(id || ':' || status || ':' || catalog_key, ',') FROM scfd.post_sources"))
            .Should().Be($"{source}:unavailable:marketplace.olx_uz", "the rollback keys the settings by the source id again");
        (await ScalarAsync<string>($"SELECT post_source_id::text FROM scfd.pipelines WHERE id = '{pipeline}'")).Should().Be(source);
        (await ConstraintAsync("pk_post_sources")).Should().Be("PRIMARY KEY (id)");
        (await ConstraintAsync("fk_post_sources_content_source")).Should().Contain("FOREIGN KEY (id) REFERENCES").And.EndWith("content_sources(id)");
        (await ConstraintAsync("fk_pipelines_post_source")).Should().Contain("FOREIGN KEY (post_source_id) REFERENCES").And.EndWith("post_sources(id)");
        (await ScalarAsync<long>("SELECT count(*) FROM pg_type WHERE typnamespace = 'scfd'::regnamespace AND typname IN ('post_source_status','post_source_read_method')"))
            .Should().Be(2);
        (await ScalarAsync<string>(documents)).Should().Be("before,before");
        await ExecuteAsync(MigrationSql("090-content-source-rename", "Rollback"));
        (await ScalarAsync<string>(documents)).Should().Be("before,before", "a rerun of the rollback changes nothing");

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(89));
    }

    [Fact]
    public async Task RobotsPerOrigin_ShouldReplaceTheHostsOneAnswer_KeepingItsRow_AndRollBackToEmptyColumns()
    {
        const string pace = "SELECT min_delay_ms FROM scfd.host_state WHERE host_key = 'slow.example'";
        const string former = "table_name = 'scfd.host_state' AND column_name IN ('robots_origin', 'robots_status', 'robots_body', 'robots_cached_at')";
        const string current = "table_name = 'scfd.host_state' AND column_name = 'robots'";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 101, CancellationToken.None)).Should().Equal(Migrations.Skip(101).Reverse());
        (await ColumnCountAsync(former)).Should().Be(4);
        await ExecuteAsync("""
            INSERT INTO scfd.host_state(host_key, min_delay_ms, robots_origin, robots_body, robots_status)
            VALUES ('slow.example', 15000, 'https://slow.example', 'User-agent: *', 200)
            """);

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(101));

        (await ColumnCountAsync(former)).Should().Be(0);
        (await ScalarAsync<int>(pace)).Should().Be(15000);
        (await ScalarAsync<string>("SELECT robots::text FROM scfd.host_state WHERE host_key = 'slow.example'"))
            .Should().Be("{}", "the answer of each origin is read again");
        await ExecuteAsync(MigrationSql("102-robots-per-origin", "Apply"));

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 101, CancellationToken.None));

        (await ColumnCountAsync(current)).Should().Be(0);
        (await ColumnCountAsync(former)).Should().Be(4);
        (await ScalarAsync<int>(pace)).Should().Be(15000);
        await ExecuteAsync(MigrationSql("102-robots-per-origin", "Rollback"));
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
    }

    [Fact]
    public async Task LinkLastRead_ShouldStartAtTheNewestChangedCapture_AndRollbackShouldKeepTheSchedule()
    {
        const string Reads = "SELECT string_agg(l.external_key || ':' || coalesce((GREATEST(s.last_read_at, l.latest_captured_at) AT TIME ZONE 'UTC')::text, 'none'), ',' ORDER BY l.external_key) "
            + "FROM scfd.post_links l JOIN scfd.link_schedule s ON s.link_id = l.id";
        const string Seen = "SELECT string_agg(coalesce((last_seen_at AT TIME ZONE 'UTC')::text, 'none'), ',' ORDER BY last_seen_at) FROM scfd.link_schedule";
        await ApplyThroughAsync("094-link-last-read");
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 93, CancellationToken.None)).Should().Equal("094-link-last-read");
        (await ColumnCountAsync("table_name = 'scfd.link_schedule' AND column_name = 'last_read_at'")).Should().Be(0);
        Guid publisher = Guid.NewGuid(), source = Guid.NewGuid(), post = Guid.NewGuid(), read = Guid.NewGuid(), unread = Guid.NewGuid();
        // The first link was captured at ten and seen by a check at noon; the second has no capture.
        await ExecuteAsync($$"""
            INSERT INTO scfd.content_publishers(id,key,name,description,created_at,updated_at,logo_file_id)
            VALUES('{{publisher}}','olx','OLX','A publisher.',now(),now(),gen_random_uuid());
            INSERT INTO scfd.content_sources(id,key,name,content_publisher_id,content_publisher_key,platform_instance_type,url,read_method,created_at,updated_at)
            VALUES('{{source}}','olx_website','OLX','{{publisher}}','olx','other','https://olx.uz/','page',now(),now());
            INSERT INTO scfd.posts(id,kind,state_since,first_seen_at,last_updated_at,base,field_prov)
            VALUES('{{post}}','listing',now(),now(),now(),'{"title":"Flat"}','{}');
            INSERT INTO scfd.post_links(id,content_source_id,post_id,external_key,url,url_key,state_since,first_seen_at,last_updated_at,latest_captured_at)
            VALUES('{{read}}','{{source}}','{{post}}','read','https://olx.uz/read',decode(md5('read'),'hex'),now(),now(),now(),'2026-12-01 10:00:00.123456Z'),
                  ('{{unread}}','{{source}}','{{post}}','unread','https://olx.uz/unread',decode(md5('unread'),'hex'),now(),now(),now(),NULL);
            INSERT INTO scfd.link_schedule(link_id,last_seen_at,last_checked_at)
            VALUES('{{read}}','2026-12-01 12:00:00Z','2026-12-01 12:00:00Z'),('{{unread}}',NULL,NULL);
            """);

        (await ApplyThroughAsync("094-link-last-read")).Should().Equal("094-link-last-read");

        (await ScalarAsync<string>(Reads)).Should().Be("read:2026-12-01 10:00:00.123456,unread:none", "a check read no text");
        await ExecuteAsync("UPDATE scfd.link_schedule SET last_read_at = '2026-12-02 10:00:00Z' WHERE last_seen_at IS NOT NULL");
        await ExecuteAsync(MigrationSql("094-link-last-read", "Apply"));
        (await ScalarAsync<string>(Reads)).Should().Be("read:2026-12-02 10:00:00,unread:none", "a rerun keeps a later read");

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 93, CancellationToken.None)).Should().Equal("094-link-last-read");
        await ExecuteAsync(MigrationSql("094-link-last-read", "Rollback"));
        (await ScalarAsync<string>(Seen)).Should().Be("2026-12-01 12:00:00,none");
        (await ApplyThroughAsync("094-link-last-read")).Should().Equal("094-link-last-read");
    }

    [Fact]
    public async Task CategoryRoutes_ShouldBeDeferredOnlyAfter091_AndMemberIdentityShouldStayImmediate()
    {
        const string route = "ux_content_source_categories_source_route";
        const string member = "ux_content_source_categories_source_external";
        const string rows = "SELECT string_agg(external_key || ' ' || route, ',' ORDER BY external_key) FROM scfd.content_source_categories";
        const string swap = "UPDATE scfd.content_source_categories SET route = '/b/' WHERE external_key = 'a'; "
            + "UPDATE scfd.content_source_categories SET route = '/a/' WHERE external_key = 'b'";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        (await ConstraintAsync(route)).Should().Be("UNIQUE (content_source_key, route) DEFERRABLE INITIALLY DEFERRED");
        (await ConstraintAsync(member)).Should().Be("UNIQUE (content_source_key, external_key)");
        await ExecuteAsync($$"""
            {{FixturePublisher}}
            {{FixtureSource(Guid.Parse("00000000-0000-7000-8000-000000000091"), "swap.example")}}
            INSERT INTO scfd.content_source_categories(id,content_source_id,content_source_key,external_key,route,created_at,updated_at)
            SELECT gen_random_uuid(),id,key,part,'/' || part || '/',now(),now() FROM scfd.content_sources, unnest(ARRAY['a','b']) AS part;
            """);
        await ExecuteAsync(swap);

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 90, CancellationToken.None));
        (await ConstraintAsync(route)).Should().Be("UNIQUE (content_source_key, route)");
        (await ScalarAsync<string>(rows)).Should().Be("a /b/,b /a/", "the rows of a finished swap stand under the immediate constraint");
        await FailsAsync(swap.Replace("'/b/'", "'/a/'"), route);
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        (await ConstraintAsync(route)).Should().Be("UNIQUE (content_source_key, route) DEFERRABLE INITIALLY DEFERRED");
        (await ScalarAsync<string>(rows)).Should().Be("a /b/,b /a/");
    }

    [Fact]
    public async Task MigrateScfdOnStartup_ShouldApplyEveryVersion_WhenTheDatabaseIsFresh()
    {
        var applied = await services.MigrateScfdOnStartupAsync("boot");

        applied.Should().Equal(Migrations);
        var status = Unwrap(await Runner.GetStatusAsync(CancellationToken.None));
        status.Applied[^1].Ordinal.Should().Be(Ordinals.Last());
        status.Pending.Should().BeEmpty();
        status.Drifted.Should().BeEmpty();
        (await ColumnCountAsync(RegistrationFlags)).Should().Be(0);
    }

    [Fact]
    public async Task HostSourceAvailability_ShouldDropOnlyTheTwoFlags_AndRollBackEveryStandingRowAsRegistered()
    {
        const string flags = """
            SELECT string_agg(key || ':' || is_registered, ',' ORDER BY key COLLATE "C") FROM (
                SELECT key, is_registered FROM scfd.content_publishers
                UNION ALL SELECT key, is_registered FROM scfd.content_sources) AS standing
            """;
        const string defaults = """
            SELECT count(column_default) FROM information_schema.columns
            WHERE table_schema = 'scfd' AND table_name IN ('content_publishers', 'content_sources') AND column_name = 'is_registered'
            """;
        // PostgreSQL 18 and later list NOT NULL as a constraint too; those follow their column.
        const string constraints = """
            SELECT string_agg(concat_ws(' ', conrelid::regclass::text, conname, pg_get_constraintdef(oid), convalidated::text), ';'
                ORDER BY conrelid::regclass::text, conname)
            FROM pg_constraint WHERE connamespace = 'scfd'::regnamespace AND contype <> 'n'
            """;
        const string flagConstraints = """
            SELECT string_agg(conrelid::regclass::text || ' ' || conname, ',' ORDER BY conrelid::regclass::text)
            FROM pg_constraint WHERE connamespace = 'scfd'::regnamespace AND pg_get_constraintdef(oid) = 'NOT NULL is_registered'
            """;
        (await ApplyThroughAsync("091-category-route-transfers")).Should().Equal(Migrations.Take(91));
        await ExecuteAsync(FlaggedSourcesWithChildren);
        (await ScalarAsync<string>(flags)).Should().Be("kept:true,kept_website:true,retired:false,retired_website:false");
        var rows = await RowVersionsWithoutFlagsAsync();
        rows.Should().Contain(row => row.StartsWith("scfd.content_source_settings|"))
            .And.Contain(row => row.StartsWith("scfd.pipelines|"))
            .And.Contain(row => row.StartsWith("scfd.post_links|"))
            .And.Contain(row => row.StartsWith("scfd.content_source_categories|"));
        var standing = await ScalarAsync<string>(constraints);
        var flagged = await ScalarAsync<string>(flagConstraints);
        standing.Should().Contain("fk_content_sources_content_publisher").And.Contain("fk_content_source_categories_content_source")
            .And.Contain("fk_content_source_settings_content_source").And.Contain("fk_pipelines_content_source");

        (await ApplyThroughAsync("092-host-source-availability")).Should().Equal("092-host-source-availability");

        (await ColumnCountAsync(RegistrationFlags)).Should().Be(0);
        (await RowVersionsWithoutFlagsAsync()).Should().Equal(rows, "no row is rewritten and every other column keeps its value");
        (await ScalarAsync<string>(constraints)).Should().Be(standing);
        (await ScalarAsync<long>("SELECT count(*) FROM pg_constraint WHERE connamespace = 'scfd'::regnamespace AND contype = 'f' AND NOT convalidated"))
            .Should().Be(0);
        await ExecuteAsync(MigrationSql("092-host-source-availability", "Apply"));
        (await RowVersionsWithoutFlagsAsync()).Should().Equal(rows, "a second apply changes nothing");

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 91, CancellationToken.None)).Should().Equal("092-host-source-availability");

        (await ColumnCountAsync(RegistrationFlags + " AND data_type = 'boolean' AND is_nullable = 'NO'")).Should().Be(2);
        (await ScalarAsync<long>(defaults)).Should().Be(0);
        (await ScalarAsync<string>(flags)).Should().Be("kept:true,kept_website:true,retired:true,retired_website:true",
            "the former values are gone, so every standing row comes back registered");
        (await RowVersionsWithoutFlagsAsync()).Should().Equal(rows);
        (await ScalarAsync<string>(constraints)).Should().Be(standing);
        (await ScalarAsync<string>(flagConstraints)).Should().Be(flagged, "091 named the two before 092 dropped them");
        await ExecuteAsync(MigrationSql("092-host-source-availability", "Rollback"));
        (await ScalarAsync<long>(defaults)).Should().Be(0);
        (await RowVersionsWithoutFlagsAsync()).Should().Equal(rows, "a second rollback changes nothing");

        (await ApplyThroughAsync("092-host-source-availability")).Should().Equal("092-host-source-availability");

        (await ColumnCountAsync(RegistrationFlags)).Should().Be(0);
        (await RowVersionsWithoutFlagsAsync()).Should().Equal(rows);
        (await ScalarAsync<string>(constraints)).Should().Be(standing);
    }

    [Fact]
    public async Task ReadPathIndexes_ShouldHoldTheKeysTheReadsUse_AndRollBackToTheKeyOf042()
    {
        const string posts = "SELECT pg_get_indexdef('scfd.ix_posts_last_updated'::regclass)";
        const string offers = "SELECT pg_get_indexdef('scfd.ix_subject_relations_offer'::regclass)";
        const string built = "SELECT count(to_regclass(name)) FROM unnest(ARRAY['scfd.ix_posts_last_updated','scfd.ix_work_item_host_lane']) name";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));

        (await ScalarAsync<long>(built)).Should().Be(2);
        (await ScalarAsync<string>(posts)).Should().EndWith("(last_updated_at DESC, id DESC) WHERE (merged_into IS NULL)");
        (await ScalarAsync<string>(offers)).Should()
            .EndWith("(((offer ->> 'contentSourceId'::text)), ((offer ->> 'externalKey'::text))) WHERE (offer IS NOT NULL)");

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 92, CancellationToken.None));

        (await ScalarAsync<long>(built)).Should().Be(0);
        (await ScalarAsync<string>(offers)).Should()
            .EndWith("(((offer ->> 'sourceId'::text)), ((offer ->> 'externalKey'::text))) WHERE (offer IS NOT NULL)");
        await ExecuteAsync(MigrationSql("095-read-path-indexes", "Rollback"));
        (await ScalarAsync<long>(built)).Should().Be(0, "a second rollback changes nothing");
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(92));
    }

    [Fact]
    public async Task ReadListingByLink_ShouldTakeTheListingFromTheOfferIndex_WhenManyOffersStand()
    {
        const int offers = 3000;
        const string source = "00000000-0000-7000-8000-000000000095";
        static string Id(string key) => $"md5('{key}' || i)::uuid";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        await ExecuteAsync($$"""
            INSERT INTO scfd.posts(id,kind,state_since,first_seen_at,last_updated_at)
            SELECT {{Id("post")}},'listing',now(),now(),now() FROM generate_series(1,{{offers}}) i;
            INSERT INTO scfd.subjects(id,subject_type,name,name_key,first_seen_at,last_seen_at,created_at,updated_at)
            SELECT {{Id("subject")}},'listing','Flat ' || i,'flat ' || i,now(),now(),now(),now() FROM generate_series(1,{{offers}}) i;
            INSERT INTO scfd.subject_relations(post_id,subject_id,content_hash,use_case,role_type,offer,confidence,created_at,updated_at)
            SELECT {{Id("post")}},{{Id("subject")}},decode(repeat('01',32),'hex'),'extract-listing','announcement',
                jsonb_build_object('contentSourceId','{{source}}','externalKey','ad-' || i),1,now(),now() FROM generate_series(1,{{offers}}) i;
            ANALYZE scfd.posts, scfd.subjects, scfd.subject_relations;
            """);
        var expected = await ScalarAsync<Guid>("SELECT md5('subject7')::uuid");
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();

        // The server sends back the plan of the statement the repository itself runs.
        await using (var explain = new NpgsqlCommand("LOAD 'auto_explain'; SET LOCAL auto_explain.log_min_duration = 0; "
            + "SET LOCAL auto_explain.log_level = 'notice'", connection, transaction))
            await explain.ExecuteNonQueryAsync();
        var plans = new List<string>();
        connection.Notice += (_, received) => plans.Add(received.Notice.MessageText);

        var found = await PostgresSubjectRepository.ReadListingByLinkAsync(connection, transaction, Guid.Parse(source), "ad-7", Guid.NewGuid(), default);
        // The plan is sent when the statement's portal closes, which the commit does.
        await transaction.CommitAsync();

        found.Should().Be(expected);
        var plan = plans.Should().ContainSingle().Which;
        plan.Should().Contain("ix_subject_relations_offer").And.NotContain("Seq Scan on subject_relations");
        plan.Split('\n').Should().Contain(line => line.Contains("Index Cond:") && line.Contains("'contentSourceId'") && line.Contains("'externalKey'"),
            "the index 095 keyed for the lookup takes both keys of an offer:\n{0}", plan);
    }

    [Fact]
    public async Task PipelinePlanTargets_ShouldHoldEachTargetOncePerSource_AndRollBackToThePipelinesOf092()
    {
        const string pipelines = "SELECT string_agg((to_jsonb(p) - 'target_key' - 'plan')::text, ',' ORDER BY id) FROM scfd.pipelines p";
        const string plan = "'{\"key\":\"stalls\"}'";
        await ApplyThroughAsync("092-host-source-availability");
        await ExecuteAsync("""
            INSERT INTO scfd.content_publishers(id,key,name,description,created_at,updated_at,logo_file_id)
            VALUES('00000000-0000-7000-8000-0000000097a1','market','Market','A publisher.',now(),now(),gen_random_uuid());
            INSERT INTO scfd.content_sources(id,key,name,content_publisher_id,content_publisher_key,platform_instance_type,url,read_method,created_at,updated_at)
            SELECT gen_random_uuid(),name || '_site',name,'00000000-0000-7000-8000-0000000097a1','market','other','https://' || name || '.example/','page',now(),now()
            FROM unnest(ARRAY['first','second']) AS name;
            INSERT INTO scfd.pipelines(id,content_source_id,scope_key,status,state_since,created_at)
            SELECT gen_random_uuid(),s.id,scope,'active',now(),now() FROM scfd.content_sources s, unnest(ARRAY['a','b']) AS scope;
            """);
        var standing = await ScalarAsync<string>(pipelines);

        (await ApplyThroughAsync("097-pipeline-plan-targets")).Should().EndWith("097-pipeline-plan-targets");

        (await ScalarAsync<string>(pipelines)).Should().Be(standing, "a standing pipeline keeps every value");
        (await ScalarAsync<long>("SELECT count(*) FROM scfd.pipelines WHERE target_key IS NULL AND plan IS NULL")).Should().Be(4);
        await ExecuteAsync($"UPDATE scfd.pipelines SET target_key = 'stalls_2', plan = {plan} WHERE scope_key = 'a'");
        await FailsAsync($"UPDATE scfd.pipelines SET target_key = 'stalls_2', plan = {plan}", "ux_pipelines_content_source_target");
        foreach (var broken in new[] { $"'Stalls', plan = {plan}", $"'a-b', plan = {plan}", $"'', plan = {plan}", $"repeat('a', 65), plan = {plan}", "'stalls', plan = NULL", $"NULL, plan = {plan}" })
            await FailsAsync($"UPDATE scfd.pipelines SET target_key = {broken} WHERE scope_key = 'b'", "ck_pipelines_target");
        await ExecuteAsync(MigrationSql("097-pipeline-plan-targets", "Apply"));
        (await ScalarAsync<long>("SELECT count(*) FROM scfd.pipelines WHERE target_key = 'stalls_2'")).Should().Be(2, "a second apply changes nothing");

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 92, CancellationToken.None)).Should().Contain("097-pipeline-plan-targets");

        (await ColumnCountAsync("table_name = 'scfd.pipelines' AND column_name IN ('target_key', 'plan')")).Should().Be(0);
        (await ScalarAsync<string>(pipelines)).Should().Be(standing);
        await ExecuteAsync(MigrationSql("097-pipeline-plan-targets", "Rollback"));
        (await ApplyThroughAsync("097-pipeline-plan-targets")).Should().EndWith("097-pipeline-plan-targets");
    }

    [Fact]
    public async Task ScheduleTurnedOff_ShouldStampOnlyTheSchedulesAnOperatorTurnedOff_AndRollbackShouldKeepTheRows()
    {
        const string stamped = "SELECT string_agg(type || ':' || coalesce((turned_off_at AT TIME ZONE 'UTC')::text, 'none'), ',' ORDER BY pipeline_id, type) FROM scfd.schedules";
        const string rows = "SELECT string_agg((to_jsonb(s) - 'turned_off_at')::text, ',' ORDER BY id) FROM scfd.schedules s";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 97, CancellationToken.None)).Should().Contain("098-schedule-turned-off");
        // The first pipeline was switched by hand; the second went off by itself after failed runs; the third holds a cron
        // the scheduler could not read, so it stopped the schedule and left its slot in place.
        await ExecuteAsync("""
            INSERT INTO scfd.content_publishers(id,key,name,description,created_at,updated_at,logo_file_id)
            VALUES('00000000-0000-7000-8000-0000000098a1','market','Market','A publisher.',now(),now(),gen_random_uuid());
            INSERT INTO scfd.content_sources(id,key,name,content_publisher_id,content_publisher_key,platform_instance_type,url,read_method,created_at,updated_at)
            VALUES('00000000-0000-7000-8000-0000000098b1','market_site','Market','00000000-0000-7000-8000-0000000098a1','market','other','https://market.example/','page',now(),now());
            INSERT INTO scfd.pipelines(id,content_source_id,scope_key,status,state_since,created_at,auto_off_at)
            VALUES('00000000-0000-7000-8000-0000000098c1','00000000-0000-7000-8000-0000000098b1','a','active',now(),now(),NULL),
                  ('00000000-0000-7000-8000-0000000098c2','00000000-0000-7000-8000-0000000098b1','b','active',now(),now(),now()),
                  ('00000000-0000-7000-8000-0000000098c3','00000000-0000-7000-8000-0000000098b1','c','active',now(),now(),NULL);
            INSERT INTO scfd.schedules(id,pipeline_id,type,mode_type,every_interval,time_zone,is_enabled,last_queued_at,created_at)
            VALUES(gen_random_uuid(),'00000000-0000-7000-8000-0000000098c1','capture','interval','2 hours','Asia/Tashkent',false,'2026-12-01 10:00:00Z',now()),
                  (gen_random_uuid(),'00000000-0000-7000-8000-0000000098c1','check','interval','1 day','Asia/Tashkent',false,NULL,now()),
                  (gen_random_uuid(),'00000000-0000-7000-8000-0000000098c1','refresh','interval','1 day','Asia/Tashkent',true,'2026-12-01 11:00:00Z',now()),
                  (gen_random_uuid(),'00000000-0000-7000-8000-0000000098c2','capture','interval','2 hours','Asia/Tashkent',false,'2026-12-01 12:00:00Z',now());
            INSERT INTO scfd.schedules(id,pipeline_id,type,mode_type,cron,time_zone,is_enabled,last_queued_at,next_due_at,created_at)
            VALUES(gen_random_uuid(),'00000000-0000-7000-8000-0000000098c3','capture','cron','not a cron','Asia/Tashkent',false,'2026-12-01 13:00:00Z','2026-12-01 14:00:00Z',now());
            """);
        var standing = await ScalarAsync<string>(rows);

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Contain("098-schedule-turned-off");

        const string expected = "capture:2026-12-01 10:00:00,check:none,refresh:none,capture:none,capture:none";
        (await ScalarAsync<string>(stamped)).Should().Be(expected, "a row that never ran, is on, went off by itself or was stopped for its cron was turned off by nobody");
        (await ScalarAsync<string>(rows)).Should().Be(standing);
        await ExecuteAsync(MigrationSql("098-schedule-turned-off", "Apply"));
        (await ScalarAsync<string>(stamped)).Should().Be(expected, "a second apply changes nothing");

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 97, CancellationToken.None)).Should().Contain("098-schedule-turned-off");
        await ExecuteAsync(MigrationSql("098-schedule-turned-off", "Rollback"));
        (await ColumnCountAsync("table_name = 'scfd.schedules' AND column_name = 'turned_off_at'")).Should().Be(0);
        (await ScalarAsync<string>(rows)).Should().Be(standing);
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Contain("098-schedule-turned-off");
    }

    [Fact]
    public async Task WorkItemOpenIndex_ShouldHoldTheClaimOrder_AndReplaceAnUnfinishedBuild()
    {
        const string claimOrder = "SELECT pg_get_indexdef('scfd.ix_work_item_open'::regclass)";
        const string built = "SELECT count(to_regclass('scfd.ix_work_item_open'))";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 98, CancellationToken.None)).Should().Equal(Migrations.Skip(98).Reverse());
        (await ScalarAsync<long>(built)).Should().Be(0);
        await ExecuteAsync(MigrationSql("099-work-item-open-index", "Rollback"));
        // An index of the same name stands in for a concurrent build that was cut short.
        await ExecuteAsync("CREATE INDEX ix_work_item_open ON scfd.work_item (id)");

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(98));

        (await ScalarAsync<string>(claimOrder)).Should().Contain("(priority DESC, due_at, id) WHERE").And.Contain("queued").And.Contain("running");
    }

    [Fact]
    public async Task PostYearIndex_ShouldHoldEveryPost_AndReplaceAnUnfinishedBuild()
    {
        const string name = "107-post-year-index";
        const string built = "SELECT count(to_regclass('scfd.ix_posts_year'))";
        var rolledBack = Migrations.SkipWhile(migration => migration != name).ToArray();
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 106, CancellationToken.None)).Should().Equal(rolledBack.Reverse());
        (await ScalarAsync<long>(built)).Should().Be(0);
        await ExecuteAsync(MigrationSql(name, "Rollback"));
        // An index of the same name stands in for a concurrent build that was cut short.
        await ExecuteAsync("CREATE INDEX ix_posts_year ON scfd.posts (id)");

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(rolledBack);

        (await ScalarAsync<bool>("SELECT indisvalid AND indpred IS NULL AND pg_get_indexdef(indexrelid) LIKE '%postedAt%' FROM pg_index WHERE indexrelid=to_regclass('scfd.ix_posts_year')"))
            .Should().BeTrue("a partial index would let every lookup of surviving posts start from all of them");
    }

    [Fact]
    public async Task SubjectNameIndex_ShouldBeDroppedAsUnused_AndRollBackToTheKeyOf014()
    {
        const string index = "SELECT indexdef FROM pg_indexes WHERE schemaname = 'scfd' AND indexname = 'ix_subjects_name_key'";
        await ApplyThroughAsync("107-post-year-index");
        var standing = await ScalarAsync<string>(index);
        standing.Should().Contain("gin_trgm_ops");

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(107));
        (await ScalarAsync<long>($"SELECT count(*) FROM ({index}) AS held")).Should().Be(0);
        await ExecuteAsync(MigrationSql("108-subject-name-index", "Apply"));

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 107, CancellationToken.None));
        (await ScalarAsync<string>(index)).Should().Be(standing);
        await ExecuteAsync(MigrationSql("108-subject-name-index", "Rollback"));
        (await ScalarAsync<string>(index)).Should().Be(standing, "a second rollback changes nothing");
    }

    [Fact]
    public async Task PostSearchTerms_ShouldHoldWhatEachSearchablePostIsFoundBy_AndFollowEachWrite()
    {
        const string index = "SELECT indexdef FROM pg_indexes WHERE schemaname = 'scfd' AND indexname = 'ix_posts_search_terms'";
        const string built = """
            SELECT array_remove(ARRAY[to_regclass('scfd.post_search_terms')::text, to_regproc('scfd.write_post_search_terms')::text,
                to_regproc('scfd.stated_listing')::text, (SELECT string_agg(tgname, ',') FROM pg_trigger WHERE tgname LIKE 'trg_posts%search_terms')], NULL)
            """;
        const string rows = """
            SELECT string_agg(right(post_id::text, 2) || ':' || coalesce(title, '-') || ':' || coalesce(listing_type, '-') || ':'
                || coalesce(array_to_string(transaction_types, '+'), '-') || ':' || (terms @@ 'дом'), ',' ORDER BY post_id) FROM scfd.post_search_terms
            """;
        const string post = "00000000-0000-7000-8000-0000000109";
        await ApplyThroughAsync("108-subject-name-index");
        var standing = await ScalarAsync<string>(index);
        await ExecuteAsync("""
            INSERT INTO scfd.posts(id,kind,status,state_since,first_seen_at,last_updated_at,purged_at,base)
            SELECT CAST('00000000-0000-7000-8000-0000000109' || n AS uuid),kind,status,now(),now(),now(),CASE WHEN n = 'a5' THEN now() END,CAST(base AS jsonb)
            FROM (VALUES
                ('a1','listing','live','{"title":" Уютный Дом ","extras":{"listing":{"schema":"wod.listing.v1","property":{"type":"house"},"offers":[{"transactionType":"sale"},{"transactionType":"rent"},{"transactionType":"odd"}]}}}'),
                ('a2','listing','live','{"title":"Квартира","text":"рядом дом","extras":{"source":{"schema":"birbir.ad.v1","fields":{"propertyType":"apartment","transactionType":"rent"}}}}'),
                ('a3','event','live','{"text":"концерт","extras":{"listing":{"schema":"other","property":{"type":"house"}}}}'),
                ('a4','listing','gone','{"title":"Ушедший дом"}'),
                ('a5','listing','live','{"title":"Стёртый дом"}'),
                ('a6','listing','live','{"title":"Слитый дом"}')) seed(n,kind,status,base);
            UPDATE scfd.posts SET merged_into = '00000000-0000-7000-8000-0000000109a1' WHERE id = '00000000-0000-7000-8000-0000000109a6';
            """);

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(108));

        const string filled = "a1:уютный дом:house:rent+sale:true,a2:квартира:apartment:rent:true,a3:-:-:-:false";
        (await ScalarAsync<string>(rows)).Should().Be(filled, "a search returns neither a gone, a purged nor a merged post");
        (await ScalarAsync<long>($"SELECT count(*) FROM ({index}) AS held")).Should().Be(0);
        await ExecuteAsync(MigrationSql("109-post-search-terms", "Apply").Replace("CONCURRENTLY ", "", StringComparison.Ordinal));
        (await ScalarAsync<string>(rows)).Should().Be(filled, "a second apply changes nothing");

        var version = await ScalarAsync<string>("SELECT string_agg(xmin::text, ',' ORDER BY post_id) FROM scfd.post_search_terms");
        await ExecuteAsync($"UPDATE scfd.posts SET base = jsonb_set(base, '{{media}}', '[]'), status = status, revision = revision + 1 WHERE id = '{post}a1'");
        (await ScalarAsync<string>("SELECT string_agg(xmin::text, ',' ORDER BY post_id) FROM scfd.post_search_terms"))
            .Should().Be(version, "a write that keeps the words leaves the row alone");
        await ExecuteAsync($$"""
            UPDATE scfd.posts SET status = 'gone' WHERE id = '{{post}}a1';
            UPDATE scfd.posts SET status = 'live' WHERE id = '{{post}}a4';
            UPDATE scfd.posts SET merged_into = NULL WHERE id = '{{post}}a6';
            UPDATE scfd.posts SET kind = 'event', base = jsonb_set(base, '{title}', '"Дом культуры"') WHERE id = '{{post}}a2';
            DELETE FROM scfd.posts WHERE id = '{{post}}a3';
            """);
        (await ScalarAsync<string>(rows)).Should().Be("a2:дом культуры:-:-:true,a4:ушедший дом:-:-:true,a6:слитый дом:-:-:true");

        const string posts = "SELECT string_agg((to_jsonb(p) - 'images_tx')::text, ',' ORDER BY id) FROM scfd.posts p";
        var held = await ScalarAsync<string>(posts);
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 108, CancellationToken.None)).Should().Equal(Migrations.Skip(108).Reverse());
        (await ScalarAsync<string[]>(built)).Should().BeEmpty();
        (await ScalarAsync<string>(index)).Should().Be(standing);
        (await ScalarAsync<string>(posts)).Should().Be(held, "the rollback keeps the posts");
        await ExecuteAsync(MigrationSql("109-post-search-terms", "Rollback"));
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(108));
        (await ScalarAsync<string>(rows)).Should().Be("a2:дом культуры:-:-:true,a4:ушедший дом:-:-:true,a6:слитый дом:-:-:true");
    }

    [Fact]
    public async Task PostSearchTerms_ShouldBeFilled_WhenAWriterOfAPostNotYetReadWritesOneThatWas()
    {
        const string rows = "SELECT string_agg(title, ',' ORDER BY post_id) FROM scfd.post_search_terms";
        const string post = "00000000-0000-7000-8000-0000000109";
        await ApplyThroughAsync("108-subject-name-index");
        await ExecuteAsync($$"""
            INSERT INTO scfd.posts(id,kind,status,state_since,first_seen_at,last_updated_at,base)
            SELECT CAST('{{post}}b' || n AS uuid),'listing','live',now(),now(),now(),jsonb_build_object('title','old ' || n) FROM generate_series(1,3) n
            """);
        string script = MigrationSql("109-post-search-terms", "Apply");
        int fill = script.IndexOf("INSERT INTO scfd.post_search_terms (post_id", StringComparison.Ordinal);
        await ExecuteAsync(script[..fill]);

        await using var writer = new NpgsqlConnection(connectionString);
        await writer.OpenAsync();
        await using var transaction = await writer.BeginTransactionAsync();
        await WriteAsync(2);
        var filling = FillAsync();
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (await ScalarAsync<long>("SELECT count(*) FROM pg_locks l JOIN pg_stat_activity a USING (pid) WHERE a.datname = current_database() AND NOT l.granted") == 0)
        {
            (DateTime.UtcNow < deadline).Should().BeTrue("the fill waits for the writer of the post in the middle");
            await Task.Delay(20);
        }
        // Whichever way the fill reads the posts, it has passed one of the two others.
        await WriteAsync(1);
        await WriteAsync(3);
        await transaction.CommitAsync();
        await filling.WaitAsync(TimeSpan.FromSeconds(30));

        (await ScalarAsync<string>(rows)).Should().Be("new 1,new 2,new 3");

        // As the runner does: each statement by itself.
        async Task FillAsync()
        {
            foreach (string statement in new SqlStatementParser().Parse(script[fill..]))
                await ExecuteAsync(statement);
        }

        async Task WriteAsync(int number)
        {
            await using var write = new NpgsqlCommand(
                $$"""UPDATE scfd.posts SET base = '{"title":"new {{number}}"}' WHERE id = '{{post}}b{{number}}'""", writer, transaction);
            await write.ExecuteNonQueryAsync();
        }
    }

    [Fact]
    public async Task PostSearchTerms_ShouldBeFilled_WhenAWriterOfALeftOutPostWritesAnother()
    {
        const string post = "00000000-0000-7000-8000-0000000109";
        await ApplyThroughAsync("108-subject-name-index");
        await ExecuteAsync($$"""
            INSERT INTO scfd.posts(id,kind,status,state_since,first_seen_at,last_updated_at,base)
            SELECT CAST('{{post}}b' || n AS uuid),'listing','live',now(),now(),now(),jsonb_build_object('title','old ' || n) FROM generate_series(1,3) n
            """);
        string script = MigrationSql("109-post-search-terms", "Apply");
        int fill = script.IndexOf("INSERT INTO scfd.post_search_terms (post_id", StringComparison.Ordinal);
        await ExecuteAsync(script[..fill]);
        var statements = new SqlStatementParser().Parse(script[fill..]);

        // Neither write gives its post a row: a page seen again changes no word.
        await using var first = new NpgsqlConnection(connectionString);
        await first.OpenAsync();
        await using var ended = await first.BeginTransactionAsync();
        await SeeAsync(first, ended, 1);
        await using var second = new NpgsqlConnection(connectionString);
        await second.OpenAsync();
        await using var open = await second.BeginTransactionAsync();
        await second.LockPostsAsync(open, CancellationToken.None);
        await SeeAsync(second, open, 3);
        await ExecuteAsync(statements[0]);
        (await ScalarAsync<string>("SELECT string_agg(title, ',') FROM scfd.post_search_terms")).Should().Be("old 2");
        await ended.CommitAsync();

        var filling = Task.Run(async () =>
        {
            foreach (string statement in statements.Skip(1))
                await ExecuteAsync(statement);
        });
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (await ScalarAsync<long>("SELECT count(*) FROM pg_locks l JOIN pg_stat_activity a USING (pid) WHERE a.datname = current_database() AND NOT l.granted") == 0)
        {
            (DateTime.UtcNow < deadline).Should().BeTrue("the fill waits for the writer");
            await Task.Delay(20);
        }
        await SeeAsync(second, open, 1);
        await open.CommitAsync();
        await filling.WaitAsync(TimeSpan.FromSeconds(30));

        (await ScalarAsync<string>("SELECT string_agg(title, ',' ORDER BY title) FROM scfd.post_search_terms")).Should().Be("old 1,old 2,old 3");

        static async Task SeeAsync(NpgsqlConnection writer, NpgsqlTransaction transaction, int number)
        {
            await using var write = new NpgsqlCommand($"UPDATE scfd.posts SET last_updated_at = now() WHERE id = '{post}b{number}'", writer, transaction);
            await write.ExecuteNonQueryAsync();
        }
    }

    [Fact]
    public async Task ImageQueueStamps_ShouldNameTheTransactionThatChangedAPostsImagesOrLinks_AndRollBackWithTheRowsKept()
    {
        const string post = "00000000-0000-7000-8000-0000000110a1", survivor = "00000000-0000-7000-8000-0000000110a2";
        const string source = "00000000-0000-7000-8000-0000000110b1", link = "00000000-0000-7000-8000-0000000110c1";
        const string rows = """
            SELECT (SELECT string_agg((to_jsonb(p) - 'images_tx')::text, ',' ORDER BY id) FROM scfd.posts p)
                || (SELECT string_agg((to_jsonb(l) - 'images_tx')::text, ',' ORDER BY id) FROM scfd.post_links l)
            """;
        await ApplyThroughAsync("108-subject-name-index");
        await ExecuteAsync(FixturePublisher + FixtureSource(Guid.Parse(source), "stamps.test") + $$"""
            INSERT INTO scfd.posts(id,kind,state_since,first_seen_at,last_updated_at,base)
            SELECT CAST(id AS uuid),'listing',now(),now(),now(),'{"title":"Ad","media":[{"type":"image","url":"https://stamps.test/1.jpg"}]}'
            FROM unnest(ARRAY['{{post}}','{{survivor}}']) id;
            INSERT INTO scfd.post_links(id,content_source_id,post_id,external_key,url,url_key,state_since,first_seen_at,last_updated_at)
            VALUES('{{link}}','{{source}}','{{post}}','one','https://stamps.test/one',decode(md5('one'),'hex'),now(),now(),now());
            """);
        var stood = await ScalarAsync<string>(rows);

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(108));

        (await ScalarAsync<string>(rows)).Should().Be(stood);
        (await StampedAsync("SELECT 1")).Should().Be("post -, link -", "no transaction since changed a row that stood");
        (await StampedAsync($"UPDATE scfd.posts SET base = jsonb_set(base, '{{title}}', '\"Other\"'), status = status, revision = 2 WHERE id = '{post}'"))
            .Should().Be("post -, link -", "the queue reads no title");
        (await StampedAsync($"UPDATE scfd.post_links SET latest_captured_at = now(), last_updated_at = now() WHERE id = '{link}'")).Should().Be("post -, link -");
        (await StampedAsync($"UPDATE scfd.posts SET base = jsonb_set(base, '{{media,0,url}}', '\"https://stamps.test/2.jpg\"') WHERE id = '{post}'"))
            .Should().Be("post now, link -");
        (await StampedAsync($"UPDATE scfd.post_links SET post_id = '{survivor}' WHERE id = '{link}'")).Should().Be("post before, link now");
        (await StampedAsync($"UPDATE scfd.posts SET status = 'gone' WHERE id = '{post}'")).Should().Be("post now, link before");
        (await StampedAsync($"UPDATE scfd.posts SET merged_into = '{survivor}' WHERE id = '{post}'")).Should().Be("post now, link before");
        (await ScalarAsync<long>("SELECT count(*) FROM pg_index WHERE indisvalid AND indexrelid IN (to_regclass('scfd.ix_posts_images_tx'), to_regclass('scfd.ix_post_links_images_tx'))"))
            .Should().Be(2);

        var written = await ScalarAsync<string>(rows);
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 109, CancellationToken.None)).Should().Equal(Migrations.Skip(109).Reverse());
        (await ScalarAsync<string>(rows)).Should().Be(written);
        (await ScalarAsync<long>("SELECT count(*) FROM information_schema.columns WHERE column_name = 'images_tx'")).Should().Be(0);
        await ExecuteAsync(MigrationSql("110-image-queue-stamps", "Rollback"));
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(109));

        // Whether the statement's own transaction stamped the post and the link, or one before it.
        async Task<string> StampedAsync(string sql)
        {
            await using var connection = new NpgsqlConnection(connectionString);
            await connection.OpenAsync();
            await using var transaction = await connection.BeginTransactionAsync();
            await using (var write = new NpgsqlCommand(sql, connection, transaction))
                await write.ExecuteNonQueryAsync();
            await using var read = new NpgsqlCommand($"""
                SELECT format('post %s, link %s',
                    CASE WHEN p.images_tx IS NULL THEN '-' WHEN p.images_tx = pg_current_xact_id() THEN 'now' ELSE 'before' END,
                    CASE WHEN l.images_tx IS NULL THEN '-' WHEN l.images_tx = pg_current_xact_id() THEN 'now' ELSE 'before' END)
                FROM scfd.posts p, scfd.post_links l WHERE p.id = '{post}' AND l.id = '{link}'
                """, connection, transaction);
            var stamped = (string)(await read.ExecuteScalarAsync())!;
            await transaction.CommitAsync();

            return stamped;
        }
    }

    [Fact]
    public async Task OverviewCountIndexes_ShouldReplaceTheLinksPostIndex_AndRollBackToTheKeyOf042()
    {
        const string name = "111-overview-count-indexes";
        const string indexes = """
            SELECT string_agg(indexdef, '; ' ORDER BY indexname) FROM pg_indexes WHERE schemaname = 'scfd'
                AND indexname IN ('ix_post_links_post', 'ix_post_links_post_content_source', 'ix_post_link_pipelines_first')
            """;
        await ApplyThroughAsync("110-image-queue-stamps");
        var standing = await ScalarAsync<string>(indexes);
        standing.Should().EndWith("ON scfd.post_links USING btree (post_id)");
        // An index of the same name stands in for a concurrent build that was cut short.
        await ExecuteAsync("CREATE INDEX ix_post_links_post_content_source ON scfd.post_links (id)");

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.SkipWhile(migration => migration != name));

        (await ScalarAsync<string>(indexes)).Should().Contain("(link_id, first_seen_at, pipeline_id)").And.Contain("(post_id, content_source_id)").And.NotContain("(post_id);");
        await ExecuteAsync(MigrationSql(name, "Rollback"));
        (await ScalarAsync<string>(indexes)).Should().Be(standing);
        await ExecuteAsync(MigrationSql(name, "Rollback"));
        (await ScalarAsync<string>(indexes)).Should().Be(standing, "a second rollback changes nothing");
    }

    [Fact]
    public async Task SourcePause_ShouldBecomeThePauseOfItsPipelines_AndRollBackWithEveryPipelineStillPaused()
    {
        const string name = "114-drop-source-pause";
        const string labels = "SELECT array_to_string(enum_range(NULL::scfd.content_source_status), ',')";
        const string sources = "SELECT string_agg(s.key || ':' || t.status, ',' ORDER BY s.key) FROM scfd.content_source_settings t JOIN scfd.content_sources s ON s.id = t.content_source_id";
        const string pipelines = "SELECT string_agg(scope_key || ':' || status || ':' || coalesce(pause_reason_type, '-'), ',' ORDER BY scope_key) FROM scfd.pipelines";
        const string schedules = "SELECT string_agg(xmin::text || is_enabled || next_due_at, ',' ORDER BY id) FROM scfd.schedules";
        const string moved = "held:active,live:active,lost:unavailable";
        const string paused = "held-budget:paused:budget_hard,held-off:paused:operator,held-on:paused:operator,held-proposed:proposed:-,live-on:active:-,lost-on:active:-";
        await ApplyThroughAsync(Migrations.TakeWhile(migration => migration != name).Last());
        await ExecuteAsync(FixturePublisher + """
            INSERT INTO scfd.content_sources(id,key,name,content_publisher_id,content_publisher_key,platform_instance_type,url,read_method,created_at,updated_at)
            SELECT gen_random_uuid(),key,key,'00000000-0000-7000-8000-00000000beef','fixture','other','https://' || key || '.example/','page',now(),now()
            FROM unnest(ARRAY['held','live','lost']) key;
            INSERT INTO scfd.content_source_settings(id,content_source_id,state_since,created_at,updated_at,robots_policy_type,retention_class,
                capability_policy,status,model_processing_mode_type)
            SELECT gen_random_uuid(),id,now() - interval '9 days',now(),now(),'obey','standard',jsonb_build_object(),
                (CASE key WHEN 'held' THEN 'paused' WHEN 'live' THEN 'active' ELSE 'unavailable' END)::scfd.content_source_status,'auto'
            FROM scfd.content_sources;
            INSERT INTO scfd.pipelines(id,content_source_id,scope_key,status,pause_reason_type,state_since,created_at)
            SELECT gen_random_uuid(),s.id,seed.scope_key,seed.status,seed.reason,now() - interval '9 days',now()
            FROM (VALUES ('held','held-on','active',NULL),('held','held-off','paused','operator'),('held','held-budget','paused','budget_hard'),
                ('held','held-proposed','proposed',NULL),('live','live-on','active',NULL),('lost','lost-on','active',NULL)) seed(source,scope_key,status,reason)
            JOIN scfd.content_sources s ON s.key = seed.source;
            INSERT INTO scfd.schedules(id,pipeline_id,type,mode_type,every_interval,time_zone,is_enabled,next_due_at,created_at)
            SELECT gen_random_uuid(),id,'capture','interval','2 hours','Asia/Tashkent',true,now(),now() FROM scfd.pipelines
            """);
        var due = await ScalarAsync<string>(schedules);

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.SkipWhile(migration => migration != name));

        (await ScalarAsync<string>(sources)).Should().Be(moved);
        (await ScalarAsync<string>(pipelines)).Should().Be(paused, "no pipeline of the source may start to collect, and the other sources keep theirs");
        (await ScalarAsync<long>("SELECT count(*) FROM scfd.pipelines WHERE state_since > now() - interval '1 day'")).Should().Be(1, "one pipeline changed");
        (await ScalarAsync<string>(schedules)).Should().Be(due, "a schedule is kept for the pipeline's return");
        (await ScalarAsync<string>(labels)).Should().Be("active,unavailable,preview_unavailable,quota_exhausted,retired");
        (await ScalarAsync<long>("SELECT count(*) FROM pg_type WHERE typname LIKE 'content_source_status%' AND typtype = 'e'")).Should().Be(1);
        const string versions = "SELECT string_agg(xmin::text, ',' ORDER BY id) FROM (SELECT id,xmin FROM scfd.pipelines UNION ALL SELECT id,xmin FROM scfd.content_source_settings) t";
        var written = await ScalarAsync<string>(versions);
        await ExecuteAsync(MigrationSql(name, "Apply"));
        (await ScalarAsync<string>(versions)).Should().Be(written, "a second run changes nothing");

        Unwrap(await Runner.RollbackAsync(targetOrdinal: Ordinals.TakeWhile(ordinal => ordinal < 114).Last(), CancellationToken.None));

        (await ScalarAsync<string>(labels)).Should().Be("active,paused,unavailable,preview_unavailable,quota_exhausted,retired");
        (await ScalarAsync<string>(sources)).Should().Be(moved, "which sources were paused is not kept");
        (await ScalarAsync<string>(pipelines)).Should().Be(paused, "the release before collects nothing more either");
        await ExecuteAsync(MigrationSql(name, "Rollback"));
        await ExecuteAsync("UPDATE scfd.content_source_settings SET status = 'paused' WHERE content_source_id = (SELECT id FROM scfd.content_sources WHERE key = 'live')");
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        (await ScalarAsync<string>(pipelines)).Should().Be(paused.Replace("live-on:active:-", "live-on:paused:operator", StringComparison.Ordinal), "an upgrade after a rollback does the same");
    }

    [Fact]
    public async Task ImageCutoff_ShouldStayOnlyInAStoreThatHoldsLinks_AndRollBackToTheServersTime()
    {
        const string name = "117-clock-times";
        const string policy = "SELECT concat_ws(' ', post_presets::text, coalesce(to_char(collect_after AT TIME ZONE 'UTC', 'YYYY-MM-DD'), 'none')) FROM scfd.source_image_policy";
        const string functions = "SELECT string_agg(pg_get_function_identity_arguments(oid), '; ' ORDER BY pronargs) FROM pg_proc WHERE proname = 'ensure_capture_partitions'";
        int before = Ordinals.TakeWhile(ordinal => ordinal < 117).Last();
        await ApplyThroughAsync(Migrations.TakeWhile(migration => migration != name).Last());
        await ExecuteAsync("UPDATE scfd.source_image_policy SET collect_after = '2026-11-01Z', post_presets = '{s2}'");

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().StartWith(name);

        (await ScalarAsync<string>(policy)).Should().Be("{s2} none", "no link has met the server's time, so the first host sets its own");
        (await ScalarAsync<string>(functions)).Should().Be("months_ahead integer; months_ahead integer, at_time timestamp with time zone");

        Unwrap(await Runner.RollbackAsync(targetOrdinal: before, CancellationToken.None));

        (await ScalarAsync<bool>("SELECT collect_after > now() - interval '1 hour' FROM scfd.source_image_policy"))
            .Should().BeTrue("the release before cannot read a missing time");
        (await ColumnCountAsync("table_name = 'scfd.source_image_policy' AND column_name = 'collect_after' AND is_nullable = 'NO'")).Should().Be(1);
        (await ScalarAsync<string>(functions)).Should().Be("months_ahead integer");
        await ExecuteAsync("""
            SET session_replication_role = replica;
            INSERT INTO scfd.post_links(id,content_source_id,post_id,external_key,url,url_key,state_since,first_seen_at,last_updated_at)
            VALUES(gen_random_uuid(),gen_random_uuid(),gen_random_uuid(),'a','https://example.uz/a',decode(md5('a'),'hex'),now(),now(),now());
            UPDATE scfd.source_image_policy SET collect_after = '2026-11-01Z'
            """);

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));

        (await ScalarAsync<string>(policy)).Should().Be("{s2} 2026-11-01", "a store that collected keeps the time it collects images from");
    }

    [Fact]
    public async Task ImageCutoff_ShouldRollBackToTheFirstPost_WhenPostsCameBeforeAHostSetIt()
    {
        await ApplyThroughAsync("117-clock-times");
        await ExecuteAsync("""
            SET session_replication_role = replica;
            INSERT INTO scfd.post_links(id,content_source_id,post_id,external_key,url,url_key,state_since,first_seen_at,last_updated_at)
            VALUES(gen_random_uuid(),gen_random_uuid(),gen_random_uuid(),'a','https://example.uz/a',decode(md5('a'),'hex'),now(),'2026-11-05Z',now())
            """);
        (await ScalarAsync<bool>("SELECT collect_after IS NULL FROM scfd.source_image_policy")).Should().BeTrue();

        Unwrap(await Runner.RollbackAsync(targetOrdinal: Ordinals.TakeWhile(ordinal => ordinal < 117).Last(), CancellationToken.None));

        (await ScalarAsync<bool>("SELECT collect_after = '2026-11-05Z' FROM scfd.source_image_policy"))
            .Should().BeTrue("the release before copies the images of what it collected while 117 was applied");
    }

    [Fact]
    public async Task RefusalTimes_ShouldStartUnknown_AndRollBackWithTheAttemptCountsKept()
    {
        const string columns = "table_name IN ('scfd.discoveries', 'scfd.host_lane') AND column_name IN ('refused_at', 'recovered_at')";
        const string counts = "SELECT string_agg(external_key || ':' || detail_state || ':' || detail_attempts, ',' ORDER BY external_key) FROM scfd.discoveries";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 99, CancellationToken.None)).Should().Equal(Migrations.Skip(99).Reverse());
        (await ColumnCountAsync(columns)).Should().Be(0);
        await ExecuteAsync("""
            SET session_replication_role = replica;
            INSERT INTO scfd.discoveries(id,content_source_id,external_key,url,first_seen_at,last_seen_at,next_detail_at,detail_state,detail_attempts)
            VALUES(gen_random_uuid(),gen_random_uuid(),'a','https://example.uz/a',now(),now(),now(),'failed',3);
            INSERT INTO scfd.host_lane(host_key,lane) VALUES('example.uz','default')
            """);

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(99));

        (await ColumnCountAsync(columns + " AND data_type = 'timestamp with time zone' AND is_nullable = 'YES'")).Should().Be(2);
        (await ScalarAsync<long>("SELECT (SELECT count(refused_at) FROM scfd.discoveries) + (SELECT count(recovered_at) FROM scfd.host_lane)")).Should().Be(0);
        await ExecuteAsync(MigrationSql("100-refusal-times", "Apply"));

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 99, CancellationToken.None));

        (await ColumnCountAsync(columns)).Should().Be(0);
        (await ScalarAsync<string>(counts)).Should().Be("a:failed:3");
        await ExecuteAsync(MigrationSql("100-refusal-times", "Rollback"));
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
    }

    [Fact]
    public async Task AiQueueReads_ShouldHashTheTextAndPricesAPostHoldsNow_AndRollBackToTheKeyOf012()
    {
        const string post = "00000000-0000-7000-8000-000000000099";
        const string due = "SELECT pg_get_indexdef('scfd.ix_post_work_due'::regclass)";
        const string hashed = "table_name = 'scfd.post_revisions' AND column_name IN ('content_hash', 'prices_hash')";
        // One letter per revision and hash: the post's own (P), another (x), none (-).
        const string hashes = """
            SELECT string_agg(
                CASE WHEN r.content_hash IS NULL THEN '-' WHEN r.content_hash = sha256(convert_to('Flat' || chr(31) || 'Two rooms.', 'UTF8')) THEN 'P' ELSE 'x' END ||
                CASE WHEN r.prices_hash IS NULL THEN '-' WHEN r.prices_hash = sha256(convert_to((p.base->'prices')::text, 'UTF8')) THEN 'P' ELSE 'x' END,
                ',' ORDER BY r.revision) FROM scfd.post_revisions r JOIN scfd.posts p ON p.id = r.post_id
            """;
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        (await ScalarAsync<string>(due)).Should().EndWith("(kind, not_before, post_id)");
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 100, CancellationToken.None)).Should().Equal(Migrations.Skip(100).Reverse());
        (await ScalarAsync<string>(due)).Should().EndWith("(kind, not_before)");
        (await ColumnCountAsync(hashed)).Should().Be(0);
        // The text came with the second revision, the price with the fourth, and tags alone with the third and the fifth.
        await ExecuteAsync($$"""
            INSERT INTO scfd.posts(id,kind,state_since,first_seen_at,last_updated_at,revision,base,field_prov)
            VALUES('{{post}}','listing',now(),now(),now(),5,'{"title":"Flat","text":"Two rooms.","prices":[{"amount":500}]}','{}');
            INSERT INTO scfd.post_revisions(post_id,revision,at,updated_fields) VALUES
                ('{{post}}',1,now(),ARRAY['created']),('{{post}}',2,now(),ARRAY['text']),('{{post}}',3,now(),ARRAY['tags']),
                ('{{post}}',4,now(),ARRAY['prices']),('{{post}}',5,now(),ARRAY['tags']);
            """);

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(100));

        (await ScalarAsync<string>(hashes)).Should().Be("--,P-,P-,PP,PP", "an older text or price is not known");
        await ExecuteAsync("UPDATE scfd.post_revisions SET content_hash = sha256('kept') WHERE revision = 5");
        await ExecuteAsync("UPDATE scfd.post_revisions SET content_hash = NULL, prices_hash = NULL WHERE revision = 4");
        foreach (string statement in MigrationSql("101-ai-queue-reads", "Apply").Split(";\n", StringSplitOptions.RemoveEmptyEntries))
            await ExecuteAsync(statement);
        (await ScalarAsync<string>(hashes)).Should().Be("--,P-,P-,PP,xP", "a rerun fills what is missing and keeps the rest");

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 100, CancellationToken.None));
        await ExecuteAsync(MigrationSql("101-ai-queue-reads", "Rollback"));
        (await ScalarAsync<long>("SELECT count(*) FROM scfd.post_revisions")).Should().Be(5, "the rollback keeps the revisions");
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(100));
    }

    [Fact]
    public async Task ScopeFirstSeen_ShouldTakeTheDiscoverysFirstSighting_AndRollBackToTheIndexOf008()
    {
        const string indexes = "SELECT string_agg(indexname, ',' ORDER BY indexname) FROM pg_indexes WHERE schemaname = 'scfd' AND tablename = 'discovery_scopes'";
        const string times = "SELECT string_agg((s.first_seen_at AT TIME ZONE 'UTC')::date::text, ',' ORDER BY s.first_seen_at) FROM scfd.discovery_scopes s";
        const string column = "table_name = 'scfd.discovery_scopes' AND column_name = 'first_seen_at'";
        const string scopes = "SELECT string_agg((to_jsonb(s) - 'first_seen_at' - 'section_url')::text, ',' ORDER BY s.discovery_id) FROM scfd.discovery_scopes s";
        const string discoveries = "SELECT string_agg(to_jsonb(d)::text, ',' ORDER BY d.id) FROM scfd.discoveries d";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 102, CancellationToken.None)).Should().Equal(Migrations.Skip(102).Reverse());
        (await ColumnCountAsync(column)).Should().Be(0);
        (await ScalarAsync<string>(indexes)).Should().Be("discovery_scopes_pkey,ix_discovery_scopes_recent");
        await ExecuteAsync("""
            SET session_replication_role = replica;
            INSERT INTO scfd.discoveries(id,content_source_id,external_key,url,first_seen_at,last_seen_at,next_detail_at,detail_state)
            VALUES('00000000-0000-7000-8000-0000000103a1',gen_random_uuid(),'a','https://example.uz/a','2026-03-01T10:00:00Z',now(),now(),'pending'),
                  ('00000000-0000-7000-8000-0000000103a2',gen_random_uuid(),'b','https://example.uz/b','2026-04-01T10:00:00Z',now(),now(),'gone');
            INSERT INTO scfd.discovery_scopes(pipeline_id,discovery_id,catalog_url,last_seen_at)
            SELECT gen_random_uuid(),id,'https://example.uz/',now() FROM scfd.discoveries
            """);

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(102));

        (await ScalarAsync<string>(times)).Should().Be("2026-03-01,2026-04-01");
        (await ColumnCountAsync(column + " AND is_nullable = 'NO'")).Should().Be(1);
        (await ScalarAsync<string>(indexes)).Should().Be("discovery_scopes_pkey,ix_discovery_scopes_first_seen");
        await ExecuteAsync("UPDATE scfd.discovery_scopes SET first_seen_at = '2026-05-01T10:00:00Z' WHERE discovery_id = '00000000-0000-7000-8000-0000000103a1'");
        foreach (string statement in MigrationSql("103-scope-first-seen", "Apply").Split(";\n", StringSplitOptions.RemoveEmptyEntries))
            await ExecuteAsync(statement);
        (await ScalarAsync<string>(times)).Should().Be("2026-04-01,2026-05-01", "a rerun keeps a section's own time");
        var (heldScopes, heldDiscoveries) = (await ScalarAsync<string>(scopes), await ScalarAsync<string>(discoveries));

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 102, CancellationToken.None));
        await ExecuteAsync(MigrationSql("103-scope-first-seen", "Rollback"));
        (await ScalarAsync<string>(indexes)).Should().Be("discovery_scopes_pkey,ix_discovery_scopes_recent");
        (await ScalarAsync<string>(scopes)).Should().Be(heldScopes, "the rollback keeps the rows");
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(102));
        (await ScalarAsync<string>(scopes)).Should().Be(heldScopes);
        (await ScalarAsync<string>(discoveries)).Should().Be(heldDiscoveries);
        (await ScalarAsync<string>(times)).Should().Be("2026-03-01,2026-04-01", "the rollback dropped the section's own time, so the source's stands in again");
    }

    [Fact]
    public async Task SubjectNames_ShouldHoldEveryStoredName_AndFollowEachWrite()
    {
        const string names = """
            SELECT string_agg(subject_id || ':' || is_key || ':' || name, ',' ORDER BY subject_id, is_key, name COLLATE "C") FROM scfd.subject_names
            """;
        const string subjects = "SELECT string_agg(to_jsonb(s)::text, ',' ORDER BY id) FROM scfd.subjects s";
        const string built = """
            SELECT array_remove(ARRAY[to_regclass('scfd.subject_names')::text, to_regclass('scfd.ix_subject_names_key')::text,
                to_regclass('scfd.ix_subject_names_name')::text, to_regproc('scfd.write_subject_names')::text], NULL)
            """;
        const string fair = "00000000-0000-7000-8000-0000000104a1", keyless = "00000000-0000-7000-8000-0000000104a2";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        (await ScalarAsync<string[]>(built)).Should().HaveCount(4);
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 103, CancellationToken.None)).Should().Equal(Migrations.Skip(103).Reverse());
        (await ScalarAsync<string[]>(built)).Should().BeEmpty();
        await ExecuteAsync($"""
            INSERT INTO scfd.subjects(id,subject_type,name,name_key,aliases,alias_keys,first_seen_at,last_seen_at,created_at,updated_at) VALUES
                ('{fair}','event','Book Fair','book fair',ARRAY['Книжная Ярмарка','BOOK FAIR'],ARRAY['fair knijnaya'],now(),now(),now(),now()),
                ('{keyless}','listing','2026','',ARRAY[]::text[],ARRAY[]::text[],now(),now(),now(),now());
            """);

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(103));

        const string filled = $"{fair}:false:book fair,{fair}:false:книжная ярмарка,{fair}:true:book fair,{fair}:true:fair knijnaya,{keyless}:false:2026";
        (await ScalarAsync<string>(names)).Should().Be(filled);
        await ExecuteAsync(MigrationSql("104-subject-names", "Apply"));
        (await ScalarAsync<string>(names)).Should().Be(filled, "a second apply changes nothing");

        const string written = "SELECT string_agg(DISTINCT xmin::text, ',') FROM scfd.subject_names WHERE subject_id = '" + fair + "'";
        var version = await ScalarAsync<string>(written);
        await ExecuteAsync($"UPDATE scfd.subjects SET name = name, status = 'withdrawn', updated_at = now() WHERE id = '{fair}'");
        (await ScalarAsync<string>(written)).Should().Be(version, "a write that keeps the names leaves their rows alone");
        await ExecuteAsync($"UPDATE scfd.subjects SET aliases = ARRAY['Kitob'], alias_keys = ARRAY['kitob'] WHERE id = '{fair}'");
        (await ScalarAsync<string>(names)).Should().Be($"{fair}:false:book fair,{fair}:false:kitob,{fair}:true:book fair,{fair}:true:kitob,{keyless}:false:2026");
        await ExecuteAsync($"DELETE FROM scfd.subjects WHERE id = '{keyless}'");
        (await ScalarAsync<long>("SELECT count(*) FROM scfd.subject_names")).Should().Be(4);

        var (heldNames, heldSubjects) = (await ScalarAsync<string>(names), await ScalarAsync<string>(subjects));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 103, CancellationToken.None));

        (await ScalarAsync<string[]>(built)).Should().BeEmpty();
        (await ScalarAsync<string>(subjects)).Should().Be(heldSubjects, "the rollback keeps the subjects");
        await ExecuteAsync(MigrationSql("104-subject-names", "Rollback"));
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(103));
        (await ScalarAsync<string>(names)).Should().Be(heldNames);
    }

    [Fact]
    public async Task OlxStartAddresses_ShouldTakeThePlainAddress_WhereTheNewestFirstParameterStoodAlone()
    {
        const string rent = "https://www.olx.uz/nedvizhimost/kvartiry/arenda-dolgosrochnaya/tashkent/", houses = "https://www.olx.uz/nedvizhimost/doma/prodazha/";
        const string daily = "https://www.olx.uz/nedvizhimost/posutochno_pochasovo/tashkent/", cars = "https://olx.uz/transport/";
        const string rooms = "https://www.olx.uz/nedvizhimost/komnaty/", land = "https://www.olx.uz/nedvizhimost/zemlja/";
        const string garages = "https://www.olx.uz/nedvizhimost/garazhi/", offices = "https://www.olx.uz/nedvizhimost/kommercheskie-pomeshcheniya/";
        const string sorted = "?search%5Border%5D=created_at%3Adesc", bare = "?search[order]=created_at:desc";
        const string rows = "SELECT string_agg(to_jsonb(p)::text, ',' ORDER BY id) FROM scfd.pipelines p";
        const string versions = "SELECT string_agg(xmin::text, ',' ORDER BY id) FROM scfd.pipelines";
        const string records = "SELECT string_agg(to_jsonb(r)::text, ',' ORDER BY pipeline_id) FROM scfd.start_address_rewrites r";
        // Each start address before and after. Of two that would meet, the one a plan declares moves; it stands last here.
        // An address that stays for its own reason meets no other, so nothing else holds it back.
        (string Source, PipelineScope Scope, string Moved)[] pipelines =
        [
            ("olx_uz_website", new() { Url = rent + sorted }, rent),
            ("olx_uz_website", new() { Url = houses + bare }, houses + bare),
            ("olx_uz_website", new() { Url = cars + bare, IsRestrictedToPath = true }, cars),
            ("olx_uz_website", new() { Url = land + "?q=new&search%5Border%5D=created_at%3Adesc" }, land + "?q=new&search%5Border%5D=created_at%3Adesc"),
            ("olx_uz_website", new() { Url = rooms + sorted + "&search%5Bfilter_float_price%3Ato%5D=1000" }, rooms + sorted + "&search%5Bfilter_float_price%3Ato%5D=1000"),
            ("olx_uz_website", new() { Url = garages + "?search%5Border%5D=filter_float_price%3Aasc" }, garages + "?search%5Border%5D=filter_float_price%3Aasc"),
            ("olx_uz_website", new() { Url = offices + sorted, Parameters = new Dictionary<string, string> { ["q"] = "desk" } }, offices + sorted),
            ("olx_uz_website", new() { Url = daily }, daily),
            ("olx_uz_website", new() { Url = daily + sorted }, daily + sorted),
            ("olx_uz_website", new() { Url = houses + sorted }, houses),
            ("market_website", new() { Url = rent + sorted }, rent + sorted),
        ];
        static string Id(int row) => $"00000000-0000-7000-8000-0000000105{row:x2}";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 104, CancellationToken.None)).Should().Equal(Migrations.Skip(104).Reverse());
        await ExecuteAsync("""
            INSERT INTO scfd.content_publishers(id,key,name,description,created_at,updated_at,logo_file_id)
            VALUES('00000000-0000-7000-8000-0000000105a1','olx_uz','OLX','A publisher.',now(),now(),gen_random_uuid());
            INSERT INTO scfd.content_sources(id,key,name,content_publisher_id,content_publisher_key,platform_instance_type,url,read_method,created_at,updated_at)
            SELECT gen_random_uuid(),key,key,'00000000-0000-7000-8000-0000000105a1','olx_uz','other',url,'page',now(),now()
            FROM (VALUES ('olx_uz_website','https://www.olx.uz/'),('market_website','https://market.example/')) AS v(key,url);
            """);
        foreach (var (row, (source, scope, _)) in pipelines.Index())
            await ExecuteAsync($"""
                INSERT INTO scfd.pipelines(id,content_source_id,scope_key,scope,status,state_since,created_at)
                SELECT '{Id(row)}',id,'{RegistrationRules.CanonicalScopeKey(scope).ScopeKey}','{JsonSerializer.Serialize(scope, JsonOptionsConstants.Default)}','active',now(),now()
                FROM scfd.content_sources WHERE key = '{source}'
                """);
        await ExecuteAsync($$"""
            UPDATE scfd.pipelines SET target_key = 'houses_sale', plan = '{"key":"houses_sale"}' WHERE id = '{{Id(9)}}';
            INSERT INTO scfd.runs(id,pipeline_id,type,trigger_type,scheduled_for,queued_at,status,frozen)
            SELECT id,id,'capture','manual',now(),now(),'running','{}' FROM scfd.pipelines;
            INSERT INTO scfd.work_item(id,run_id,pipeline_id,host_key,step,target,state,due_at,not_before,created_at)
            SELECT gen_random_uuid(),v.pipeline::uuid,v.pipeline::uuid,'www.olx.uz',v.step,v.target,v.state,now(),now(),now()
            FROM (VALUES ('{{Id(0)}}','enumerate','{{rent + sorted}}','queued'),('{{Id(0)}}','enumerate','{{rent + sorted}}&page=2','running'),
                ('{{Id(0)}}','enumerate','{{rent + sorted}}&page=3','done'),('{{Id(0)}}','detail','https://www.olx.uz/d/obyavlenie/flat-IDAb12.html','queued'),
                ('{{Id(1)}}','enumerate','{{houses + bare}}','queued'),('{{Id(4)}}','enumerate','{{rooms + sorted}}&search%5Bfilter_float_price%3Ato%5D=1000','queued'),
                ('{{Id(10)}}','enumerate','{{rent + sorted}}','queued'),
                ('{{Id(2)}}','enumerate','{{cars}}','done'),('{{Id(2)}}','enumerate','{{cars + bare}}','queued'),
                ('{{Id(0)}}','enumerate','{{rent}}?page=4','done'),('{{Id(0)}}','enumerate','{{rent + sorted}}&page=4','queued'),
                ('{{Id(0)}}','enumerate','{{rent + bare}}&page=5','queued'),('{{Id(0)}}','enumerate','{{rent + sorted}}&page=5','running')) AS v(pipeline,step,target,state)
            """);
        var standing = await ScalarAsync<string>(rows);

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(104));

        foreach (var (row, (_, scope, moved)) in pipelines.Index())
        {
            var stored = JsonSerializer.Deserialize<PipelineScope>(await ScalarAsync<string>($"SELECT scope::text FROM scfd.pipelines WHERE id = '{Id(row)}'"), JsonOptionsConstants.Default)!;
            stored.Should().BeEquivalentTo(scope with { Url = moved }, $"row {row} starts there");
            (await ScalarAsync<string>($"SELECT scope_key FROM scfd.pipelines WHERE id = '{Id(row)}'")).Should().Be(RegistrationRules.CanonicalScopeKey(stored).ScopeKey, $"row {row} keeps a canonical key");
        }
        (await ScalarAsync<string>("SELECT string_agg(target_key, ',') FROM scfd.pipelines")).Should().Be("houses_sale", "a declared pipeline keeps its key");
        (await ScalarAsync<string[]>("SELECT array_agg(w.state || ' ' || w.target ORDER BY w.pipeline_id, w.step DESC, w.target COLLATE \"C\") FROM scfd.work_item w")).Should().Equal(
            "queued " + rent, "running " + rent + "?page=2", "done " + rent + "?page=4", "running " + rent + "?page=5",
            "done " + rent + sorted + "&page=3", "blocked " + rent + sorted + "&page=4", "blocked " + rent + bare + "&page=5",
            "queued https://www.olx.uz/d/obyavlenie/flat-IDAb12.html",
            "queued " + houses, "done " + cars, "blocked " + cars + bare,
            "queued " + rooms + sorted + "&search%5Bfilter_float_price%3Ato%5D=1000", "queued " + rent + sorted);

        (await ScalarAsync<string[]>("SELECT array_agg(id || ' ' || status || ' ' || completion_reason_type) FROM scfd.runs WHERE finished_at IS NOT NULL"))
            .Should().Equal([Id(2) + " completed exhausted"], "closing its last item left that run no work, and nothing else would finish it");

        var (moves, written) = (await ScalarAsync<string>(records), await ScalarAsync<string>(versions));
        (await ScalarAsync<long>("SELECT count(*) FROM scfd.start_address_rewrites")).Should().Be(3);
        await ExecuteAsync(MigrationSql("105-olx-start-addresses", "Apply"));
        (await ScalarAsync<string>(records)).Should().Be(moves);
        (await ScalarAsync<string>(versions)).Should().Be(written, "a second apply changes nothing");

        Unwrap(await Runner.RollbackAsync(targetOrdinal: 104, CancellationToken.None)).Should().Equal(Migrations.Skip(104).Reverse());
        (await ScalarAsync<string>(rows)).Should().Be(standing);
        await ExecuteAsync(MigrationSql("105-olx-start-addresses", "Rollback"));
        (await ScalarAsync<string>(rows)).Should().Be(standing, "a second rollback changes nothing");
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.Skip(104));
        // One former address is taken and another pipeline starts elsewhere by now: neither goes back.
        await ExecuteAsync($"""
            UPDATE scfd.pipelines SET scope_key = '{RegistrationRules.CanonicalScopeKey(new() { Url = rent + sorted }).ScopeKey}' WHERE id = '{Id(7)}';
            UPDATE scfd.pipelines SET scope_key = '*', scope = '{"{}"}' WHERE id = '{Id(9)}';
            """);
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 104, CancellationToken.None));
        (await ScalarAsync<string>($"SELECT scope ->> 'url' FROM scfd.pipelines WHERE id = '{Id(0)}'")).Should().Be(rent, "its former address is taken");
        (await ScalarAsync<string>($"SELECT scope_key FROM scfd.pipelines WHERE id = '{Id(9)}'")).Should().Be("*", "it starts elsewhere since");
        (await ScalarAsync<string>($"SELECT scope ->> 'url' FROM scfd.pipelines WHERE id = '{Id(2)}'")).Should().Be(cars + bare);
    }

    /// <summary>Matches the two columns 092 drops.</summary>
    private const string RegistrationFlags =
        "table_name IN ('scfd.content_publishers', 'scfd.content_sources') AND column_name = 'is_registered'";

    /// <summary>Seeds at 091 a registered and an unregistered publisher, each with a source and that source's rows.</summary>
    private const string FlaggedSourcesWithChildren = """
        INSERT INTO scfd.content_publishers(id,key,name,description,created_at,updated_at,is_registered,logo_file_id) VALUES
            ('00000000-0000-7000-8000-0000000092a1','kept','Kept','A publisher.',now(),now(),true,gen_random_uuid()),
            ('00000000-0000-7000-8000-0000000092a2','retired','Retired','A publisher.',now(),now(),false,gen_random_uuid());
        INSERT INTO scfd.content_sources(id,key,name,content_publisher_id,content_publisher_key,platform_instance_type,url,read_method,
            is_registered,created_at,updated_at)
        SELECT gen_random_uuid(),p.key || '_website',p.name,p.id,p.key,'other','https://' || p.key || '.example/','page',
            p.is_registered,now(),now()
        FROM scfd.content_publishers p;
        INSERT INTO scfd.content_source_settings(id,content_source_id,state_since,created_at,updated_at,robots_policy_type,retention_class,
            capability_policy,status,model_processing_mode_type)
        SELECT gen_random_uuid(),id,now(),now(),now(),'obey','standard',jsonb_build_object(),'paused','manual' FROM scfd.content_sources;
        INSERT INTO scfd.pipelines(id,content_source_id,scope_key,status,state_since,created_at)
        SELECT gen_random_uuid(),id,'*','active',now(),now() FROM scfd.content_sources;
        INSERT INTO scfd.content_source_categories(id,content_source_id,content_source_key,external_key,route,created_at,updated_at)
        SELECT gen_random_uuid(),id,key,'concerts','/concerts/',now(),now() FROM scfd.content_sources;
        INSERT INTO scfd.posts(id,kind,state_since,first_seen_at,last_updated_at,base,field_prov)
        SELECT id,'listing',now(),now(),now(),jsonb_build_object('title', name),jsonb_build_object() FROM scfd.content_sources;
        INSERT INTO scfd.post_links(id,content_source_id,post_id,external_key,url,url_key,state_since,first_seen_at,last_updated_at)
        SELECT gen_random_uuid(),id,id,'flat',url || 'flat',decode(md5(key),'hex'),now(),now(),now() FROM scfd.content_sources;
        """;

    /// <summary>Reads every SCFD row with its <c>xmin</c>, leaving out the column 092 drops.</summary>
    private async Task<List<string>> RowVersionsWithoutFlagsAsync()
    {
        List<string> rows = [];
        foreach (string table in (await ScfdTablesAsync()).Order(StringComparer.Ordinal))
            rows.AddRange(await NamesAsync($"SELECT '{table}|' || t.xmin::text || '|' || (to_jsonb(t) - 'is_registered')::text FROM {table} t ORDER BY 1"));

        return rows;
    }

    [Fact]
    public async Task PostLinkPipelines_ShouldRecordWhoFoundEachStoredLink_AndNobodyWhereNoRunLeftATrace()
    {
        const string Found = "SELECT string_agg(l.external_key || ':' || p.scope_key, ',' ORDER BY l.external_key, p.scope_key) FROM scfd.post_link_pipelines f "
            + "JOIN scfd.post_links l ON l.id = f.link_id JOIN scfd.pipelines p ON p.id = f.pipeline_id";
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 92, CancellationToken.None));
        (await ScfdTablesAsync()).Should().NotContain("scfd.post_link_pipelines");
        Guid shared = Guid.NewGuid(), single = Guid.NewGuid(), a = Guid.NewGuid(), b = Guid.NewGuid(), only = Guid.NewGuid(), post = Guid.NewGuid(), publisher = Guid.NewGuid();
        Guid captureA = Guid.NewGuid(), captureB = Guid.NewGuid(), checkB = Guid.NewGuid(), listed = Guid.NewGuid();
        Guid refreshA = Guid.NewGuid(), refreshOnly = Guid.NewGuid();
        string[] keys = ["captured", "checked", "imported", "listed", "lost", "runless", "unchanged"];
        string[] singleKeys = ["only", "only_imported"];
        var links = keys.Concat(singleKeys).ToDictionary(key => key, _ => Guid.NewGuid());
        await ExecuteAsync($$"""
            INSERT INTO scfd.content_publishers(id,key,name,description,created_at,updated_at,logo_file_id)
            VALUES('{{publisher}}','olx','OLX','A publisher.',now(),now(),gen_random_uuid());
            INSERT INTO scfd.content_sources(id,key,name,content_publisher_id,content_publisher_key,platform_instance_type,url,read_method,created_at,updated_at)
            VALUES('{{shared}}','shared','Shared','{{publisher}}','olx','other','https://shared.uz/','page',now(),now()),
                  ('{{single}}','single','Single','{{publisher}}','olx','other','https://single.uz/','page',now(),now());
            INSERT INTO scfd.pipelines(id,content_source_id,scope_key,status,state_since,created_at)
            VALUES('{{a}}','{{shared}}','a','active',now(),now()),('{{b}}','{{shared}}','b','active',now(),now()),
                  ('{{only}}','{{single}}','only','active',now(),now());
            INSERT INTO scfd.runs(id,pipeline_id,type,trigger_type,scheduled_for,queued_at,status,frozen)
            VALUES('{{captureA}}','{{a}}','capture','manual',now(),now(),'completed','{}'),('{{captureB}}','{{b}}','capture','manual',now(),now(),'completed','{}'),
                  ('{{checkB}}','{{b}}','check','manual',now(),now(),'completed','{}'),
                  ('{{refreshA}}','{{a}}','refresh','manual',now(),now(),'completed','{}'),('{{refreshOnly}}','{{only}}','refresh','manual',now(),now(),'completed','{}');
            INSERT INTO scfd.posts(id,kind,state_since,first_seen_at,last_updated_at,base,field_prov)
            VALUES('{{post}}','listing',now(),now(),now(),'{"title":"Flat"}','{}');
            {{string.Concat(links.Select(link => $"""
                INSERT INTO scfd.post_links(id,content_source_id,post_id,external_key,url,url_key,state_since,first_seen_at,last_updated_at)
                VALUES('{link.Value}','{(singleKeys.Contains(link.Key) ? single : shared)}','{post}','{link.Key}','https://example.uz/{link.Key}',decode(md5('{link.Key}'),'hex'),now(),now(),now());
                """))}}
            {{string.Concat(new[] { ("captured", captureA.ToString()), ("checked", captureA.ToString()), ("listed", captureA.ToString()), ("unchanged", captureA.ToString()),
                ("lost", Guid.NewGuid().ToString()), ("only", Guid.NewGuid().ToString()), ("runless", null), ("imported", null), ("imported", refreshA.ToString()),
                ("only_imported", null), ("only_imported", refreshOnly.ToString()) }.Select(row => $"""
                INSERT INTO scfd.captures(id,content_source_id,link_id,run_id,captured_at,request_url,final_url,route,raw_hash,content_hash,retention_class)
                VALUES(gen_random_uuid(),'{(singleKeys.Contains(row.Item1) ? single : shared)}','{links[row.Item1]}',{(row.Item2 is null ? "NULL" : $"'{row.Item2}'")},now(),'https://example.uz','https://example.uz','static',decode(repeat('01',32),'hex'),decode(repeat('01',32),'hex'),
                    (SELECT min(key) FROM scfd.retention_policies));
                """))}}
            INSERT INTO scfd.link_check_log(id,link_id,checked_at,method,outcome,run_id)
            VALUES(gen_random_uuid(),'{{links["unchanged"]}}',now(),'direct_fetch','Present','{{captureB}}'),
                  (gen_random_uuid(),'{{links["checked"]}}',now(),'direct_fetch','Present','{{checkB}}');
            INSERT INTO scfd.discoveries(id,content_source_id,external_key,url,first_seen_at,last_seen_at,next_detail_at,detail_state,link_id)
            VALUES('{{listed}}','{{shared}}','listed','https://example.uz/listed',now(),now(),now(),'captured','{{links["listed"]}}');
            INSERT INTO scfd.discovery_scopes(pipeline_id,discovery_id,catalog_url,last_seen_at) VALUES('{{b}}','{{listed}}','https://example.uz/b',now());
            """);

        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(Migrations.SkipWhile(name => name != "093-post-link-pipelines"));

        const string Expected = "captured:a,checked:a,imported:a,imported:b,listed:a,listed:b,only:only,only_imported:only,runless:a,runless:b,unchanged:a,unchanged:b";
        (await ScalarAsync<string>(Found)).Should().Be(Expected, "a check run finds nothing, and the capture of a run nobody kept names no pipeline");
        (await ScalarAsync<string>(Found + " WHERE f.is_imported")).Should().Be("imported:a,imported:b,only_imported:only,runless:a,runless:b",
            "a capture saved without a run is an import, whatever read the link since");
        await ExecuteAsync(MigrationSql("093-post-link-pipelines", "Apply"));
        (await ScalarAsync<string>(Found)).Should().Be(Expected, "a rerun changes nothing");

        await ExecuteAsync($"DELETE FROM scfd.post_links WHERE id = '{links["runless"]}'");
        (await ScalarAsync<string>(Found)).Should().NotContain("runless", "a link takes its rows with it");
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 92, CancellationToken.None));
        await ExecuteAsync(MigrationSql("093-post-link-pipelines", "Rollback"));
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
    }

    [Fact]
    public async Task CategoryDeclaration_ShouldGiveARoutelessRowAPathAndDropItsSetKey_WhenRolledBack()
    {
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None));
        await ExecuteAsync("""
            INSERT INTO scfd.content_publishers(id,key,name,description,created_at,updated_at,logo_file_id)
            VALUES('00000000-0000-7000-8000-000000000114','moved','Moved','A publisher.',now(),now(),gen_random_uuid());
            INSERT INTO scfd.content_sources(id,key,name,content_publisher_id,content_publisher_key,platform_instance_type,url,
                read_method,created_at,updated_at)
            VALUES('00000000-0000-7000-8000-000000000115','moved_site','Moved','00000000-0000-7000-8000-000000000114','moved',
                'other','https://moved.example/','page',now(),now());
            INSERT INTO scfd.content_source_categories(id,content_source_id,content_source_key,external_key,route,category_set_key,
                created_at,updated_at)
            VALUES(gen_random_uuid(),'00000000-0000-7000-8000-000000000115','moved_site','stalls',NULL,'moved_categories',now(),now());
            """);

        string[] undone = [.. Migrations.SkipWhile(migration => migration != "112-category-declaration")];
        Unwrap(await Runner.RollbackAsync(targetOrdinal: 111, CancellationToken.None)).Should().Equal(undone.Reverse());

        (await ScalarAsync<string>("SELECT route FROM scfd.content_source_categories")).Should().Be("/unrouted/stalls/");
        (await ColumnCountAsync("column_name = 'category_set_key'")).Should().Be(0);
        Unwrap(await Runner.ApplyPendingAsync("test", CancellationToken.None)).Should().Equal(undone);
    }

    /// <summary>Spells a pre-080 seed in the column names 080 and 090 give them, for a row written after them.</summary>
    private static string AtLatest(string sql) => sql
        .Replace("scfd.runs(id,pipeline_id,kind,trigger,", "scfd.runs(id,pipeline_id,type,trigger_type,")
        .Replace("scfd.pipelines(id,post_source_id,scope_key,state,", "scfd.pipelines(id,content_source_id,scope_key,status,")
        .Replace("scfd.schedules(id,pipeline_id,kind,mode,", "scfd.schedules(id,pipeline_id,type,mode_type,");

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

    private Task<string[]> ScfdTablesAsync() => ScalarAsync<string[]>(ScfdTestMigrations.TableNamesSql);

    /// <summary>Counts the columns of the <see cref="ScfdTablesAsync"/> tables that match a condition.</summary>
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

    /// <summary>Lists each relation, constraint, function, type and trigger whose name holds harvest.</summary>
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

    /// <summary>Lists constraints and indexes in scfd, as <c>constraint table.name</c> and <c>index name</c>.</summary>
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

    /// <summary>Returns a migrator result's value, or fails the test with the migrator's message.</summary>
    private static T Unwrap<T>(Result<T> result) where T : notnull =>
        result is Result<T>.Success success
            ? success.Value
            : throw new Xunit.Sdk.XunitException(((Result<T>.Failure)result).Error.Message);

    /// <summary>Reads the embedded migrations through one name, as the release that shipped it last did.</summary>
    /// <param name="last">The last migration the release shipped, such as <c>032-scfd-schema</c>.</param>
    internal sealed class ThroughBroker(string last) : IMigrationBroker
    {
        private readonly EmbeddedResourceMigrationBroker _embedded = new(typeof(ScfdModuleAssembly).Assembly);

        public string Last { get; set; } = last;

        public Result<IReadOnlyList<RawMigration>> Read() => _embedded.Read() switch
        {
            Result<IReadOnlyList<RawMigration>>.Success success => Result<IReadOnlyList<RawMigration>>.Ok(
                success.Value.Where(migration => string.CompareOrdinal(migration.Name, Last) <= 0).ToList()),
            var failure => failure,
        };
    }
}
