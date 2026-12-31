using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using Scfd.Tests.Shared;
using AwesomeAssertions;
using Scfd.Tests.Integration.Sources;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace Scfd.Tests.Integration.Engine;

/// <summary>The source master pause and stage-aware console over the real registry, scheduler and queue.</summary>
public sealed class ContentSourceControlTests
{
    [Fact]
    public async Task UnavailableSource_ShouldStopNewAndQueuedWork_WithoutChangingSectionChoices()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(schedules:
            [new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1) }]);
        using var scope = host.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();
        var pipeline = EngineHost.Data(await registry.GetPipelineAsync(registration.PipelineId));
        var other = EngineHost.Data(await registry.DeclarePipelineAsync(new()
        {
            ContentSourceId = pipeline.ContentSourceId,
            Scope = new() { Url = "https://mstar.uz/other" },
            Schedules = [new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(2) }],
        }));
        other = EngineHost.Data(await runs.SetPausedAsync(other.Id, true));
        var queued = EngineHost.Data(await runs.StartAsync(pipeline.Id));

        EngineHost.Data(await ContentSourceRunControls.SetAsync(host.Services, pipeline.ContentSourceId, ContentSourceStatus.Unavailable)).Status.Should().Be(ContentSourceStatus.Unavailable);
        (await engine.QueueDueAsync()).Should().Be(0);
        (await host.ProcessAsync()).Should().BeFalse();

        var rejected = (await runs.StartAsync(pipeline.Id)).Should().BeOfType<Result<RunModel>.Failure>().Subject;

        rejected.Error.Type.Should().Be(AppErrorType.Forbidden);
        EngineHost.Data(await runs.GetAsync(queued.Id)).Status.Should().Be(RunStatus.Queued);
        EngineHost.Data(await registry.GetPipelineAsync(pipeline.Id)).Should().BeEquivalentTo(pipeline);
        EngineHost.Data(await registry.GetPipelineAsync(other.Id)).Should().BeEquivalentTo(other);

        EngineHost.Data(await ContentSourceRunControls.SetAsync(host.Services, pipeline.ContentSourceId, ContentSourceStatus.Active)).Status.Should().Be(ContentSourceStatus.Active);
        EngineHost.Data(await runs.StartAsync(pipeline.Id)).Id.Should().Be(queued.Id);
        EngineHost.Data(await registry.GetPipelineAsync(other.Id)).Should().BeEquivalentTo(other);
        (await engine.QueueDueAsync()).Should().Be(0, "the run queued before the source stopped answering is still active");
        await host.DrainAsync();
        host.Clock.Advance(TimeSpan.FromHours(1));
        (await engine.QueueDueAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Overview_ShouldShowTheEarliestEligibleStage_AndNewestStageActivity()
    {
        await using var host = await ContentSourceHost.StartAsync(new DateTimeOffset(2026, 10, 27, 10, 0, 0, TimeSpan.Zero));
        var registry = host.Registry;
        var source = EngineHost.Data(await registry.Declarer(host.Services).DeclareContentSourceAsync(new()
        {
            Spec = ContentSourceSpecs.Web("stage.example.test", ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await registry.Declarer().PublisherKeyAsync("stage.example.test") },
        })).Id;
        var pipeline = EngineHost.Data(await registry.DeclarePipelineAsync(new()
        {
            ContentSourceId = source,
            Schedules =
            [
                new() { Type = WorkType.PostPreviewCapture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(3), Stage = new() },
                new() { Type = WorkType.PostFollowUpCapture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1), Stage = new() { BatchSize = 50 } },
                new() { Type = WorkType.PostContentProcessing, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromMinutes(30), Stage = new() { BatchSize = 50, IsDisabled = true } },
            ],
        }));
        var now = host.Clock.GetUtcNow();
        await host.ExecuteAsync("UPDATE scfd.schedules SET next_due_at=@now + every_interval WHERE pipeline_id=@pipeline",
            ("now", now), ("pipeline", pipeline.Id));
        var overview = host.Overview;
        var before = EngineHost.Data(await overview.GetAllOverviewsAsync()).Single();

        before.Status.Should().Be(ContentSourceCollectionStatus.Healthy);
        before.NextPostFollowUpCaptureAt.Should().Be(now.AddHours(1));
        before.Sections.Single().Should().Match<ContentSourceSectionModel>(section => section.PostFollowUpCaptureType == WorkType.PostFollowUpCapture
            && section.NextWorkType == WorkType.PostFollowUpCapture && section.IsCollecting);

        var run = EngineHost.Data(await host.Runs.StartAsync(pipeline.Id, WorkType.PostPreviewCapture));
        var after = EngineHost.Data(await overview.GetAllOverviewsAsync()).Single();

        after.Sections.Single().LastRun.Should().Match<ContentSourceSectionRunModel>(last => last.RunId == run.Id && last.Type == WorkType.PostPreviewCapture);
        after.LastPostFollowUpCapture.Should().BeNull("a discovery run captures no post details");

        EngineHost.Data(await ContentSourceRunControls.SetAsync(host.Services, source, ContentSourceStatus.Unavailable));
        var unavailable = EngineHost.Data(await overview.GetAllOverviewsAsync()).Single();

        unavailable.Status.Should().Be(ContentSourceCollectionStatus.NeedsAttention);
        unavailable.NextPostFollowUpCaptureAt.Should().BeNull();
        unavailable.Sections.Single().PostFollowUpCaptureType.Should().BeNull();
    }

    [Theory]
    [InlineData("unavailable")]
    [InlineData("retired")]
    public async Task Redeclaration_ShouldNotOverrideContentSourceAvailability(string state)
    {
        await using var host = await EngineHost.StartAsync();
        using var scope = host.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var declaration = new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web("state.example.test", ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await registry.Declarer().PublisherKeyAsync("state.example.test") },
        };
        var source = EngineHost.Data(await registry.Declarer().DeclareContentSourceAsync(declaration)).Id;
        await host.ExecuteAsync("UPDATE scfd.content_source_settings SET status=@state::scfd.content_source_status WHERE content_source_id=@id", ("state", state), ("id", source));

        EngineHost.Data(await registry.Declarer().DeclareContentSourceAsync(declaration with { ModelProcessingModeType = ModelProcessingModeType.Off })).Id.Should().Be(source);
        (await host.ScalarAsync<string>("SELECT status FROM scfd.content_source_settings WHERE content_source_id=@id", ("id", source))).Should().Be(state);
    }
}
