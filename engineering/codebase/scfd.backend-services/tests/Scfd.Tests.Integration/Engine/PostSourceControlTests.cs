using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Registration;
using Scfd.Tests.Shared;
using AwesomeAssertions;
using Scfd.Tests.Integration.Sources;
using Microsoft.Extensions.DependencyInjection;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;

namespace Scfd.Tests.Integration.Engine;

/// <summary>Verifies the source master pause and stage-aware console over the real registry, scheduler and queue.</summary>
public sealed class PostSourceControlTests
{
    [Fact]
    public async Task MasterPause_ShouldStopNewAndQueuedWork_WithoutChangingSectionChoices()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(schedules:
            [new() { Kind = WorkKind.Capture, Mode = ScheduleMode.Interval, Every = TimeSpan.FromHours(1) }]);
        using var scope = host.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();
        var pipeline = EngineHost.Data(await registry.GetPipelineAsync(registration.PipelineId));
        var other = EngineHost.Data(await registry.DeclarePipelineAsync(new()
        {
            PostSourceId = pipeline.PostSourceId,
            Scope = new() { Url = "https://mstar.uz/other" },
            Schedules = [new() { Kind = WorkKind.Capture, Mode = ScheduleMode.Interval, Every = TimeSpan.FromHours(2) }],
        }));
        other = EngineHost.Data(await runs.SetPausedAsync(other.Id, true));
        var queued = EngineHost.Data(await runs.StartAsync(pipeline.Id));

        EngineHost.Data(await registry.UpdatePostSourceAsync(pipeline.PostSourceId, new() { IsPaused = true })).State.Should().Be(PostSourceState.Paused);
        (await engine.QueueDueAsync()).Should().Be(0);
        (await host.ProcessAsync()).Should().BeFalse();

        var rejected = (await runs.StartAsync(pipeline.Id)).Should().BeOfType<Result<RunModel>.Failure>().Subject;

        rejected.Error.Type.Should().Be(AppErrorType.Forbidden);
        EngineHost.Data(await runs.GetAsync(queued.Id)).Status.Should().Be(RunStatus.Queued);
        EngineHost.Data(await registry.GetPipelineAsync(pipeline.Id)).Should().BeEquivalentTo(pipeline);
        EngineHost.Data(await registry.GetPipelineAsync(other.Id)).Should().BeEquivalentTo(other);

        EngineHost.Data(await registry.UpdatePostSourceAsync(pipeline.PostSourceId, new() { IsPaused = false })).State.Should().Be(PostSourceState.Active);
        EngineHost.Data(await runs.StartAsync(pipeline.Id)).Id.Should().Be(queued.Id);
        EngineHost.Data(await registry.GetPipelineAsync(other.Id)).Should().BeEquivalentTo(other);
        (await engine.QueueDueAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Overview_ShouldShowTheEarliestEligibleStage_AndNewestStageActivity()
    {
        await using var host = await PostSourceHost.StartAsync(new DateTimeOffset(2026, 10, 27, 10, 0, 0, TimeSpan.Zero));
        var registry = host.Registry;
        var source = EngineHost.Data(await registry.Declarer().DeclarePostSourceAsync(new()
        {
            Family = PostSourceFamily.Site, PostPublisherId = await registry.Declarer().PublisherIdAsync("stage.example.test"), Handle = "stage.example.test",
            Posture = PostSourcePosture.OwnFetch,
        })).Id;
        var pipeline = EngineHost.Data(await registry.DeclarePipelineAsync(new()
        {
            PostSourceId = source,
            Schedules =
            [
                new() { Kind = WorkKind.PostPreviewCapture, Mode = ScheduleMode.Interval, Every = TimeSpan.FromHours(3), Stage = new() },
                new() { Kind = WorkKind.PostFollowUpCapture, Mode = ScheduleMode.Interval, Every = TimeSpan.FromHours(1), Stage = new() { BatchSize = 50 } },
                new() { Kind = WorkKind.PostContentProcessing, Mode = ScheduleMode.Interval, Every = TimeSpan.FromMinutes(30), Stage = new() { BatchSize = 50, IsDisabled = true } },
            ],
        }));
        var now = host.Clock.GetUtcNow();
        await host.ExecuteAsync("UPDATE scfd.schedules SET next_due_at=@now + every_interval WHERE pipeline_id=@pipeline",
            ("now", now), ("pipeline", pipeline.Id));
        var overview = host.Overview;
        var before = EngineHost.Data(await overview.ListOverviewAsync()).Single();

        before.State.Should().Be(PostSourceCollectionState.Healthy);
        before.NextPostFollowUpCaptureAt.Should().Be(now.AddHours(1));
        before.Sections.Single().Should().Match<PostSourceSectionModel>(section => section.PostFollowUpCaptureKind == WorkKind.PostFollowUpCapture
            && section.NextWorkKind == WorkKind.PostFollowUpCapture && section.IsCollecting);

        var run = EngineHost.Data(await host.Runs.StartAsync(pipeline.Id, WorkKind.PostPreviewCapture));
        var after = EngineHost.Data(await overview.ListOverviewAsync()).Single();

        after.Sections.Single().LastRun.Should().Match<PostSourceSectionRunModel>(last => last.RunId == run.Id && last.Kind == WorkKind.PostPreviewCapture);
        after.LastPostFollowUpCapture.Should().BeNull("a discovery run captures no post details");

        EngineHost.Data(await registry.UpdatePostSourceAsync(source, new() { IsPaused = true }));
        var paused = EngineHost.Data(await overview.ListOverviewAsync()).Single();

        paused.State.Should().Be(PostSourceCollectionState.Idle);
        paused.NextPostFollowUpCaptureAt.Should().BeNull();
        paused.Sections.Single().PostFollowUpCaptureKind.Should().BeNull();
    }

    [Theory]
    [InlineData("unavailable")]
    [InlineData("retired")]
    public async Task MasterPause_ShouldNotOverridePostSourceAvailability(string state)
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync();
        using var scope = host.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var source = EngineHost.Data(await registry.GetPipelineAsync(registration.PipelineId)).PostSourceId;
        await host.ExecuteAsync("UPDATE scfd.post_sources SET state=@state::scfd.post_source_state WHERE id=@id", ("state", state), ("id", source));

        var result = await registry.UpdatePostSourceAsync(source, new() { IsPaused = false });

        result.Should().BeOfType<Result<PostSourceModel>.Failure>().Subject.Error.Type.Should().Be(AppErrorType.Conflict);
        (await host.ScalarAsync<string>("SELECT state FROM scfd.post_sources WHERE id=@id", ("id", source))).Should().Be(state);
    }
}
