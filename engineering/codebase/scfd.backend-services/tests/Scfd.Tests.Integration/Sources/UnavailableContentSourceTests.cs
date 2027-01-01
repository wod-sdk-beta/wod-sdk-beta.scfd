using System.Text;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Scfd.Tests.Integration.Engine;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace Scfd.Tests.Integration.Sources;

/// <summary>A source whose package this host did not load stays readable and is promised no work.</summary>
public sealed class UnavailableContentSourceTests
{
    private const string Handle = "mstar.uz";

    private static readonly ScheduleDeclaration[] Stages =
    [
        new() { Type = WorkType.PostPreviewCapture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1), Stage = new() },
        new() { Type = WorkType.PostFollowUpCapture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(2), Stage = new() { BatchSize = 50 } },
    ];

    [Fact]
    public async Task Reads_ShouldPromiseNoWork_UntilTheHostLoadsTheSourceAgain()
    {
        await using var host = await EngineHost.StartAsync(services => services.AddScfdContentSources());
        var registration = await host.RegisterAsync(Handle, schedules: Stages);
        using var scope = host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var runs = services.GetRequiredService<IRunBroker>();
        var stages = services.GetRequiredService<PipelineStages>();
        var overviews = services.GetRequiredService<IContentSourceOverviewBroker>();
        var engine = services.GetRequiredService<ScfdEngine>();
        var (pipeline, source) = await ReadAsync(services, registration.PipelineId);

        // A running history, a stored post and two due schedules.
        var running = EngineHost.Data(await runs.StartAsync(pipeline.Id, WorkType.PostFollowUpCapture));
        await host.ExecuteAsync("UPDATE scfd.runs SET status='running',started_at=@at,finished_at=NULL,completion_reason_type=NULL WHERE id=@id",
            ("at", host.Clock.GetUtcNow()), ("id", running.Id));
        var saved = EngineHost.Data(await services.GetRequiredService<IPostBroker>().SaveCaptureAsync(source.Id, null, Concert(host),
            ContentSourceHost.Envelope("Concert", "A concert")));
        var due = host.Clock.GetUtcNow().AddHours(-1);
        await host.ExecuteAsync("UPDATE scfd.schedules SET next_due_at=@due WHERE pipeline_id=@id", ("due", due), ("id", pipeline.Id));
        (pipeline, source) = await ReadAsync(services, registration.PipelineId);

        var loadedStages = await stages.GetAllAsync(pipeline, source, CancellationToken.None);
        var loaded = EngineHost.Data(await overviews.GetAllOverviewsAsync());

        loadedStages.Should().HaveCount(3).And.OnlyContain(stage => stage.IsAvailable);
        loadedStages.Where(stage => stage.Schedule != null).Should().HaveCount(2).And.OnlyContain(stage => stage.Schedule!.NextDueAtUtc == due);

        host.Services.GetRequiredService<EligibleContentSources>().Publish([]);
        var unloadedStages = await stages.GetAllAsync(pipeline, source, CancellationToken.None);
        var unloaded = EngineHost.Data(await overviews.GetAllOverviewsAsync()).Should().ContainSingle().Subject;

        unloadedStages.Should().HaveCount(3).And.OnlyContain(stage => !stage.IsAvailable && (stage.Schedule == null || stage.Schedule.NextDueAtUtc == null));
        unloadedStages.Select(stage => stage.Schedule?.Every).Should().Equal(loadedStages.Select(stage => stage.Schedule?.Every));
        unloadedStages.SelectMany(stage => stage.Runs).Select(run => run.Id).Should().ContainSingle().Which.Should().Be(running.Id);
        unloaded.Should().Match<ContentSourceOverviewModel>(value => !value.IsAvailable && value.Status == ContentSourceCollectionStatus.Idle
            && value.NextPostFollowUpCaptureAt == null && value.PostCount == 1);
        unloaded.Sections.Should().ContainSingle().Which.LastRun!.RunId.Should().Be(running.Id);
        EngineHost.Data(await overviews.GetAllContentSourcePostsAsync(source.Id)).Should().ContainSingle().Which.PostId.Should().Be(saved.Post.Id);
        (await engine.QueueDueAsync()).Should().Be(0);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.schedules WHERE next_due_at=@due", ("due", due))).Should().Be(2, "the due slots stay stored");

        host.Services.MakeContentSourceEligible(source.Id);

        (await stages.GetAllAsync(pipeline, source, CancellationToken.None)).Should().BeEquivalentTo(loadedStages);
        EngineHost.Data(await overviews.GetAllOverviewsAsync()).Should().BeEquivalentTo(loaded);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.runs WHERE type='post_preview_capture'")).Should().Be(0);
        await engine.QueueDueAsync();
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.runs WHERE type='post_preview_capture'")).Should().Be(1, "the due slot runs again");
    }

    [Fact]
    public async Task Commands_ShouldQueueNothing_WhileTheHostHasNotLoadedTheSource()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(Handle);
        using var scope = host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var runs = services.GetRequiredService<IRunBroker>();
        var (pipeline, source) = await ReadAsync(services, registration.PipelineId);
        host.Services.GetRequiredService<EligibleContentSources>().Publish([]);

        foreach (var kind in Enum.GetValues<WorkType>())
        {
            var refused = await runs.StartAsync(pipeline.Id, kind);

            var error = refused.Should().BeOfType<Result<RunModel>.Failure>($"{kind} starts work").Subject.Error;
            error.Type.Should().Be(AppErrorType.Conflict);
            error.Message.Should().Be("This host has not loaded the package of the source.");
        }

        // The stage settings and the pipeline switch stay the operator's, and start nothing.
        EngineHost.Data(await services.GetRequiredService<PipelineStages>().SaveAsync(pipeline, source, Stages[1], seedOnly: false, CancellationToken.None));
        EngineHost.Data(await runs.SetPausedAsync(pipeline.Id, true)).Status.Should().Be(PipelineStatus.Paused);
        EngineHost.Data(await runs.SetPausedAsync(pipeline.Id, false)).Status.Should().Be(PipelineStatus.Active);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.runs")).Should().Be(0);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.work_item")).Should().Be(0);

        host.Services.MakeContentSourceEligible(source.Id);

        EngineHost.Data(await runs.StartAsync(pipeline.Id)).Status.Should().Be(RunStatus.Queued);
    }

    private static async Task<(PipelineModel Pipeline, ContentSourceModel Source)> ReadAsync(IServiceProvider services, Guid pipelineId)
    {
        var registry = services.GetRequiredService<IRegistrationBroker>();
        var pipeline = EngineHost.Data(await registry.GetPipelineAsync(pipelineId));

        return (pipeline, EngineHost.Data(await registry.GetContentSourceAsync(pipeline.ContentSourceId)));
    }

    private static Capture Concert(EngineHost host)
    {
        return new()
        {
            ExternalKey = "concert", Url = $"https://{Handle}/concert", RequestUrl = $"https://{Handle}/concert", FinalUrl = $"https://{Handle}/concert",
            CapturedAtUtc = host.Clock.GetUtcNow(), Body = Encoding.UTF8.GetBytes("A concert"), ContentProjection = "A concert", HttpStatus = 200,
            ContentType = "text/html",
        };
    }
}
