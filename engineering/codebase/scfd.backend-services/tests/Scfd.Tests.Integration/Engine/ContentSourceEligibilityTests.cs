using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;

namespace Scfd.Tests.Integration.Engine;

/// <summary>A host schedules, claims and starts work only for the sources its own sync loaded.</summary>
public sealed class ContentSourceEligibilityTests
{
    private static readonly ScheduleDeclaration Hourly = new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1) };

    [Fact]
    public async Task QueueDue_ShouldRunTheEligibleSchedule_OnTheFirstPass_BehindOneHundredAbsentDueSchedules()
    {
        await using var host = await EngineHost.StartAsync();
        var now = host.Clock.GetUtcNow();
        var absent = new List<Guid>();
        for (var index = 0; index < 100; index++)
            absent.Add((await DeclareAsync(host, $"absent-{index}.example", isLoaded: false)).PipelineId);

        var loaded = await DeclareAsync(host, "loaded.example", isLoaded: true);
        await host.ExecuteAsync("UPDATE scfd.schedules SET next_due_at=@due WHERE pipeline_id=ANY(@ids)", ("due", now.AddHours(-2)), ("ids", absent.ToArray()));
        await host.ExecuteAsync("UPDATE scfd.schedules SET next_due_at=@due WHERE pipeline_id=@id", ("due", now.AddHours(-1)), ("id", loaded.PipelineId));
        var before = await Rows(host, "schedules", "pipeline_id", [.. absent]);
        using var scope = host.Services.CreateScope();

        var queued = await scope.ServiceProvider.GetRequiredService<ScfdEngine>().QueueDueAsync();

        queued.Should().Be(1, "the eligible schedule sits behind a hundred absent ones and still runs on the first pass");
        (await host.ScalarAsync<string>("SELECT string_agg(pipeline_id::text,',') FROM scfd.runs")).Should().Be(loaded.PipelineId.ToString());
        (await Rows(host, "schedules", "pipeline_id", [.. absent])).Should().Be(before, "an absent source's due schedules keep every column");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.work_item WHERE pipeline_id=ANY(@ids)", ("ids", absent.ToArray()))).Should().Be(0);
    }

    [Fact]
    public async Task Engine_ShouldLeaveAnAbsentSourcesScheduleQueuedItemAndExpiredLeaseUntouched_UntilItsPackageIsLoaded()
    {
        await using var host = await EngineHost.StartAsync();
        var loaded = await DeclareAsync(host, "loaded.example", isLoaded: true);
        var leased = await DeclareAsync(host, "leased.example", isLoaded: true);
        var waiting = await DeclareAsync(host, "waiting.example", isLoaded: true);
        var due = await DeclareAsync(host, "due.example", isLoaded: true);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();
        var eligible = host.Services.GetRequiredService<EligibleContentSources>();
        eligible.Publish([leased.SourceId]);
        EngineHost.Data(await runs.StartAsync(leased.PipelineId));
        var claimed = await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Shared, CancellationToken.None);

        claimed.Should().NotBeNull("the item is leased while its source is loaded");
        host.Clock.Advance(TimeSpan.FromHours(1));
        eligible.Publish([waiting.SourceId]);
        EngineHost.Data(await runs.StartAsync(waiting.PipelineId));
        eligible.Publish([]);
        var now = host.Clock.GetUtcNow();
        await host.ExecuteAsync("UPDATE scfd.schedules SET next_due_at=@due WHERE pipeline_id=ANY(@ids)",
            ("due", now.AddMinutes(-30)), ("ids", new[] { due.PipelineId, loaded.PipelineId }));
        var absentPipelines = new[] { leased.PipelineId, waiting.PipelineId, due.PipelineId };
        var before = await SnapshotAsync(host, absentPipelines);

        (await host.ScalarAsync<string>("SELECT state FROM scfd.work_item WHERE pipeline_id=@id", ("id", leased.PipelineId))).Should().Be("running");
        (await host.ScalarAsync<bool>("SELECT lease_until<=@now FROM scfd.work_item WHERE pipeline_id=@id", ("now", now), ("id", leased.PipelineId)))
            .Should().BeTrue("the lease has expired");
        eligible.Publish([loaded.SourceId]);

        (await engine.QueueDueAsync()).Should().Be(1, "only the loaded source's schedule queues");
        var first = await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Shared, CancellationToken.None);

        first.Should().NotBeNull();
        first!.Item.ContentSourceId.Should().Be(loaded.SourceId);
        (await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Shared, CancellationToken.None)).Should().BeNull("an absent source's queued item and expired lease stay");
        (await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Parallel, CancellationToken.None)).Should().BeNull();
        (await SnapshotAsync(host, absentPipelines)).Should().Be(before, "no column of an absent source's rows changes");

        eligible.Publish([loaded.SourceId, leased.SourceId, waiting.SourceId, due.SourceId]);

        (await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Shared, CancellationToken.None)).Should().NotBeNull("the sources return with their rows as stored");
        (await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Shared, CancellationToken.None)).Should().NotBeNull();
    }

    [Fact]
    public async Task StartAsync_ShouldRefuseAnAbsentSource_AndAcceptAnEligibleOne()
    {
        await using var host = await EngineHost.StartAsync();
        var absent = await DeclareAsync(host, "absent.example", isLoaded: false);
        var loaded = await DeclareAsync(host, "loaded.example", isLoaded: true);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var before = await SnapshotAsync(host, [absent.PipelineId]);

        var refused = await runs.StartAsync(absent.PipelineId);

        var error = refused.Should().BeOfType<Result<RunModel>.Failure>().Subject.Error;
        error.Type.Should().Be(AppErrorType.Conflict);
        error.Message.Should().Contain("has not loaded the package");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.runs WHERE pipeline_id=@id", ("id", absent.PipelineId))).Should().Be(0);
        (await SnapshotAsync(host, [absent.PipelineId])).Should().Be(before);

        var started = EngineHost.Data(await runs.StartAsync(loaded.PipelineId));

        started.Status.Should().Be(RunStatus.Queued);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.work_item WHERE run_id=@id", ("id", started.Id))).Should().Be(1);
    }

    [Fact]
    public async Task StartAsync_ShouldRefuseASourceWithAnActiveRun_RatherThanReuseThatRun_WhenThisHostHasNotLoadedIt()
    {
        await using var host = await EngineHost.StartAsync();
        var source = await DeclareAsync(host, "reused.example", isLoaded: true);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var active = EngineHost.Data(await runs.StartAsync(source.PipelineId));
        host.Services.GetRequiredService<EligibleContentSources>().Publish([]);

        var again = await runs.StartAsync(source.PipelineId);

        again.Should().BeOfType<Result<RunModel>.Failure>().Subject.Error.Type.Should().Be(AppErrorType.Conflict);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.runs")).Should().Be(1);
        EngineHost.Data(await runs.GetAsync(active.Id)).Status.Should().Be(RunStatus.Queued);
    }

    [Fact]
    public async Task Engine_ShouldDoNothing_WhenNoSourceIsEligible()
    {
        await using var host = await EngineHost.StartAsync();
        var queuedBefore = await DeclareAsync(host, "waiting.example", isLoaded: true);
        var untouched = await DeclareAsync(host, "untouched.example", isLoaded: false);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();
        EngineHost.Data(await runs.StartAsync(queuedBefore.PipelineId));
        host.Services.GetRequiredService<EligibleContentSources>().Publish([]);
        var pipelines = new[] { queuedBefore.PipelineId, untouched.PipelineId };
        var before = await SnapshotAsync(host, pipelines);

        (await engine.QueueDueAsync()).Should().Be(0);
        (await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Shared, CancellationToken.None)).Should().BeNull();
        (await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Parallel, CancellationToken.None)).Should().BeNull();
        (await host.ProcessAsync()).Should().BeFalse();
        (await runs.StartAsync(untouched.PipelineId)).Should().BeOfType<Result<RunModel>.Failure>();

        (await SnapshotAsync(host, pipelines)).Should().Be(before);
    }

    private static async Task<(Guid SourceId, Guid PipelineId)> DeclareAsync(
        EngineHost host,
        string handle,
        bool isLoaded)
    {
        using var scope = host.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var declarer = isLoaded ? registry.Declarer(host.Services) : registry.Declarer();
        var source = EngineHost.Data(await declarer.DeclareContentSourceAsync(new()
        {
            Spec = ContentSourceSpecs.Web(handle, ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await declarer.PublisherKeyAsync(handle) },
        }));
        var pipeline = EngineHost.Data(await registry.DeclarePipelineAsync(new() { ContentSourceId = source.Id, Name = handle, Schedules = [Hourly] }));

        return (source.Id, pipeline.Id);
    }

    /// <summary>Reads every column of the rows of the pipelines' schedules, runs, items and attempts as one text.</summary>
    private static async Task<string> SnapshotAsync(EngineHost host, Guid[] pipelines)
    {
        return string.Join('|',
            await Rows(host, "pipelines", "id", pipelines), await Rows(host, "schedules", "pipeline_id", pipelines),
            await Rows(host, "runs", "pipeline_id", pipelines), await Rows(host, "work_item", "pipeline_id", pipelines),
            await Rows(host, "step_attempts", "run_id", await host.ScalarAsync<Guid[]>("SELECT coalesce(array_agg(id),'{}') FROM scfd.runs WHERE pipeline_id=ANY(@ids)", ("ids", pipelines))));
    }

    private static Task<string> Rows(
        EngineHost host,
        string table,
        string column,
        Guid[] ids)
    {
        return host.ScalarAsync<string>(
            $"SELECT coalesce(jsonb_agg(to_jsonb(t) ORDER BY t::text)::text,'[]') FROM scfd.{table} t WHERE t.{column}=ANY(@ids)", ("ids", ids));
    }
}
