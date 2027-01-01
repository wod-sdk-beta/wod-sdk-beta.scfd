using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using FetchResponse = WoD.Sdk.Beta.Be.Scfd.Collection.Fetching.FetchResponse;

namespace Scfd.Tests.Integration.Engine;

/// <summary>A pipeline's failed-run count and the automatic turn-off of its collecting schedules.</summary>
public sealed class PipelineAutoOffTests
{
    private const string Root = "https://mstar.uz/sitemap.xml";

    /// <summary>Holds a step past the longest lane pause (16 hours) so the next run can claim its work.</summary>
    private static readonly TimeSpan PastThePauses = TimeSpan.FromHours(17);

    [Fact]
    public async Task TenBlockedRuns_ShouldTurnTheCollectingSchedulesOff_AndLeaveTheProcessRowTheStateAndManualRuns()
    {
        var logger = new FakeLogger<PipelineAutoOff>();
        await using var host = await EngineHost.StartAsync(services => services.AddSingleton<ILogger<PipelineAutoOff>>(logger));
        var registration = await host.RegisterAsync(schedules:
            [Interval(WorkType.Capture), Interval(WorkType.Check, 24), Manual(WorkType.Refresh), Interval(WorkType.PostContentProcessing)]);
        await host.ExecuteAsync("UPDATE scfd.schedules SET next_due_at=@due", ("due", host.Clock.GetUtcNow().AddDays(1)));
        Block(host);

        RunModel tenth = null!;
        for (var index = 1; index <= 10; index++)
        {
            tenth = await RunAsync(host, registration.PipelineId);

            tenth.Status.Should().Be(RunStatus.Failed);
            tenth.FetchOutcomeType.Should().Be(FetchOutcomeType.Blocked);
            if (index < 10)
            {
                (await StateAsync(host, registration.PipelineId)).Should().Be(new PipelineAutoOffState(10, true, index, null));
                (await IsEnabledAsync(host, registration.PipelineId, "capture")).Should().BeTrue();
            }
        }

        (await IsEnabledAsync(host, registration.PipelineId, "capture")).Should().BeFalse();
        (await IsEnabledAsync(host, registration.PipelineId, "check")).Should().BeFalse();
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.schedules WHERE pipeline_id=@p AND next_due_at IS NOT NULL AND type IN ('capture','check')",
            ("p", registration.PipelineId))).Should().Be(0);
        (await IsEnabledAsync(host, registration.PipelineId, "refresh")).Should().BeTrue("a manual row stays");
        (await IsEnabledAsync(host, registration.PipelineId, "post_content_processing")).Should().BeTrue("a Post Content Processing row is never turned off");
        (await host.ScalarAsync<string>("SELECT status FROM scfd.pipelines WHERE id=@p", ("p", registration.PipelineId))).Should().Be("active");

        var pipeline = (await Registry(host).GetPipelineAsync(registration.PipelineId)).ValueOrThrow();

        pipeline.AutoOff.Should().NotBeNull();
        pipeline.AutoOff!.AtUtc.Should().Be(host.Clock.GetUtcNow());
        pipeline.AutoOff.RunId.Should().Be(tenth.Id);
        pipeline.AutoOff.Failures.Should().Be(10);
        pipeline.AutoOff.ReasonType.Should().Be(FetchOutcomeType.Blocked);
        (await StateAsync(host, registration.PipelineId)).Should().Be(new PipelineAutoOffState(10, true, 10, pipeline.AutoOff));
        var warning = Warnings(logger).Should().ContainSingle().Which;
        warning.Id.Id.Should().Be(1018);
        warning.GetStructuredStateValue("PipelineId").Should().Be(registration.PipelineId.ToString());
        warning.GetStructuredStateValue("FetchOutcomeType").Should().Be("blocked");
        warning.Message.Should().NotContain("http");

        (await RunAsync(host, registration.PipelineId)).Status.Should().Be(RunStatus.Failed, "a run started by hand still runs");
    }

    [Fact]
    public async Task NineBlockedRuns_ShouldNotTurnThePipelineOff_WhenARunThatCapturesComesBetweenThem()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(schedules: [Interval(WorkType.Capture)]);
        Block(host);
        for (var index = 0; index < 9; index++)
            await RunAsync(host, registration.PipelineId);
        (await StateAsync(host, registration.PipelineId)).Failures.Should().Be(9);

        Fixtures(host);
        var captured = await RunAsync(host, registration.PipelineId);

        captured.Status.Should().Be(RunStatus.Completed);
        captured.Captured.Should().Be(1);
        (await StateAsync(host, registration.PipelineId)).Failures.Should().Be(0);

        Block(host);
        for (var index = 0; index < 9; index++)
            await RunAsync(host, registration.PipelineId);
        var state = await StateAsync(host, registration.PipelineId);

        state.Failures.Should().Be(9);
        state.Off.Should().BeNull();
        (await IsEnabledAsync(host, registration.PipelineId, "capture")).Should().BeTrue();
    }

    [Fact]
    public async Task NetworkErrorAndChallengeRuns_ShouldCount_WhileACancelledRunAndANoItemsRunNeitherCountNorReset()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(schedules: [Interval(WorkType.PostPreviewCapture), Manual(WorkType.PostFollowUpCapture)]);

        Block(host, FetchOutcomeType.NetworkError);
        (await RunAsync(host, registration.PipelineId, WorkType.PostPreviewCapture)).FetchOutcomeType.Should().Be(FetchOutcomeType.NetworkError);
        (await StateAsync(host, registration.PipelineId)).Failures.Should().Be(1);
        Block(host, FetchOutcomeType.Challenge);
        (await RunAsync(host, registration.PipelineId, WorkType.PostPreviewCapture)).FetchOutcomeType.Should().Be(FetchOutcomeType.Challenge);
        (await StateAsync(host, registration.PipelineId)).Failures.Should().Be(2);

        using (var scope = host.Services.CreateScope())
        {
            var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
            var queued = EngineHost.Data(await runs.StartAsync(registration.PipelineId, WorkType.Capture));

            EngineHost.Data(await runs.CancelAsync(queued.Id)).Status.Should().Be(RunStatus.Cancelled);
        }

        (await StateAsync(host, registration.PipelineId)).Failures.Should().Be(2, "a cancelled run says nothing");

        var empty = await RunAsync(host, registration.PipelineId, WorkType.PostFollowUpCapture);

        empty.Status.Should().Be(RunStatus.Completed);
        empty.CompletionReasonType.Should().Be(RunReasonType.NoItems);
        (await StateAsync(host, registration.PipelineId)).Failures.Should().Be(2, "a run with nothing to do neither counts nor resets");

        Block(host);
        await RunAsync(host, registration.PipelineId, WorkType.PostPreviewCapture);

        (await StateAsync(host, registration.PipelineId)).Failures.Should().Be(3);
    }

    [Fact]
    public async Task ADiscoverRunThatSavedDiscoveries_ShouldStartTheCountAgain_EvenWhenItEndedFailed()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(schedules: [Interval(WorkType.PostPreviewCapture)]);
        Block(host);
        await RunAsync(host, registration.PipelineId, WorkType.PostPreviewCapture);
        await RunAsync(host, registration.PipelineId, WorkType.PostPreviewCapture);

        (await StateAsync(host, registration.PipelineId)).Failures.Should().Be(2);

        Fixtures(host);
        var found = await RunAsync(host, registration.PipelineId, WorkType.PostPreviewCapture);

        found.Discovered.Should().Be(1);

        await host.ExecuteAsync("UPDATE scfd.runs SET status='failed',completion_reason_type='detail_failures' WHERE id=@run", ("run", found.Id));

        (await StateAsync(host, registration.PipelineId)).Failures.Should().Be(0);

        Block(host);
        await RunAsync(host, registration.PipelineId, WorkType.PostPreviewCapture);

        (await StateAsync(host, registration.PipelineId)).Failures.Should().Be(1);
    }

    [Fact]
    public async Task ACaptureRunWhoseDetailsAllFail_ShouldCount_WhenOnlyItsCatalogPageFinished()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(schedules: [Interval(WorkType.Capture)]);
        Fixtures(host);
        host.Fetcher.Set("https://mstar.uz/events/1", (_, _) => Task.FromResult(new FetchResponse
        {
            OutcomeType = FetchOutcomeType.UnexpectedContent, ResourceUsage = new() { Requests = 1 },
        }));

        var unread = await RunAsync(host, registration.PipelineId);

        unread.Captured.Should().Be(0);
        unread.Failed.Should().BePositive();
        (await StateAsync(host, registration.PipelineId)).Failures.Should().Be(1, "a reader that reads no detail must not run on for ever");
    }

    [Theory]
    [InlineData(FetchOutcomeType.Blocked, 100, RunStatus.Failed, 2)]
    [InlineData(FetchOutcomeType.Gone, 100, RunStatus.Completed, 0)]
    [InlineData(FetchOutcomeType.Gone, 1, RunStatus.Partial, 0)]
    public async Task AFollowUpRunThatFindsAnAdGone_ShouldCount_OnlyWhenTheHostRefusesTheNext(
        FetchOutcomeType next,
        int maxRequests,
        RunStatus status,
        int failures)
    {
        await using var host = await EngineHost.StartAsync(services => services.Configure<ScfdEngineOptions>(options => options.MaxRequests = maxRequests));
        var registration = await host.RegisterAsync(schedules:
            [Interval(WorkType.PostPreviewCapture), Manual(WorkType.PostFollowUpCapture) with { Stage = new() { BatchSize = 2 } }]);
        string[] ads = ["https://mstar.uz/events/1", "https://mstar.uz/events/2"];
        host.Fetcher.Set(Root, "<urlset>" + string.Concat(ads.Select(ad => $"<url><loc>{ad}</loc></url>")) + "</urlset>", "application/xml");
        int asked = 0;
        foreach (var ad in ads)
            host.Fetcher.Set(ad, (_, _) => Task.FromResult(asked++ == 0 || next == FetchOutcomeType.Gone ? host.Fetcher.Response(ad, "", status: 410)
                : new FetchResponse { OutcomeType = next, ResourceUsage = new() { Requests = 1 } }));
        await RunAsync(host, registration.PipelineId, WorkType.PostPreviewCapture);
        Block(host);
        await RunAsync(host, registration.PipelineId, WorkType.PostPreviewCapture);
        (await StateAsync(host, registration.PipelineId)).Failures.Should().Be(1);

        var run = await RunAsync(host, registration.PipelineId, WorkType.PostFollowUpCapture);

        (run.Status, run.Captured + run.Unchanged).Should().Be((status, 0));
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.work_item WHERE run_id=@run AND outcome='gone'", ("run", run.Id))).Should().BePositive();
        (await StateAsync(host, registration.PipelineId)).Failures.Should().Be(failures, "a gone ad is read well, and a refusal after it saved nothing");
    }

    [Fact]
    public async Task APipelinesOwnCount_ShouldWinOverTheHostsAndZeroShouldNeverTurnItOff()
    {
        await using var host = await EngineHost.StartAsync();
        var own = await host.RegisterAsync(schedules: [Interval(WorkType.Capture)]);
        var never = await host.RegisterAsync(host: "never.example", schedules: [Interval(WorkType.Capture)]);
        using (var scope = host.Services.CreateScope())
        {
            var autoOff = scope.ServiceProvider.GetRequiredService<PipelineAutoOff>();
            (await autoOff.SetAfterAsync(own.PipelineId, 3)).ValueOrThrow().Should().Be(new PipelineAutoOffState(3, false, 0, null));
            (await autoOff.SetAfterAsync(never.PipelineId, 0)).ValueOrThrow().Should().Be(new PipelineAutoOffState(0, false, 0, null));
        }

        Block(host);
        host.Fetcher.Set("https://never.example/sitemap.xml", (_, _) => Task.FromResult(new FetchResponse { OutcomeType = FetchOutcomeType.Blocked }));

        for (var index = 1; index <= 3; index++)
            await RunAsync(host, own.PipelineId);
        var off = (await Registry(host).GetPipelineAsync(own.PipelineId)).ValueOrThrow().AutoOff;

        off.Should().NotBeNull();
        off!.Failures.Should().Be(3);
        (await IsEnabledAsync(host, own.PipelineId, "capture")).Should().BeFalse();

        for (var index = 1; index <= 15; index++)
            await RunAsync(host, never.PipelineId);
        var state = await StateAsync(host, never.PipelineId);

        state.Should().Be(new PipelineAutoOffState(0, false, 15, null));
        (await IsEnabledAsync(host, never.PipelineId, "capture")).Should().BeTrue();

        using var after = host.Services.CreateScope();
        var service = after.ServiceProvider.GetRequiredService<PipelineAutoOff>();
        (await service.SetAfterAsync(own.PipelineId, null)).ValueOrThrow().Should().Match<PipelineAutoOffState>(value => value.After == 10 && value.IsFromDefault);
        (await service.SetAfterAsync(own.PipelineId, 1001)).Should().BeOfType<Result<PipelineAutoOffState>.Failure>();
        (await service.SetAfterAsync(own.PipelineId, -1)).Should().BeOfType<Result<PipelineAutoOffState>.Failure>();
        (await service.SetAfterAsync(Guid.NewGuid(), 5)).Should().BeOfType<Result<PipelineAutoOffState>.Failure>();
        (await service.ReadAsync(Guid.NewGuid())).Should().BeOfType<Result<PipelineAutoOffState>.Failure>();
        (await IsEnabledAsync(host, own.PipelineId, "capture")).Should().BeFalse("setting the count never turns a row on");
    }

    [Fact]
    public async Task TheHostsCount_ShouldApplyToAPipelineWithNoValueOfItsOwn()
    {
        await using var host = await EngineHost.StartAsync(services => services.Configure<ScfdEngineOptions>(options => options.AutoOffAfter = 2));
        var registration = await host.RegisterAsync(schedules: [Interval(WorkType.Capture)]);
        Block(host);

        await RunAsync(host, registration.PipelineId);

        (await StateAsync(host, registration.PipelineId)).Should().Be(new PipelineAutoOffState(2, true, 1, null));

        await RunAsync(host, registration.PipelineId);

        var state = await StateAsync(host, registration.PipelineId);

        state.Off.Should().NotBeNull();
        state.Off!.Failures.Should().Be(2);
        (await IsEnabledAsync(host, registration.PipelineId, "capture")).Should().BeFalse();
    }

    [Fact]
    public async Task ARowThatFailsAtQueueTimeOnEverySlot_ShouldTurnTheRowsOffThroughTheScheduler()
    {
        var logger = new FakeLogger<PipelineAutoOff>();
        await using var host = await EngineHost.StartAsync(services => services.AddSingleton<ILogger<PipelineAutoOff>>(logger));
        var registration = await host.RegisterAsync(pipelineScope: new() { Url = "https://mstar.uz/unpublished" },
            schedules: [Interval(WorkType.PostPreviewCapture), Interval(WorkType.PostFollowUpCapture)]);
        using (var scope = host.Services.CreateScope())
            (await scope.ServiceProvider.GetRequiredService<PipelineAutoOff>().SetAfterAsync(registration.PipelineId, 3)).ValueOrThrow();

        for (var slot = 1; slot <= 3; slot++)
        {
            using var scope = host.Services.CreateScope();
            (await StateAsync(host, registration.PipelineId)).Failures.Should().Be(slot - 1);

            await scope.ServiceProvider.GetRequiredService<ScfdEngine>().QueueDueAsync();
            host.Clock.Advance(TimeSpan.FromHours(2));
        }

        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.runs WHERE pipeline_id=@p AND type='post_preview_capture' AND status='failed' AND fetch_outcome_type='capability_unavailable'",
            ("p", registration.PipelineId))).Should().Be(3);
        (await IsEnabledAsync(host, registration.PipelineId, "post_preview_capture")).Should().BeFalse();
        (await IsEnabledAsync(host, registration.PipelineId, "post_follow_up_capture")).Should().BeFalse();

        var state = await StateAsync(host, registration.PipelineId);

        state.Off.Should().NotBeNull();
        state.Off!.Failures.Should().Be(3);
        state.Off.ReasonType.Should().Be(FetchOutcomeType.CapabilityUnavailable);
        Warnings(logger).Should().ContainSingle();

        var runCount = await host.ScalarAsync<long>("SELECT count(*) FROM scfd.runs WHERE pipeline_id=@p", ("p", registration.PipelineId));
        using var after = host.Services.CreateScope();
        (await after.ServiceProvider.GetRequiredService<ScfdEngine>().QueueDueAsync()).Should().Be(0);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.runs WHERE pipeline_id=@p", ("p", registration.PipelineId)))
            .Should().Be(runCount, "a turned-off pipeline queues nothing more");
    }

    [Fact]
    public async Task TurningARowBackOn_ShouldClearTheRecordAndTheCount_AndRunsQueuedBeforeItNeverCountAgain()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(schedules: [Interval(WorkType.Capture), Interval(WorkType.Check, 24)]);
        using (var scope = host.Services.CreateScope())
            (await scope.ServiceProvider.GetRequiredService<PipelineAutoOff>().SetAfterAsync(registration.PipelineId, 3)).ValueOrThrow();
        Block(host);

        for (var index = 0; index < 2; index++)
            await RunAsync(host, registration.PipelineId);
        var pipeline = (await Registry(host).GetPipelineAsync(registration.PipelineId)).ValueOrThrow();
        var unchanged = new PipelineUpdate { Name = pipeline.Name, Scope = pipeline.Scope, Schedules = [Interval(WorkType.Capture), Interval(WorkType.Check, 24)] };
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        EngineHost.Data(await Registry(host).UpdatePipelineAsync(registration.PipelineId, unchanged));

        (await StateAsync(host, registration.PipelineId)).Failures.Should().Be(2, "saving live rows as they were resets nothing");

        var third = await RunAsync(host, registration.PipelineId);

        (await StateAsync(host, registration.PipelineId)).Off!.RunId.Should().Be(third.Id);
        (await IsEnabledAsync(host, registration.PipelineId, "capture")).Should().BeFalse();

        host.Clock.Advance(TimeSpan.FromMinutes(1));
        var resumed = EngineHost.Data(await Registry(host).UpdatePipelineAsync(registration.PipelineId, unchanged));

        resumed.AutoOff.Should().BeNull();
        resumed.Schedules.Should().OnlyContain(row => row.IsEnabled);
        (await StateAsync(host, registration.PipelineId)).Should().Be(new PipelineAutoOffState(3, false, 0, null));

        await RunAsync(host, registration.PipelineId);
        await RunAsync(host, registration.PipelineId);

        (await StateAsync(host, registration.PipelineId)).Should().Be(new PipelineAutoOffState(3, false, 2, null),
            "the three runs before the save never count again");

        var again = await RunAsync(host, registration.PipelineId);

        (await StateAsync(host, registration.PipelineId)).Off!.RunId.Should().Be(again.Id);
    }

    [Fact]
    public async Task ASetupThatTurnsARowOn_ShouldStartTheCountAgain()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(schedules: [Interval(WorkType.Capture)]);
        await host.ExecuteAsync("UPDATE scfd.schedules SET is_enabled=false WHERE pipeline_id=@p", ("p", registration.PipelineId));
        Block(host);
        await RunAsync(host, registration.PipelineId);
        await RunAsync(host, registration.PipelineId);
        (await StateAsync(host, registration.PipelineId)).Failures.Should().Be(2, "runs started by hand count while the row is off");

        host.Clock.Advance(TimeSpan.FromMinutes(1));
        using (var scope = host.Services.CreateScope())
            (await scope.ServiceProvider.GetRequiredService<IPipelineScheduleService>().TurnOnAsync(registration.PipelineId, [Interval(WorkType.Capture)]))
                .Should().BeOfType<Result.Success>();

        (await IsEnabledAsync(host, registration.PipelineId, "capture")).Should().BeTrue();
        (await StateAsync(host, registration.PipelineId)).Should().Be(new PipelineAutoOffState(10, true, 0, null));

        await RunAsync(host, registration.PipelineId);

        (await StateAsync(host, registration.PipelineId)).Failures.Should().Be(1, "the runs before the switch never count again");
    }

    [Fact]
    public async Task SavingAStageRow_ShouldClearTheRecordWhenItTurnsTheRowBackOn_AndAStartupSeedShouldLeaveATurnedOffPipelineAlone()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(schedules: [Interval(WorkType.PostPreviewCapture), Manual(WorkType.PostFollowUpCapture)]);
        using (var scope = host.Services.CreateScope())
            (await scope.ServiceProvider.GetRequiredService<PipelineAutoOff>().SetAfterAsync(registration.PipelineId, 2)).ValueOrThrow();
        Block(host);

        await RunAsync(host, registration.PipelineId, WorkType.PostPreviewCapture);
        using var services = host.Services.CreateScope();
        var stages = services.ServiceProvider.GetRequiredService<PipelineStages>();
        var pipeline = (await Registry(host).GetPipelineAsync(registration.PipelineId)).ValueOrThrow();
        var source = (await Registry(host).GetContentSourceAsync(pipeline.ContentSourceId)).ValueOrThrow();
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        (await stages.SaveAsync(pipeline, source, Stage(WorkType.PostPreviewCapture), seedOnly: false, CancellationToken.None)).ValueOrThrow();

        (await StateAsync(host, registration.PipelineId)).Failures.Should().Be(1, "saving a live row as it was resets nothing");

        await RunAsync(host, registration.PipelineId, WorkType.PostPreviewCapture);
        pipeline = (await Registry(host).GetPipelineAsync(registration.PipelineId)).ValueOrThrow();

        pipeline.AutoOff.Should().NotBeNull();
        (await IsEnabledAsync(host, registration.PipelineId, "post_preview_capture")).Should().BeFalse();

        (await stages.SaveAsync(pipeline, source, Stage(WorkType.PostPreviewCapture), seedOnly: true, CancellationToken.None)).ValueOrThrow()
            .Should().BeFalse("a startup seed never touches a turned-off pipeline");
        (await IsEnabledAsync(host, registration.PipelineId, "post_preview_capture")).Should().BeFalse();
        (await StateAsync(host, registration.PipelineId)).Off.Should().NotBeNull();

        host.Clock.Advance(TimeSpan.FromMinutes(1));
        (await stages.SaveAsync(pipeline, source, Stage(WorkType.PostPreviewCapture), seedOnly: false, CancellationToken.None)).ValueOrThrow();

        (await IsEnabledAsync(host, registration.PipelineId, "post_preview_capture")).Should().BeTrue();
        (await StateAsync(host, registration.PipelineId)).Should().Be(new PipelineAutoOffState(2, false, 0, null));
        (await Registry(host).GetPipelineAsync(registration.PipelineId)).ValueOrThrow().AutoOff.Should().BeNull();
    }

    [Fact]
    public async Task AFailedManualRunOnAPipelineThatIsAlreadyOff_ShouldWriteNoSecondRecord()
    {
        var logger = new FakeLogger<PipelineAutoOff>();
        await using var host = await EngineHost.StartAsync(services => services.AddSingleton<ILogger<PipelineAutoOff>>(logger));
        var registration = await host.RegisterAsync(schedules: [Interval(WorkType.Capture)]);
        using (var scope = host.Services.CreateScope())
            (await scope.ServiceProvider.GetRequiredService<PipelineAutoOff>().SetAfterAsync(registration.PipelineId, 2)).ValueOrThrow();
        Block(host);
        await RunAsync(host, registration.PipelineId);
        var second = await RunAsync(host, registration.PipelineId);
        var record = (await StateAsync(host, registration.PipelineId)).Off;

        record.Should().NotBeNull();
        record!.RunId.Should().Be(second.Id);

        var manual = await RunAsync(host, registration.PipelineId);

        manual.Status.Should().Be(RunStatus.Failed);
        (await StateAsync(host, registration.PipelineId)).Off.Should().Be(record);
        Warnings(logger).Should().ContainSingle();
    }

    [Fact]
    public async Task AFailedManualRunOnAPipelineThatIsAlreadyOff_ShouldLeaveARowSavedOnWithItsStageDisabled()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(schedules: [Interval(WorkType.PostPreviewCapture)]);
        using var scope = host.Services.CreateScope();
        (await scope.ServiceProvider.GetRequiredService<PipelineAutoOff>().SetAfterAsync(registration.PipelineId, 1)).ValueOrThrow();
        Block(host);
        await RunAsync(host, registration.PipelineId, WorkType.PostPreviewCapture);
        var record = (await StateAsync(host, registration.PipelineId)).Off;
        record.Should().NotBeNull();
        var pipeline = (await Registry(host).GetPipelineAsync(registration.PipelineId)).ValueOrThrow();
        var source = (await Registry(host).GetContentSourceAsync(pipeline.ContentSourceId)).ValueOrThrow();
        (await scope.ServiceProvider.GetRequiredService<PipelineStages>().SaveAsync(pipeline, source,
            Stage(WorkType.PostPreviewCapture) with { Stage = new() { BatchSize = 1, IsDisabled = true } }, seedOnly: false, CancellationToken.None)).ValueOrThrow();

        (await RunAsync(host, registration.PipelineId)).Status.Should().Be(RunStatus.Failed);

        (await StateAsync(host, registration.PipelineId)).Off.Should().Be(record, "no schedule of the pipeline ran, so none was turned off");
        (await IsEnabledAsync(host, registration.PipelineId, "post_preview_capture")).Should().BeTrue("the operator saved it so");
    }

    private static ScheduleDeclaration Interval(WorkType kind, int hours = 1)
    {
        return new()
        {
            Type = kind, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(hours),
            Stage = kind is WorkType.PostPreviewCapture or WorkType.PostFollowUpCapture or WorkType.PostContentProcessing ? new() { BatchSize = 1 } : null,
        };
    }

    private static ScheduleDeclaration Manual(WorkType kind)
    {
        return new()
        {
            Type = kind, ModeType = ScheduleModeType.Manual,
            Stage = kind is WorkType.PostPreviewCapture or WorkType.PostFollowUpCapture or WorkType.PostContentProcessing ? new() { BatchSize = 1 } : null,
        };
    }

    private static ScheduleDeclaration Stage(WorkType kind)
    {
        return Interval(kind);
    }

    private static IRegistrationBroker Registry(EngineHost host)
    {
        return host.Services.CreateScope().ServiceProvider.GetRequiredService<IRegistrationBroker>();
    }

    /// <summary>Makes the site's root page answer with a refusal or an error, and no capture.</summary>
    private static void Block(EngineHost host, FetchOutcomeType outcome = FetchOutcomeType.Blocked)
    {
        host.Fetcher.Set(Root, (_, _) => Task.FromResult(new FetchResponse
        {
            OutcomeType = outcome, ResourceUsage = new() { Requests = 1 },
            ChallengeType = outcome == FetchOutcomeType.Challenge ? ChallengeType.CaptchaTurnstile : null,
        }));
    }

    private static void Fixtures(EngineHost host)
    {
        host.Fetcher.Set(Root, "<urlset><url><loc>https://mstar.uz/events/1</loc></url></urlset>", "application/xml");
        host.Fetcher.Set("https://mstar.uz/events/1", """
            <html lang="en"><script type="application/ld+json">{"@type":"Event","@id":"#event",
            "name":"The fixture 1","description":"An event with music.","startDate":"2026-11-01T19:00:00+05:00"}</script></html>
            """);
    }

    /// <summary>Starts one run by hand after the lane's and the host's pauses, and works it off.</summary>
    private static async Task<RunModel> RunAsync(
        EngineHost host,
        Guid pipeline,
        WorkType kind = WorkType.Capture)
    {
        host.Clock.Advance(PastThePauses);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var started = EngineHost.Data(await runs.StartAsync(pipeline, kind));
        await host.DrainAsync();

        return EngineHost.Data(await runs.GetAsync(started.Id));
    }

    private static async Task<PipelineAutoOffState> StateAsync(EngineHost host, Guid pipeline)
    {
        using var scope = host.Services.CreateScope();

        return EngineHost.Data(await scope.ServiceProvider.GetRequiredService<PipelineAutoOff>().ReadAsync(pipeline));
    }

    private static Task<bool> IsEnabledAsync(
        EngineHost host,
        Guid pipeline,
        string kind)
    {
        return host.ScalarAsync<bool>("SELECT is_enabled FROM scfd.schedules WHERE pipeline_id=@p AND type=@k", ("p", pipeline), ("k", kind));
    }

    private static IEnumerable<FakeLogRecord> Warnings(FakeLogger<PipelineAutoOff> logger)
    {
        return logger.Collector.GetSnapshot().Where(record => record.Level == LogLevel.Warning);
    }
}
