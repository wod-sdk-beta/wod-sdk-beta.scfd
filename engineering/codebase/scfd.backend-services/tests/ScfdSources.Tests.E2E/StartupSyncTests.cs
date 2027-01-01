using AwesomeAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Scfd.Api.Configurations;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;

namespace ScfdSources.Tests.E2E;

/// <summary>Startup consumes the sync: a failure stops it, and the follow-up steps see only accepted sources.</summary>
public sealed class StartupSyncTests
{
    private const string RawText = "RAW-SYNC-ERROR-TEXT-9051";
    private const string LiveKey = "test.live";
    private const string AbsentKey = "test.absent_only";

    [Fact]
    public async Task Startup_ShouldStopOnAFailedSync_BeforeTheCatalogAndStageSteps()
    {
        await using var world = await WorldAsync();
        var sync = new FakeContentPackageSync { FailureText = RawText };
        await using var host = await StartAsync(world, sync);

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => host.ConfigureAsync());

        failure.Message.Should().NotContain(RawText).And.Contain("sync failed");
        sync.Calls.Should().Be(1);
        (await world.StateAsync()).Should().Be(world.Before, "no step ran after the failed sync");
    }

    [Fact]
    public async Task Startup_ShouldStopOnAThrownSync_BeforeTheCatalogAndStageSteps()
    {
        await using var world = await WorldAsync();
        var sync = new FakeContentPackageSync { Thrown = new TimeoutException(RawText), Accepted = [world.Live.Id] };
        await using var host = await StartAsync(world, sync);

        var start = () => host.ConfigureAsync();

        await start.Should().ThrowAsync<Exception>("an exception is no returned failure and no accepted set");
        sync.Calls.Should().Be(1);
        (await world.StateAsync()).Should().Be(world.Before, "no step ran after the sync threw");
    }

    [Fact]
    public async Task Startup_ShouldDoNothing_WhenTheSyncAcceptsNoSource()
    {
        await using var world = await WorldAsync();
        var sync = new FakeContentPackageSync();
        await using var host = await StartAsync(world, sync);

        await host.ConfigureAsync();

        sync.Calls.Should().Be(1);
        (await world.StateAsync()).Should().Be(world.Before, "an empty accepted set skips both steps");
    }

    [Fact]
    public async Task Startup_ShouldReconcileOnlyAcceptedSources_AndLeaveAnAbsentStampedSourceAsStored()
    {
        await using var world = await WorldAsync();
        var sync = new FakeContentPackageSync { Accepted = [world.Live.Id] };
        await using var host = await StartAsync(world, sync);

        await host.ConfigureAsync();

        (await world.Switches()).Should().Be($"{LiveKey}:true:existing", "the accepted source's key is recorded and the absent source's key gets none");
        (await world.Scalar<string>("SELECT catalog_key FROM scfd.content_source_settings WHERE content_source_id=@id", ("id", world.Live.Id))).Should().Be(LiveKey);
        (await world.Scalar<string>("SELECT catalog_key FROM scfd.content_source_settings WHERE content_source_id=@id", ("id", world.Absent.Id))).Should().Be(AbsentKey);
        (await world.Pipelines(world.Live.Id)).Should().Be(1, "startup gives an accepted source no pipeline of its own");
        (await world.Pipelines(world.Absent.Id)).Should().Be(1);
        (await world.Stages(world.LivePipeline)).Should().Be(1, "a seed by pipeline id reaches an accepted source");
        (await world.Stages(world.AbsentPipeline)).Should().Be(0, "a seed for an absent source is skipped");
        (await world.Scalar<long>("SELECT count(*) FROM scfd.runs")).Should().Be(0);
    }

    [Fact]
    public async Task Startup_ShouldKeepAnOperatorSwitchOfAnAbsentSource_WhileAnAcceptedOneIsRecorded()
    {
        await using var world = await WorldAsync();
        await world.Execute("INSERT INTO scfd.catalog_sources(key,is_turned_on,updated_by) VALUES(@key,false,'operator')", ("key", AbsentKey));
        var sync = new FakeContentPackageSync { Accepted = [world.Live.Id] };
        await using var host = await StartAsync(world, sync);

        await host.ConfigureAsync();

        (await world.Switches()).Should().Be($"{AbsentKey}:false:operator,{LiveKey}:true:existing");
        (await world.Pipelines(world.Absent.Id)).Should().Be(1, "an off source of an absent registry keeps its pipelines too");
    }

    [Fact]
    public async Task Startup_ShouldLeaveAStageOff_WhenAnOperatorTurnedItOffAndASeedAsksForIt()
    {
        await using var world = await WorldAsync();
        // As a pipeline update stores a stage it was given no settings for, turned off after it was on.
        await world.Execute("""
            INSERT INTO scfd.schedules(id,pipeline_id,type,mode_type,every_interval,time_zone,is_enabled,turned_off_at,created_at)
            VALUES(gen_random_uuid(),@id,'post_follow_up_capture','interval','2 hours','Asia/Tashkent',false,now(),now())
            """, ("id", world.LivePipeline));
        const string row = "SELECT xmin::text || row_to_json(s)::text FROM scfd.schedules s";
        var off = await world.Scalar<string>(row);
        await using var host = await StartAsync(world, new FakeContentPackageSync { Accepted = [world.Live.Id] });

        await host.ConfigureAsync();

        (await world.Scalar<string>(row)).Should().Be(off);
    }

    private static async Task<World> WorldAsync()
    {
        var database = await ContentSourcePostgres.NewDatabaseAsync();
        var adapter = new ProfileAdapter();
        await using var prepared = await SyncGateHost.BuildAsync(new FakeContentPackageSync(), database, "internal", null, null);
        var declarer = new HostSourceDeclarer(prepared.Services);
        var live = await declarer.DeclareAsync(ContentSourceSpecs.Instagram("live_one"), "live_one");
        var absent = await declarer.DeclareAsync(ContentSourceSpecs.Instagram("absent_one"), "absent_one");
        using var scope = prepared.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var livePipeline = (await registry.DeclarePipelineAsync(new() { ContentSourceId = live.Id, Name = "Live", Scope = new() { Url = "https://www.instagram.com/live_one/extra/" } })).ValueOrThrow();
        var absentPipeline = (await registry.DeclarePipelineAsync(new() { ContentSourceId = absent.Id, Name = "Absent", Scope = new() { Url = "https://www.instagram.com/absent_one/extra/" } })).ValueOrThrow();
        var world = new World(database, live, absent, livePipeline.Id, absentPipeline.Id, adapter);
        await world.Execute("UPDATE scfd.content_source_settings SET catalog_key=@key WHERE content_source_id=@id", ("key", AbsentKey), ("id", absent.Id));
        world.Before = await world.StateAsync();

        return world;
    }

    private static async Task<WebApplication> StartAsync(World world, FakeContentPackageSync sync)
    {
        var seeds = new Dictionary<string, string?>();
        foreach (var (index, pipeline) in new[] { world.LivePipeline, world.AbsentPipeline }.Index())
        {
            seeds[$"Scfd:PipelineStages:{index}:PipelineId"] = pipeline.ToString("D");
            seeds[$"Scfd:PipelineStages:{index}:Schedules:0:Type"] = "PostFollowUpCapture";
            seeds[$"Scfd:PipelineStages:{index}:Schedules:0:ModeType"] = "Interval";
            seeds[$"Scfd:PipelineStages:{index}:Schedules:0:Every"] = "01:00:00";
            seeds[$"Scfd:PipelineStages:{index}:Schedules:0:Stage:BatchSize"] = "50";
        }
        return await SyncGateHost.BuildAsync(sync, world.Database, "internal", seeds, services =>
        {
            services.AddSharedReader(world.Adapter);
            services.AddSingleton<IContentSourceCatalog>(new LiveCatalog(world.Live.Id, world.Absent.Id));
        });
    }

    /// <summary>The stored data of a host that ran before: two Instagram sources, one of them stamped and absent.</summary>
    private sealed class World(
        TestDatabase database,
        ContentSourceModel live,
        ContentSourceModel absent,
        Guid livePipeline,
        Guid absentPipeline,
        ProfileAdapter adapter) : IAsyncDisposable
    {
        internal string Database => database.ConnectionString;
        internal ContentSourceModel Live { get; } = live;
        internal ContentSourceModel Absent { get; } = absent;
        internal Guid LivePipeline { get; } = livePipeline;
        internal Guid AbsentPipeline { get; } = absentPipeline;
        internal ProfileAdapter Adapter { get; } = adapter;
        internal string Before { get; set; } = "";

        internal async Task<string> StateAsync()
        {
            return await Scalar<string>("""
                SELECT (SELECT coalesce(string_agg(key||':'||is_turned_on||':'||updated_by,',' ORDER BY key),'-') FROM scfd.catalog_sources)
                    || '|' || (SELECT string_agg(content_source_id::text||'='||coalesce(catalog_key,'-')||'@'||updated_at::text,',' ORDER BY content_source_id)
                        FROM scfd.content_source_settings)
                    || '|' || (SELECT string_agg(id::text,',' ORDER BY id) FROM scfd.pipelines)
                    || '|' || (SELECT count(*) FROM scfd.schedules)
                """);
        }

        internal async Task<string> Switches()
        {
            return await Scalar<string>(
                "SELECT string_agg(key||':'||is_turned_on||':'||updated_by,',' ORDER BY key) FROM scfd.catalog_sources");
        }

        internal async Task<long> Pipelines(Guid contentSourceId)
        {
            return await Scalar<long>("SELECT count(*) FROM scfd.pipelines WHERE content_source_id=@id", ("id", contentSourceId));
        }

        internal async Task<long> Stages(Guid pipelineId)
        {
            return await Scalar<long>(
                "SELECT count(*) FROM scfd.schedules WHERE pipeline_id=@id AND type='post_follow_up_capture'", ("id", pipelineId));
        }

        internal async Task<T> Scalar<T>(string sql, params (string Name, object Value)[] parameters)
        {
            await using var connection = new Npgsql.NpgsqlConnection(Database);
            await connection.OpenAsync();
            await using var command = new Npgsql.NpgsqlCommand(sql, connection);
            foreach (var (name, value) in parameters)
                command.Parameters.AddWithValue(name, value);

            return (T)(await command.ExecuteScalarAsync())!;
        }

        internal async Task Execute(string sql, params (string Name, object Value)[] parameters)
        {
            await using var connection = new Npgsql.NpgsqlConnection(Database);
            await connection.OpenAsync();
            await using var command = new Npgsql.NpgsqlCommand(sql, connection);
            foreach (var (name, value) in parameters)
                command.Parameters.AddWithValue(name, value);
            await command.ExecuteNonQueryAsync();
        }

        public ValueTask DisposeAsync()
        {
            return database.DisposeAsync();
        }
    }

    /// <summary>A catalog that offers one entry and finds both sources under it.</summary>
    private sealed class LiveCatalog(Guid live, Guid absent) : IContentSourceCatalog
    {
        public string Key => "test";

        public IReadOnlyList<CatalogEntry> Entries()
        {
            return
            [
                new() { Key = LiveKey, Catalog = "test", Name = "Live", Type = CatalogType.Events, Channels = 1, Hosts = [new CatalogHost(PlatformInstanceType.Instagram, new Uri("https://www.instagram.com/"))] },
            ];
        }

        public Task<Result<CatalogSetUp>> SetUpAsync(string entryKey, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Result<CatalogSetUp>.Ok(new CatalogSetUp([])));
        }

        public Task<IReadOnlyList<CatalogContentSourceLink>> FindContentSourcesAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<CatalogContentSourceLink>>([new(LiveKey, live), new(LiveKey, absent)]);
        }
    }

    /// <summary>An Instagram adapter that reads a profile.</summary>
    internal sealed class ProfileAdapter : ISourceAdapter
    {
        public string Key => "startup-profile-fixture";

        public bool CanServe(ContentSourceModel source)
        {
            return source.PlatformInstanceType == PlatformInstanceType.Instagram;
        }

        public AdapterDescriptor Describe(ContentSourceModel source)
        {
            return new()
            {
                SourceUrl = $"https://www.instagram.com/{source.Url.AbsolutePath.Trim('/')}/", HostKey = "www.instagram.com",
                Steps = [new() { Key = "profile", RoleType = StepRoleType.Enumerate }],
                Plans = new Dictionary<WorkType, IReadOnlyList<string>> { [WorkType.Capture] = ["profile"] },
            };
        }
    }
}
