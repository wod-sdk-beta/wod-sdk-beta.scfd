using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Scfd.Tests.Integration.Delivery;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Runs.Enums;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Steps.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace Scfd.Tests.Integration.Engine;

/// <summary>Exercises the engine against real durable stores and offline source fixtures.</summary>
public sealed class ScfdEngineTests
{
    [Fact]
    public async Task Discovery_ShouldReadThePublishedCatalogAndIgnoreLegacyOverrides()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(schedules:
        [
            new() { Type = WorkType.PostPreviewCapture, ModeType = ScheduleModeType.Manual, Stage = new() },
        ]);
        await host.ExecuteAsync("""
            UPDATE scfd.schedules SET stage_options=stage_options || '{"catalogUrl":"https://mstar.uz/private"}'::jsonb
            WHERE pipeline_id=@id AND type='post_preview_capture'
            """, ("id", registration.PipelineId));
        Fixtures(host, "mstar.uz", count: 1);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var run = EngineHost.Data(await runs.StartAsync(registration.PipelineId, WorkType.PostPreviewCapture));

        (await host.DrainAsync()).Should().Be(1);
        EngineHost.Data(await runs.GetAsync(run.Id)).Discovered.Should().Be(1);
        host.Fetcher.Calls.Should().Equal("https://mstar.uz/sitemap.xml");

        var custom = await host.RegisterAsync(pipelineScope: new() { Url = "https://mstar.uz/unpublished" });
        var unavailable = EngineHost.Data(await runs.StartAsync(custom.PipelineId, WorkType.PostPreviewCapture));

        unavailable.FetchOutcomeType.Should().Be(FetchOutcomeType.CapabilityUnavailable);
        (await host.DrainAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Worker_ShouldRunAStoredRun_WhenItsFrozenDocumentHasNoSelection()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync();
        Fixtures(host, "mstar.uz", count: 1);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var run = EngineHost.Data(await runs.StartAsync(registration.PipelineId));
        // A run queued before the document held the member.
        await host.ExecuteAsync("UPDATE scfd.runs SET frozen=frozen-'selection'");

        await host.DrainAsync();

        var finished = EngineHost.Data(await runs.GetAsync(run.Id));
        (finished.Status, finished.Captured).Should().Be((RunStatus.Completed, 1));
    }

    [Fact]
    public async Task PostFollowUpCapture_ShouldKeepTheBatchBacklogWhenTheHostGoesOffline()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync();
        Fixtures(host, "mstar.uz", count: 2);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        EngineHost.Data(await runs.StartAsync(registration.PipelineId, WorkType.PostPreviewCapture));

        (await host.DrainAsync()).Should().Be(1);
        foreach (var index in new[] { 1, 2 })
            host.Fetcher.Set($"https://mstar.uz/events/{index}", (_, _) => Task.FromResult(new FetchResponse
            {
                OutcomeType = FetchOutcomeType.NetworkError, Message = "Fixture DNS failure.",
                RetryAfter = TimeSpan.FromMinutes(5), ResourceUsage = new() { Requests = 1 },
            }));

        var run = EngineHost.Data(await runs.StartAsync(registration.PipelineId, WorkType.PostFollowUpCapture));

        (await host.DrainAsync()).Should().Be(1);
        EngineHost.Data(await runs.GetAsync(run.Id)).Status.Should().Be(RunStatus.Failed);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.discoveries WHERE detail_state IN ('pending','failed')")).Should().Be(2);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.step_attempts WHERE outcome='network_error' AND retry_at IS NOT NULL")).Should().Be(1);
    }

    [Fact]
    public async Task StageSwitch_ShouldGateManualAndScheduledRunsOnASubscribedPipeline()
    {
        await using var host = await EngineHost.StartAsync();
        var cadence = new ScheduleDeclaration
        {
            Type = WorkType.PostFollowUpCapture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromMinutes(5),
            Stage = new() { BatchSize = 5 },
        };
        var registration = await host.RegisterAsync(schedules: [cadence]);
        using var scope = host.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var pipeline = EngineHost.Data(await registry.GetPipelineAsync(registration.PipelineId));
        var source = EngineHost.Data(await registry.GetContentSourceAsync(pipeline.ContentSourceId));
        var stages = scope.ServiceProvider.GetRequiredService<PipelineStages>();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();

        async Task Save(ScheduleDeclaration update)
        {
            EngineHost.Data(await stages.SaveAsync(pipeline, source, update, seedOnly: false, CancellationToken.None))
                .Should().BeTrue();
        }

        await Save(cadence with { Stage = new() { BatchSize = 5, IsDisabled = true } });
        await Save(cadence with { Stage = new() { BatchSize = 7 } });
        var saved = EngineHost.Data(await registry.GetPipelineAsync(pipeline.Id)).Schedules.Single();
        var options = saved.Stage!;
        saved.IsEnabled.Should().BeTrue();
        options.BatchSize.Should().Be(7);
        options.IsDisabled.Should().BeTrue();
        (await runs.StartAsync(pipeline.Id, WorkType.PostFollowUpCapture)).Should().BeOfType<Result<RunModel>.Failure>();
        (await engine.QueueDueAsync()).Should().Be(0);

        await Save(cadence with { Stage = new() { BatchSize = 7, IsDisabled = false } });
        // A scheduled Post FollowUp Capture slot queues a run only when a discovery is due, so the section holds one.
        Fixtures(host, "mstar.uz", count: 1);
        EngineHost.Data(await runs.StartAsync(pipeline.Id, WorkType.PostPreviewCapture));

        (await host.DrainAsync()).Should().Be(1);
        EngineHost.Data(await runs.SetPausedAsync(pipeline.Id, true)).Status.Should().Be(PipelineStatus.Paused);
        (await engine.QueueDueAsync()).Should().Be(0);
        EngineHost.Data(await runs.SetPausedAsync(pipeline.Id, false)).Status.Should().Be(PipelineStatus.Active);
        (await engine.QueueDueAsync()).Should().Be(1);
        var delivery = scope.ServiceProvider.GetRequiredService<IDeliveryBroker>();
        EngineHost.Data(await delivery.GetSubscriptionAsync(registration.SubscriptionId)).PipelineId.Should().Be(pipeline.Id);
    }

    [Fact]
    public async Task StageSchedule_ShouldKeepTheChosenCapturePathAcrossSavesAndSeeds()
    {
        await using var host = await EngineHost.StartAsync();
        var capture = new ScheduleDeclaration { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(6) };
        var stage = capture with { Type = WorkType.PostFollowUpCapture, Stage = new() { BatchSize = 7 } };
        var registration = await host.RegisterAsync(schedules: [capture]);
        using var scope = host.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var pipeline = EngineHost.Data(await registry.GetPipelineAsync(registration.PipelineId));
        var source = EngineHost.Data(await registry.GetContentSourceAsync(pipeline.ContentSourceId));
        var stages = scope.ServiceProvider.GetRequiredService<PipelineStages>();

        Task<Result<bool>> Save(ScheduleDeclaration setting, bool seedOnly = false)
        {
            return stages.SaveAsync(pipeline, source, setting, seedOnly, CancellationToken.None);
        }

        EngineHost.Data(await Save(stage, seedOnly: true)).Should().BeFalse();
        EngineHost.Data(await Save(stage, seedOnly: true)).Should().BeFalse();
        Assert.IsType<Result<bool>.Failure>(await Save(stage)).Error.Message
            .Should().Be("A section runs either capture or the Post Preview Capture and Post FollowUp Capture stages.");
        EngineHost.Data(await Save(stage with { Stage = new() { BatchSize = 5, IsDisabled = true } })).Should().BeTrue();
        EngineHost.Data(await Save(stage)).Should().BeTrue("saving options at the same cadence keeps the stage disabled");

        var updated = EngineHost.Data(await registry.UpdatePipelineAsync(pipeline.Id, new()
        {
            Scope = pipeline.Scope, Schedules = [capture, stage with { Stage = null }],
        }));

        updated.Schedules.Single(row => row.Type == WorkType.PostFollowUpCapture).Stage!.IsDisabled.Should().BeTrue();

        EngineHost.Data(await registry.UpdatePipelineAsync(pipeline.Id, new()
        {
            Scope = pipeline.Scope, Schedules = [capture with { IsEnabled = false }, stage],
        }));

        EngineHost.Data(await Save(stage with { Stage = new() { BatchSize = 7, IsDisabled = false } })).Should().BeTrue();
        EngineHost.Data(await Save(stage with { Stage = new() { BatchSize = 2 } }, seedOnly: true)).Should().BeFalse();

        var saved = EngineHost.Data(await registry.GetPipelineAsync(pipeline.Id));

        saved.Schedules.Single(row => row.Type == WorkType.PostFollowUpCapture).Stage!.BatchSize.Should().Be(7);

        // A mixed row created before the policy cannot queue duplicate capture work.
        await host.ExecuteAsync("UPDATE scfd.schedules SET is_enabled=true WHERE pipeline_id=@pipeline AND type='capture'",
            ("pipeline", pipeline.Id));
        // The scheduled Post FollowUp Capture queues a run only when a discovery is due, so the section holds one.
        Fixtures(host, "mstar.uz", count: 1);
        EngineHost.Data(await scope.ServiceProvider.GetRequiredService<IRunBroker>().StartAsync(pipeline.Id, WorkType.PostPreviewCapture));

        (await host.DrainAsync()).Should().Be(1);
        (await scope.ServiceProvider.GetRequiredService<ScfdEngine>().QueueDueAsync()).Should().Be(1);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.runs WHERE pipeline_id=@pipeline AND type='capture'",
            ("pipeline", pipeline.Id))).Should().Be(0);
    }

    [Fact]
    public async Task Audit_ShouldShowTheActiveFetchAndItsCompletedOperations()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        const string url = "https://mstar.uz/sitemap.xml";
        host.Fetcher.Set(url, async (_, ct) =>
        {
            entered.TrySetResult();
            await release.Task.WaitAsync(ct);

            return new FetchResponse { OutcomeType = FetchOutcomeType.NetworkError, ResourceUsage = new() { Requests = 1 } };
        });
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var audit = scope.ServiceProvider.GetRequiredService<PipelineStages>();
        var run = EngineHost.Data(await runs.StartAsync(registration.PipelineId, WorkType.PostPreviewCapture));
        var execution = host.ProcessAsync();

        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
            var active = (await audit.AuditAsync(run.Id, 0, 10, CancellationToken.None)).Single().Operations.Single();

            active.Key.Should().Be("fetch");
            active.FinishedAtUtc.Should().BeNull();
        }
        finally
        {
            release.TrySetResult();
            await execution;
        }

        var failed = (await audit.AuditAsync(run.Id, 0, 10, CancellationToken.None)).Single().Operations.Single();

        failed.Result!.Status.Should().Be(StepOperationStatus.Failed);
        failed.FinishedAtUtc.Should().NotBeNull();
    }

    [Fact]
    public async Task Audit_ShouldIdentifyInvalidSavedCaptureShapeAtDeserialization()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync();
        Fixtures(host, "mstar.uz", count: 1);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var audit = scope.ServiceProvider.GetRequiredService<PipelineStages>();
        EngineHost.Data(await runs.StartAsync(registration.PipelineId));
        await host.DrainAsync();
        await host.ExecuteAsync("UPDATE scfd.link_readings SET fields='[]'::jsonb");
        var run = EngineHost.Data(await runs.StartAsync(registration.PipelineId, WorkType.PostContentProcessing));

        (await host.DrainAsync()).Should().Be(1);

        var operations = (await audit.AuditAsync(run.Id, 0, 10, CancellationToken.None)).Single().Operations;

        operations.Select(step => step.Key).Should().Equal("load-capture", "deserialize-capture");
        operations.Select(step => step.Result!.Status).Should().Equal(StepOperationStatus.Completed, StepOperationStatus.Failed);
        (await host.ScalarAsync<string>("SELECT last_error FROM scfd.work_item WHERE run_id=@run", ("run", run.Id)))
            .Should().Match("The processing result could not be read (*Exception).", "the stored message names the exception's type");
    }

    [Fact]
    public async Task Stages_ShouldResumeExactPendingPagesAndDetailsAfterRestart()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(limits: new() { MaxPages = 1 }, schedules:
        [
            new() { Type = WorkType.PostPreviewCapture, ModeType = ScheduleModeType.Manual, Stage = new() { BatchSize = 1 } },
            new() { Type = WorkType.PostFollowUpCapture, ModeType = ScheduleModeType.Manual, Stage = new() { BatchSize = 1 } },
            new() { Type = WorkType.PostContentProcessing, ModeType = ScheduleModeType.Manual, Stage = new() { BatchSize = 1 } },
        ]);
        const string root = "https://mstar.uz/sitemap.xml";
        const string next = "https://mstar.uz/next.xml";
        host.Fetcher.Set(root, $"<sitemapindex><sitemap><loc>{next}</loc></sitemap></sitemapindex>", "application/xml");
        host.Fetcher.Set(next, "<urlset><url><loc>https://mstar.uz/events/1</loc></url><url><loc>https://mstar.uz/events/2</loc></url></urlset>", "application/xml");
        host.Fetcher.Set("https://mstar.uz/events/1", Event("mstar.uz", 1));
        host.Fetcher.Set("https://mstar.uz/events/2", Event("mstar.uz", 2));

        async Task<RunModel> Run(WorkType kind, bool drain = true)
        {
            host.Clock.Advance(TimeSpan.FromMinutes(1));
            using var scope = host.Services.CreateScope();
            var broker = scope.ServiceProvider.GetRequiredService<IRunBroker>();
            var queued = EngineHost.Data(await broker.StartAsync(registration.PipelineId, kind));
            if (drain)
                await host.DrainAsync();

            return EngineHost.Data(await broker.GetAsync(queued.Id));
        }

        var first = await Run(WorkType.PostPreviewCapture, drain: false);

        (await host.ProcessAsync()).Should().BeTrue();
        host.Fetcher.Calls.Should().Equal(root);

        await host.RestartAsync();

        (await host.DrainAsync()).Should().Be(1);
        using (var scope = host.Services.CreateScope())
        {
            var broker = scope.ServiceProvider.GetRequiredService<IRunBroker>();
            var resumed = EngineHost.Data(await broker.GetAsync(first.Id));

            resumed.Status.Should().Be(RunStatus.Completed);
            resumed.Discovered.Should().Be(2);
        }

        host.Fetcher.Calls.Should().Equal(root, next);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.captures")).Should().Be(0);

        (await Run(WorkType.PostFollowUpCapture)).Captured.Should().Be(1);

        string pending = await host.ScalarAsync<string>("SELECT url FROM scfd.discoveries WHERE detail_state='pending'");
        await host.RestartAsync();

        (await Run(WorkType.PostFollowUpCapture)).Captured.Should().Be(1);
        host.Fetcher.Calls.Last().Should().Be(pending);
        host.Fetcher.Calls.Should().OnlyHaveUniqueItems();
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.step_attempts WHERE outcome='ok'")).Should().Be(4);

        (await Run(WorkType.PostContentProcessing)).Requests.Should().Be(0);
        (await Run(WorkType.PostContentProcessing)).Captured.Should().Be(1);
        (await Run(WorkType.PostContentProcessing)).CompletionReasonType.Should().Be(RunReasonType.NoItems);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.processing_results WHERE result IS NOT NULL")).Should().Be(2);
        host.Fetcher.Calls.Count.Should().Be(4);
    }

    [Fact]
    public async Task PageLimit_ShouldCountListingAndDetailPagesAlike_AndFinishWhatItAdmitted()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(limits: new() { MaxPages = 3 });
        host.Fetcher.Set("https://mstar.uz/sitemap.xml",
            "<sitemapindex><sitemap><loc>https://mstar.uz/first.xml</loc></sitemap></sitemapindex>", "application/xml");
        host.Fetcher.Set("https://mstar.uz/first.xml",
            "<urlset><url><loc>https://mstar.uz/events/1</loc></url><url><loc>https://mstar.uz/events/2</loc></url>"
            + "<url><loc>https://mstar.uz/events/3</loc></url></urlset>", "application/xml");
        foreach (int index in new[] { 1, 2, 3 })
            host.Fetcher.Set($"https://mstar.uz/events/{index}", Event("mstar.uz", index));
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var queued = EngineHost.Data(await runs.StartAsync(registration.PipelineId));

        (await host.DrainAsync()).Should().Be(3);

        var run = EngineHost.Data(await runs.GetAsync(queued.Id));

        run.Status.Should().Be(RunStatus.Partial);
        run.CompletionReasonType.Should().Be(RunReasonType.PageLimit);
        run.Pages.Should().Be(3);
        run.NewPosts.Should().Be(1);
        host.Fetcher.Calls.Should().Equal("https://mstar.uz/sitemap.xml", "https://mstar.uz/first.xml", "https://mstar.uz/events/1");
        // Every item it queued was read, and the limit still left pages of the listing out.
        run.Sections.Should().Equal(new RunSectionModel
        {
            Url = "https://mstar.uz/sitemap.xml", Status = RunSectionStatus.Stopped, StopReasonType = RunReasonType.PageLimit,
        });
    }

    [Fact]
    public async Task Run_ShouldSayWhatBecameOfItsListing_FromTheQueueToItsEnd()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync();
        Fixtures(host, "mstar.uz", count: 1);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        const string listing = "https://mstar.uz/sitemap.xml";

        var queued = EngineHost.Data(await runs.StartAsync(registration.PipelineId));
        queued.Sections.Should().Equal(new RunSectionModel { Url = listing, Status = RunSectionStatus.Pending });
        var cancelled = EngineHost.Data(await runs.CancelAsync(queued.Id));
        cancelled.Sections.Should().Equal(new RunSectionModel
        {
            Url = listing, Status = RunSectionStatus.NotReached, StopReasonType = RunReasonType.Cancelled,
        });
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        var next = EngineHost.Data(await runs.StartAsync(registration.PipelineId));
        await host.DrainAsync();

        EngineHost.Data(await runs.GetAsync(next.Id)).Sections.Should().Equal(
            new RunSectionModel { Url = listing, Status = RunSectionStatus.Read });
    }

    [Theory]
    [InlineData(404)]
    [InlineData(410)]
    public async Task Run_ShouldSayItsListingIsGone_WhenTheListingsAddressAnswersSo(int status)
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync();
        const string listing = "https://mstar.uz/sitemap.xml";
        host.Fetcher.Set(listing, "gone", status: status);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var queued = EngineHost.Data(await runs.StartAsync(registration.PipelineId));

        await host.DrainAsync();

        var run = EngineHost.Data(await runs.GetAsync(queued.Id));
        run.Sections.Should().Equal(new RunSectionModel
        {
            Url = listing, Status = RunSectionStatus.Stopped, StopReasonType = RunReasonType.Exhausted,
            FetchOutcomeType = FetchOutcomeType.Gone,
        });
        (run.Status, run.CompletionReasonType, run.Pages, run.Failed)
            .Should().Be((RunStatus.Completed, RunReasonType.Exhausted, 1, 0), "the run itself ends as before");
    }

    [Fact]
    public async Task Run_ShouldKeepItsListingRead_WhenOnlyAnAdOfItIsGone()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync();
        Fixtures(host, "mstar.uz", count: 2);
        host.Fetcher.Set("https://mstar.uz/events/2", "gone", status: 404);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var queued = EngineHost.Data(await runs.StartAsync(registration.PipelineId));

        await host.DrainAsync();

        EngineHost.Data(await runs.GetAsync(queued.Id)).Sections.Should().Equal(
            new RunSectionModel { Url = "https://mstar.uz/sitemap.xml", Status = RunSectionStatus.Read });
    }

    [Fact]
    public async Task PageLimit_ShouldLeaveARefreshOfKnownLinksToItsOtherBudgets()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(limits: new() { MaxPages = 3 }, schedules: [new ScheduleDeclaration { Type = WorkType.Check, ModeType = ScheduleModeType.Manual }]);
        host.Fetcher.Set("https://mstar.uz/sitemap.xml",
            "<urlset><url><loc>https://mstar.uz/events/1</loc></url><url><loc>https://mstar.uz/events/2</loc></url></urlset>",
            "application/xml");
        foreach (int index in new[] { 1, 2 })
            host.Fetcher.Set($"https://mstar.uz/events/{index}", Event("mstar.uz", index));
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        EngineHost.Data(await runs.StartAsync(registration.PipelineId));

        (await host.DrainAsync()).Should().Be(3);
        (await host.ScalarAsync<int>("SELECT (limits->>'maxPages')::int FROM scfd.pipelines WHERE id=@id",
            ("id", registration.PipelineId))).Should().Be(3);

        await host.ExecuteAsync("UPDATE scfd.pipelines SET limits=jsonb_set(limits,'{maxPages}','1') WHERE id=@id",
            ("id", registration.PipelineId));
        host.Clock.Advance(TimeSpan.FromMinutes(1));

        var refresh = EngineHost.Data(await runs.StartAsync(registration.PipelineId, WorkType.Refresh));

        (await host.DrainAsync()).Should().Be(2);

        var run = EngineHost.Data(await runs.GetAsync(refresh.Id));

        run.Status.Should().Be(RunStatus.Completed);
        run.Pages.Should().Be(2);
    }

    [Fact]
    public async Task PageLimit_ShouldAdmitDetailsWithNoLinkBeforeKnownOnes_AndStaleBeforeRecent()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(limits: new() { MaxPages = 3 });
        host.Fetcher.Set("https://mstar.uz/sitemap.xml",
            "<sitemapindex><sitemap><loc>https://mstar.uz/first.xml</loc></sitemap></sitemapindex>", "application/xml");
        host.Fetcher.Set("https://mstar.uz/first.xml",
            "<urlset><url><loc>https://mstar.uz/events/1</loc></url><url><loc>https://mstar.uz/events/2</loc></url>"
            + "<url><loc>https://mstar.uz/events/3</loc></url></urlset>", "application/xml");
        foreach (int index in new[] { 1, 2, 3 })
            host.Fetcher.Set($"https://mstar.uz/events/{index}", Event("mstar.uz", index));
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();

        async Task<string[]> RunAsync()
        {
            int before = host.Fetcher.Calls.Count;
            EngineHost.Data(await runs.StartAsync(registration.PipelineId));

            (await host.DrainAsync()).Should().Be(3);
            host.Clock.Advance(TimeSpan.FromMinutes(1));
            return [.. host.Fetcher.Calls.Skip(before)];
        }

        string[] listings = ["https://mstar.uz/sitemap.xml", "https://mstar.uz/first.xml"];
        (await RunAsync()).Should().Equal([.. listings, "https://mstar.uz/events/1"]);
        (await RunAsync()).Should().Equal([.. listings, "https://mstar.uz/events/2"], "event 1 is known, event 2 is not");
        (await RunAsync()).Should().Equal([.. listings, "https://mstar.uz/events/3"]);
        // Every event is known and was read within the last 6 hours, so the page's order decides.
        (await RunAsync()).Should().Equal([.. listings, "https://mstar.uz/events/1"]);

        await host.ExecuteAsync("""
            UPDATE scfd.link_schedule SET last_seen_at=@old WHERE link_id IN (SELECT id FROM scfd.post_links WHERE url LIKE '%/events/2%')
            """, ("old", host.Clock.GetUtcNow().AddHours(-7)));

        (await RunAsync()).Should().Equal([.. listings, "https://mstar.uz/events/2"], "event 2 alone is stale, so it leads the known ones");
    }

    [Fact]
    public async Task Backoff_ShouldDouble_WhenTheLaneIsRefusedAgainWithNoSuccessBetween()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync();
        Fixtures(host, "mstar.uz", count: 1);
        // The first step is refused: a step that succeeds would end the streak.
        host.Fetcher.Set("https://mstar.uz/sitemap.xml", (_, _) => Task.FromResult(new FetchResponse
        {
            OutcomeType = FetchOutcomeType.Challenge, ChallengeType = ChallengeType.CaptchaTurnstile, ResourceUsage = new() { Requests = 1 },
        }));
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();

        foreach (int minutes in new[] { 15, 30, 60 })
        {
            EngineHost.Data(await runs.StartAsync(registration.PipelineId));
            (await host.ProcessAsync()).Should().BeTrue();
            (await host.ScalarAsync<DateTimeOffset>("SELECT max(paused_until) FROM scfd.host_lane WHERE host_key='mstar.uz'"))
                .Should().Be(host.Clock.GetUtcNow().AddMinutes(minutes));
            host.Clock.Advance(TimeSpan.FromMinutes(minutes + 1));
        }
    }

    [Fact]
    public async Task Backoff_ShouldRestartFromTheFirstStep_AfterASuccessfulNetworkStepOnTheLane()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync();
        Fixtures(host, "mstar.uz", count: 2);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();

        async Task RefuseAsync()
        {
            var run = EngineHost.Data(await runs.StartAsync(registration.PipelineId));
            await host.ProcessAsync();
            host.Fetcher.Set("https://mstar.uz/events/1", (_, _) => Task.FromResult(new FetchResponse
            {
                OutcomeType = FetchOutcomeType.Challenge, ChallengeType = ChallengeType.CaptchaTurnstile, ResourceUsage = new() { Requests = 1 },
            }));
            await host.ExecuteAsync("UPDATE scfd.work_item SET priority=4 WHERE run_id=@run AND target='https://mstar.uz/events/1'", ("run", run.Id));

            (await host.ProcessAsync()).Should().BeTrue();
            EngineHost.Data(await runs.GetAsync(run.Id)).FetchOutcomeType.Should().Be(FetchOutcomeType.Challenge);
        }

        Task<DateTimeOffset> PausedUntil()
        {
            return host.ScalarAsync<DateTimeOffset>(
                "SELECT max(paused_until) FROM scfd.host_lane WHERE host_key='mstar.uz'");
        }

        Task<int> Failures()
        {
            return host.ScalarAsync<int>(
                "SELECT max(consecutive_failures) FROM scfd.host_lane WHERE host_key='mstar.uz'");
        }

        await RefuseAsync();

        (await PausedUntil()).Should().Be(host.Clock.GetUtcNow().AddMinutes(15));
        (await Failures()).Should().Be(1);

        host.Clock.Advance(TimeSpan.FromMinutes(16));
        Fixtures(host, "mstar.uz", count: 2);
        EngineHost.Data(await runs.StartAsync(registration.PipelineId));

        (await host.DrainAsync()).Should().Be(3);
        (await Failures()).Should().Be(0, "a successful step ended the streak");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.host_lane WHERE host_key='mstar.uz' AND last_challenge_type IS NOT NULL"))
            .Should().Be(0);

        host.Clock.Advance(TimeSpan.FromMinutes(16));
        await RefuseAsync();

        (await PausedUntil()).Should().Be(host.Clock.GetUtcNow().AddMinutes(15), "the second refusal is a first step again, not a second");
        (await Failures()).Should().Be(1);
    }

    [Fact]
    public async Task Scheduler_ShouldStampLastQueuedOnlyWhenASlotInsertedARun()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(schedules:
        [new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromMinutes(5), TimeZone = "Asia/Tashkent" }]);
        Fixtures(host, "mstar.uz", count: 1);
        using var scope = host.Services.CreateScope();
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();

        Task<DateTimeOffset?> Stamp()
        {
            return host.ScalarAsync<DateTimeOffset?>(
                "SELECT last_queued_at FROM scfd.schedules WHERE pipeline_id=@pipeline", ("pipeline", registration.PipelineId));
        }

        DateTimeOffset first = host.Clock.GetUtcNow();

        (await engine.QueueDueAsync()).Should().Be(1);
        (await Stamp()).Should().Be(first);

        host.Clock.Advance(TimeSpan.FromMinutes(10));
        await engine.QueueDueAsync();

        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.runs WHERE pipeline_id=@pipeline", ("pipeline", registration.PipelineId)))
            .Should().Be(1, "the first run is still active, so the missed slot queued nothing");
        (await Stamp()).Should().Be(first, "no run was queued, so the schedule does not look freshly queued");
        (await host.ScalarAsync<DateTimeOffset>("SELECT next_due_at FROM scfd.schedules WHERE pipeline_id=@pipeline", ("pipeline", registration.PipelineId)))
            .Should().Be(host.Clock.GetUtcNow().AddMinutes(5), "the slot still passes");

        await host.DrainAsync();
        host.Clock.Advance(TimeSpan.FromMinutes(10));
        (await engine.QueueDueAsync()).Should().Be(1);
        (await Stamp()).Should().Be(host.Clock.GetUtcNow());
    }

    [Fact]
    public async Task EditingAFilter_ShouldPreserveQueuedScopeAndUseNewScopeForTheNextRun()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(readMethod: ContentSourceReadMethod.Page,
            pipelineScope: new() { Url = "https://mstar.uz/old?city=1" });
        host.Fetcher.Set("https://mstar.uz/old?city=1", Event("mstar.uz", 1));
        host.Fetcher.Set("https://mstar.uz/new?city=2", Event("mstar.uz", 2));
        using var scope = host.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        EngineHost.Data(await runs.StartAsync(registration.PipelineId));
        EngineHost.Data(await registry.UpdatePipelineAsync(registration.PipelineId, new()
        {
            Scope = new() { Url = "https://mstar.uz/new?city=2" }, Schedules = [],
        }));
        await host.DrainAsync();

        host.Fetcher.Calls.Should().Equal("https://mstar.uz/old?city=1");
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        EngineHost.Data(await runs.StartAsync(registration.PipelineId));
        await host.DrainAsync();

        host.Fetcher.Calls.Should().Equal("https://mstar.uz/old?city=1", "https://mstar.uz/new?city=2");
    }

    [Fact]
    public async Task DisablingASchedule_ShouldStopNewScheduledRunsAndKeepItsIdentifier()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(schedules:
            [new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromMinutes(5) }]);
        using var scope = host.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var before = EngineHost.Data(await registry.GetPipelineAsync(registration.PipelineId));
        var after = EngineHost.Data(await registry.UpdatePipelineAsync(registration.PipelineId, new() { Scope = before.Scope, Schedules = [] }));

        after.Schedules.Single().Id.Should().Be(before.Schedules.Single().Id);
        (await scope.ServiceProvider.GetRequiredService<ScfdEngine>().QueueDueAsync()).Should().Be(0);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.runs")).Should().Be(0);
    }

    [Fact]
    public async Task DiscoveringANewMissingPage_ShouldFinishWithoutCreatingADeletionForAnUnknownLink()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync();
        Fixtures(host, "mstar.uz", count: 1);
        host.Fetcher.Set("https://mstar.uz/events/1", string.Empty, status: 404);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var run = EngineHost.Data(await runs.StartAsync(registration.PipelineId));

        (await host.DrainAsync()).Should().Be(2);
        EngineHost.Data(await runs.GetAsync(run.Id)).Status.Should().Be(RunStatus.Completed);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.captures")).Should().Be(0);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.link_events")).Should().Be(0);
    }

    [Fact]
    public async Task Scheduler_ShouldRejectAMismatchedContentSourceHostWithoutCreatingAnOrphanRun()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(pipelineScope: new() { Url = "https://other.example/sitemap.xml" }, schedules:
        [new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromMinutes(5) }]);
        using var scope = host.Services.CreateScope();
        (await scope.ServiceProvider.GetRequiredService<ScfdEngine>().QueueDueAsync()).Should().Be(0);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.runs WHERE pipeline_id=@pipeline", ("pipeline", registration.PipelineId))).Should().Be(0);
        host.Fetcher.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task Capture_ShouldApplyScopeParametersToTheActualFetchTarget()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(readMethod: ContentSourceReadMethod.Page, pipelineScope: new()
        {
            Url = "https://mstar.uz/event?lang=ru", Parameters = new Dictionary<string, string> { ["lang"] = "uz", ["city"] = "Toshkent markaz" },
        });
        const string target = "https://mstar.uz/event?city=Toshkent%20markaz&lang=uz";
        host.Fetcher.Set(target, Event("mstar.uz", 1));
        using var scope = host.Services.CreateScope();
        EngineHost.Data(await scope.ServiceProvider.GetRequiredService<IRunBroker>().StartAsync(registration.PipelineId));

        (await host.DrainAsync()).Should().Be(1);
        host.Fetcher.Calls.Should().Equal(target);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public async Task Capture_ShouldRespectTheRemainingItemBudgetAcrossMultiEventPages(int maxItems)
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(limits: new() { MaxItems = maxItems });
        host.Fetcher.Set("https://mstar.uz/sitemap.xml", "<urlset><url><loc>https://mstar.uz/events/1</loc></url><url><loc>https://mstar.uz/events/2</loc></url></urlset>", "application/xml");
        for (var page = 1; page <= 2; page++)
        {
            var first = $"{{\"@type\":\"Event\",\"@id\":\"#one\",\"name\":\"The fixture {page} one\",\"startDate\":\"2026-11-0{page}\"}}";
            var second = $"{{\"@type\":\"Event\",\"@id\":\"#two\",\"name\":\"The fixture {page} two\",\"startDate\":\"2026-11-0{page}\"}}";
            host.Fetcher.Set($"https://mstar.uz/events/{page}", $"<script type='application/ld+json'>[{first},{second}]</script>");
        }
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var run = EngineHost.Data(await runs.StartAsync(registration.PipelineId));
        await host.DrainAsync();

        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.captures")).Should().Be(maxItems);

        var complete = EngineHost.Data(await runs.GetAsync(run.Id));

        complete.Status.Should().Be(RunStatus.Partial);
        complete.CompletionReasonType.Should().Be(RunReasonType.ItemLimit);
    }

    [Theory]
    [InlineData("mstar.uz")]
    [InlineData("voyage.uz")]
    public async Task SitemapCapture_ShouldDeliverEachFixtureOnceAndSkipUnchangedContent(string site)
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(site);
        Fixtures(host, site, count: 2);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var delivery = scope.ServiceProvider.GetRequiredService<IDeliveryBroker>();
        var first = EngineHost.Data(await runs.StartAsync(registration.PipelineId));

        (await host.DrainAsync()).Should().Be(3);

        var complete = EngineHost.Data(await runs.GetAsync(first.Id));

        complete.Status.Should().Be(RunStatus.Completed);
        complete.Captured.Should().Be(2);

        var page = await delivery.PullUntilAsync(registration.SubscriptionId, page => page.Data.Count >= 2, null, 100);

        page.Data.Count(item => item.Type == DeliveryEventType.PostNew).Should().Be(2);
        page.Data.Should().OnlyHaveUniqueItems(item => item.ItemId);
        page.Data.Should().OnlyContain(item => item.Data != null);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.captures")).Should().Be(2);

        host.Clock.Advance(TimeSpan.FromMinutes(1));
        var second = EngineHost.Data(await runs.StartAsync(registration.PipelineId));

        second.Id.Should().NotBe(first.Id);
        (await host.DrainAsync()).Should().Be(3);

        var reread = EngineHost.Data(await runs.GetAsync(second.Id));

        reread.Captured.Should().Be(0);
        reread.Unchanged.Should().Be(2);
        EngineHost.Data(await delivery.PullAsync(registration.SubscriptionId, page.Next)).Data.Should().BeEmpty();
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.captures")).Should().Be(2);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subscription_event WHERE type='post.new'")).Should().Be(2);
    }

    [Fact]
    public async Task Check_ShouldMoveAMissingFixtureFromLiveToSuspectThenGone()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(schedules: [new ScheduleDeclaration { Type = WorkType.Check, ModeType = ScheduleModeType.Manual }]);
        Fixtures(host, "mstar.uz", count: 1);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var posts = scope.ServiceProvider.GetRequiredService<IPostBroker>();
        EngineHost.Data(await runs.StartAsync(registration.PipelineId));
        await host.DrainAsync();
        var post = EngineHost.Data(await posts.GetAllPostsAsync()).Single();

        post.Status.Should().Be(PostStatus.Live);
        host.Fetcher.Set("https://mstar.uz/events/1", string.Empty, status: 404);

        host.Clock.Advance(TimeSpan.FromHours(6));
        EngineHost.Data(await runs.StartAsync(registration.PipelineId, WorkType.Check));

        (await host.DrainAsync()).Should().Be(1);
        EngineHost.Data(await posts.GetPostAsync(post.Id)).Status.Should().Be(PostStatus.Suspect);

        host.Clock.Advance(TimeSpan.FromHours(6));
        EngineHost.Data(await runs.StartAsync(registration.PipelineId, WorkType.Check));
        await host.DrainAsync();

        EngineHost.Data(await posts.GetPostAsync(post.Id)).Status.Should().Be(PostStatus.Gone);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.link_events WHERE to_state IN ('suspect','gone')")).Should().Be(2);
    }

    [Fact]
    public async Task ReclaimedLease_ShouldResumeADurableSweepWithoutDuplicateCaptures()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync();
        Fixtures(host, "mstar.uz", count: 2);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var run = EngineHost.Data(await runs.StartAsync(registration.PipelineId));

        (await host.ProcessAsync()).Should().BeTrue(); // Enumeration has durably committed its frontier.

        await host.ExecuteAsync("""
            UPDATE scfd.work_item SET state='running',lease_owner='dead-worker',lease_until=@until,attempts=1
            WHERE id=(SELECT id FROM scfd.work_item WHERE run_id=@run AND step='detail' ORDER BY id LIMIT 1)
            """, ("until", host.Clock.GetUtcNow().AddSeconds(30)), ("run", run.Id));

        (await host.ProcessAsync()).Should().BeFalse("the abandoned host claim is still leased");
        host.Clock.Advance(TimeSpan.FromSeconds(31));
        (await host.DrainAsync()).Should().Be(2);
        EngineHost.Data(await runs.GetAsync(run.Id)).Status.Should().Be(RunStatus.Completed);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.work_item WHERE run_id=@run AND state='done'", ("run", run.Id))).Should().Be(3);
        (await host.ScalarAsync<int>("SELECT max(attempts) FROM scfd.work_item WHERE run_id=@run", ("run", run.Id))).Should().Be(2);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.captures")).Should().Be(2);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subscription_event WHERE type='post.new'")).Should().Be(2);
    }

    [Fact]
    public async Task Challenge_ShouldFailTheRunAndPauseTheHostWithoutRetrying()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync();
        Fixtures(host, "mstar.uz", count: 2);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var run = EngineHost.Data(await runs.StartAsync(registration.PipelineId));
        await host.ProcessAsync();
        host.Fetcher.Set("https://mstar.uz/events/1", (_, _) => Task.FromResult(new WoD.Sdk.Beta.Be.Scfd.Collection.Fetching.FetchResponse
        {
            OutcomeType = FetchOutcomeType.Challenge, ChallengeType = ChallengeType.CaptchaTurnstile, RetryAfter = TimeSpan.FromMinutes(20),
        }));
        // Pick the challenged target regardless of random UUIDv7 suffix ordering.
        await host.ExecuteAsync("UPDATE scfd.work_item SET priority=4 WHERE run_id=@run AND target='https://mstar.uz/events/1'", ("run", run.Id));

        (await host.ProcessAsync()).Should().BeTrue();
        (await host.ProcessAsync()).Should().BeFalse();

        var complete = EngineHost.Data(await runs.GetAsync(run.Id));

        complete.Status.Should().Be(RunStatus.Failed);
        complete.FetchOutcomeType.Should().Be(FetchOutcomeType.Challenge);
        host.Fetcher.Calls.Should().HaveCount(2);
        (await host.ScalarAsync<DateTimeOffset>("SELECT paused_until FROM scfd.host_lane WHERE host_key='mstar.uz'"))
            .Should().BeOnOrAfter(host.Clock.GetUtcNow().AddMinutes(20));
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.captures")).Should().Be(0);
    }

    [Fact]
    public async Task ExpiredOwner_ShouldDiscardItsLateResultBeforeAReplacementCommits()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync();
        Fixtures(host, "mstar.uz", count: 1);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var run = EngineHost.Data(await runs.StartAsync(registration.PipelineId));
        await host.ProcessAsync();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        host.Fetcher.Set("https://mstar.uz/events/1", async (_, _) =>
        {
            entered.SetResult();
            await release.Task;

            return host.Fetcher.Response("https://mstar.uz/events/1", Event("mstar.uz", 1));
        });
        var oldOwner = host.ProcessAsync();
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        host.Clock.Advance(TimeSpan.FromSeconds(31));
        release.SetResult();
        (await oldOwner).Should().BeTrue();
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.captures")).Should().Be(0, "the completion fence rejects an expired owner");
        host.Fetcher.Set("https://mstar.uz/events/1", Event("mstar.uz", 1));
        (await host.ProcessAsync()).Should().BeTrue();
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.captures")).Should().Be(1);
        EngineHost.Data(await runs.GetAsync(run.Id)).Status.Should().Be(RunStatus.Completed);
    }

    [Fact]
    public async Task LateOwner_ShouldSaveNothing_WhenAReplacementHoldsTheItem()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync();
        Fixtures(host, "mstar.uz", count: 1);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var run = EngineHost.Data(await runs.StartAsync(registration.PipelineId));
        await host.ProcessAsync();
        TaskCompletionSource[] entered = [new(TaskCreationOptions.RunContinuationsAsynchronously), new(TaskCreationOptions.RunContinuationsAsynchronously)];
        TaskCompletionSource[] release = [new(TaskCreationOptions.RunContinuationsAsynchronously), new(TaskCreationOptions.RunContinuationsAsynchronously)];
        int calls = -1;
        host.Fetcher.Set("https://mstar.uz/events/1", async (_, _) =>
        {
            int call = Interlocked.Increment(ref calls);
            entered[call].SetResult();
            await release[call].Task;

            return host.Fetcher.Response("https://mstar.uz/events/1", Event("mstar.uz", 1));
        });
        var oldOwner = host.ProcessAsync();
        await entered[0].Task.WaitAsync(TimeSpan.FromSeconds(30));
        host.Clock.Advance(TimeSpan.FromSeconds(31));
        var replacement = host.ProcessAsync();
        await entered[1].Task.WaitAsync(TimeSpan.FromSeconds(30));

        release[0].SetResult();
        await oldOwner;
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.captures")).Should().Be(0, "the replacement owns the item now");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.work_item WHERE run_id=@run AND state='running'", ("run", run.Id))).Should().Be(1);

        release[1].SetResult();
        await replacement;
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.captures")).Should().Be(1);
        EngineHost.Data(await runs.GetAsync(run.Id)).Status.Should().Be(RunStatus.Completed);
    }

    [Fact]
    public async Task Cancel_ShouldDiscardTheResult_WhenTheClaimIsStillAtWork()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync();
        Fixtures(host, "mstar.uz", count: 1);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var run = EngineHost.Data(await runs.StartAsync(registration.PipelineId));
        await host.ProcessAsync();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        host.Fetcher.Set("https://mstar.uz/events/1", async (_, _) =>
        {
            entered.SetResult();
            await release.Task;

            return host.Fetcher.Response("https://mstar.uz/events/1", Event("mstar.uz", 1));
        });
        var claim = host.ProcessAsync();
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(30));
        EngineHost.Data(await runs.CancelAsync(run.Id)).Status.Should().Be(RunStatus.Cancelled);

        release.SetResult();
        await claim;

        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.captures")).Should().Be(0);
        EngineHost.Data(await runs.GetAsync(run.Id)).Status.Should().Be(RunStatus.Cancelled);
    }

    [Theory]
    [InlineData(WorkType.Capture)]
    [InlineData(WorkType.PostPreviewCapture)]
    [InlineData(WorkType.PostFollowUpCapture)]
    [InlineData(WorkType.Check)]
    public async Task Item_ShouldWaitAMinuteAtATime_WhileNoHostReadsItsStep(WorkType type)
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(schedules: [new() { Type = WorkType.Check, ModeType = ScheduleModeType.Manual }]);
        Fixtures(host, "mstar.uz", count: 1);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        if (type is WorkType.PostFollowUpCapture or WorkType.Check)
            EngineHost.Data(await runs.StartAsync(registration.PipelineId, type == WorkType.Check ? WorkType.Capture : WorkType.PostPreviewCapture));
        await host.DrainAsync();
        host.Clock.Advance(TimeSpan.FromDays(1));
        int asked = host.Fetcher.Calls.Count;
        var run = EngineHost.Data(await runs.StartAsync(registration.PipelineId, type));
        await UseReaderAsync(host, run.Id, "newer-release");

        for (int minute = 0; minute <= ScfdEngine.MaxAttemptsPerItem; minute++)
        {
            (await host.DrainAsync()).Should().Be(1, "this host only finds that another one has to read it");
            host.Clock.Advance(TimeSpan.FromSeconds(59));
            (await host.ProcessAsync()).Should().BeFalse();
            host.Clock.Advance(TimeSpan.FromSeconds(1));
        }

        var waiting = EngineHost.Data(await runs.GetAsync(run.Id));
        (waiting.Status, waiting.Failed, waiting.Pages, waiting.FetchOutcomeType).Should().Be((RunStatus.Running, 0, 0, (FetchOutcomeType?)null));
        host.Fetcher.Calls.Should().HaveCount(asked);
        (await host.ScalarAsync<int>("SELECT COALESCE((SELECT max(detail_attempts) FROM scfd.discoveries),0)+COALESCE((SELECT max(fail_count) FROM scfd.link_schedule),0)")).Should().Be(0);
        await UseReaderAsync(host, run.Id, "generic-site");

        (await host.DrainAsync()).Should().BePositive();

        EngineHost.Data(await runs.GetAsync(run.Id)).Status.Should().Be(RunStatus.Completed);
        host.Fetcher.Calls.Count.Should().BeGreaterThan(asked, "the host that has the reader reads the item");
    }

    [Fact]
    public async Task Item_ShouldFail_WhenNoHostReadItsStepForAsLongAsItsRunMayWork()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(limits: new() { MaxDuration = TimeSpan.FromMinutes(3) });
        Fixtures(host, "mstar.uz", count: 1);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var run = EngineHost.Data(await runs.StartAsync(registration.PipelineId));
        await host.ProcessAsync();
        host.Clock.Advance(TimeSpan.FromHours(2)); // A wait for the host, which is no part of the run's time.
        await UseReaderAsync(host, run.Id, "retired");
        var from = host.Clock.GetUtcNow();

        while (EngineHost.Data(await runs.GetAsync(run.Id)).FinishedAtUtc is null && host.Clock.GetUtcNow() - from < TimeSpan.FromMinutes(10))
            if (!await host.ProcessAsync())
                host.Clock.Advance(TimeSpan.FromSeconds(30));

        var failed = EngineHost.Data(await runs.GetAsync(run.Id));
        (failed.Status, failed.Failed, failed.FetchOutcomeType, failed.FinishedAtUtc - from)
            .Should().Be((RunStatus.Failed, 1, (FetchOutcomeType?)FetchOutcomeType.CapabilityUnavailable, (TimeSpan?)TimeSpan.FromMinutes(3)));
        failed.Message!.Should().Be("No broker is registered for the frozen step.");
        (await host.ScalarAsync<bool>("SELECT paused_until IS NULL FROM scfd.host_lane WHERE host_key='mstar.uz'")).Should().BeTrue("the host is not at fault");
    }

    [Fact]
    public async Task Item_ShouldWaitAgain_WhenAHostThatHasItsReaderPutItBackMeanwhile()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync();
        Fixtures(host, "mstar.uz", count: 1);
        host.Fetcher.Set("https://mstar.uz/sitemap.xml", (_, _) => Task.FromResult(new FetchResponse
        {
            OutcomeType = FetchOutcomeType.FetchTimeout, IsDeferred = true, RetryAfter = TimeSpan.FromHours(2),
        }));
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var run = EngineHost.Data(await runs.StartAsync(registration.PipelineId, WorkType.PostPreviewCapture));
        foreach (string reader in new[] { "newer-release", "generic-site", "newer-release" })
        {
            await UseReaderAsync(host, run.Id, reader);
            (await host.ProcessAsync()).Should().BeTrue();
            host.Clock.Advance(reader == "generic-site" ? TimeSpan.FromHours(2) : TimeSpan.FromMinutes(1));
        }

        var waiting = EngineHost.Data(await runs.GetAsync(run.Id));
        (waiting.Status, waiting.Failed).Should().Be((RunStatus.Running, 0), "a host asked for the item since this one first found no reader");
        (await host.ScalarAsync<bool>("SELECT bool_and(completed_at IS NULL) FROM scfd.catalog_pages")).Should().BeTrue("nobody read the page");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LateResult_ShouldAddItsCostToItsRunAndChangeNothingElse_WhenItsClaimWasLost(bool isRunCancelled)
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync();
        Fixtures(host, "mstar.uz", count: 1);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var run = EngineHost.Data(await runs.StartAsync(registration.PipelineId));
        await host.ProcessAsync();
        var before = EngineHost.Data(await runs.GetAsync(run.Id));
        string rows = string.Empty;
        host.Fetcher.Set("https://mstar.uz/events/1", async (_, _) =>
        {
            if (isRunCancelled)
                EngineHost.Data(await runs.CancelAsync(run.Id));
            else
                host.Clock.Advance(TimeSpan.FromSeconds(31));
            rows = await host.ScalarAsync<string>(EngineRules.Digest);

            return host.Fetcher.Response("https://mstar.uz/events/1", "late");
        });

        (await host.ProcessAsync()).Should().BeTrue();

        var after = EngineHost.Data(await runs.GetAsync(run.Id));
        (after.Requests, after.Bytes).Should().Be((before.Requests + 1, before.Bytes + 4), "the host answered it");
        (await host.ScalarAsync<string>("""
            SELECT string_agg(u.resource||' '||u.units::int,', ' ORDER BY u.resource) FROM scfd.resource_usage u
            JOIN scfd.work_item w ON w.id=u.work_item_id WHERE w.step='detail'
            """)).Should().Be("bytes 4, requests 1");
        (await host.ScalarAsync<string>(EngineRules.Digest)).Should().Be(rows, "a late result saves nothing and ends nothing");
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    [InlineData(true, 0)]
    public async Task Result_ShouldBeCountedOnce_WhenItIsDeliveredTwice(bool isLate, int requests)
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync();
        using var scope = host.Services.CreateScope();
        EngineHost.Data(await scope.ServiceProvider.GetRequiredService<IRunBroker>().StartAsync(registration.PipelineId));
        var claim = (await scope.ServiceProvider.GetRequiredService<ScfdEngine>().ClaimAsync(ScfdEngine.ClaimPoolType.Shared, CancellationToken.None))!;
        if (isLate)
            host.Clock.Advance(TimeSpan.FromSeconds(31));
        // A model's answer names its price alone.
        var result = new StepResult { OutcomeType = FetchOutcomeType.Ok, ResourceUsage = new() { Requests = requests, Bytes = 40 * requests, EstimatedUsd = 0.25m } };

        for (int delivery = 0; delivery < 2; delivery++)
            await scope.ServiceProvider.GetRequiredService<WorkCompletion>().CompleteAsync(claim, result, [], null, 200,
                new StepTrace(scope.ServiceProvider.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey), claim.Item, claim.Owner,
                    scope.ServiceProvider.GetRequiredService<IUtcClock>(), NullLogger.Instance, CancellationToken.None),
                null, CancellationToken.None, retryProcessing: true, resumableCapture: false);

        (await host.ScalarAsync<string>("SELECT concat_ws(' ',requests,bytes,cost_usd_est::numeric(6,2)) FROM scfd.runs")).Should().Be($"{requests} {40 * requests} 0.25");
        (await host.ScalarAsync<long>("SELECT COALESCE(sum(units),0)::bigint FROM scfd.resource_usage")).Should().Be(41 * requests);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Completion_ShouldSaveNothing_WhenItsClaimExpiresWhileItWaits(bool isPostsLock)
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync();
        Fixtures(host, "mstar.uz", count: 1);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();
        EngineHost.Data(await runs.StartAsync(registration.PipelineId));
        await host.ProcessAsync();
        var claim = await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Shared, CancellationToken.None);
        await using var rival = new NpgsqlConnection(host.ConnectionString);
        await rival.OpenAsync();
        await using var held = await rival.BeginTransactionAsync();
        await using (var take = new NpgsqlCommand(isPostsLock ? AdvisoryLocks.LockPosts : "SELECT 1 FROM scfd.runs FOR NO KEY UPDATE", rival, held))
            await take.ExecuteNonQueryAsync();
        var completing = engine.ExecuteAsync(claim!, CancellationToken.None);
        await PostsLock.WaitForWaitersAsync(host.ConnectionString, 1);

        host.Clock.Advance(TimeSpan.FromSeconds(31));
        await held.RollbackAsync();
        await completing;

        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.captures")).Should().Be(0, "the lease ran out before the completion had its locks");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.work_item WHERE state='running'")).Should().Be(1);
    }

    [Fact]
    public async Task Completion_ShouldStoreNothingAndCountItsPageOnce_WhenItFailsBeforeItsCommit()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync();
        Fixtures(host, "mstar.uz", count: 1);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var run = EngineHost.Data(await runs.StartAsync(registration.PipelineId));
        await host.ProcessAsync();
        // The item's own write fails, after its capture, its observation and its delivery were written.
        await host.ExecuteAsync("""
            CREATE FUNCTION scfd.fixture_fail_item() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'the store went away'; END $$;
            CREATE TRIGGER fixture_fail_item BEFORE UPDATE OF state ON scfd.work_item
              FOR EACH ROW WHEN (NEW.state='done') EXECUTE FUNCTION scfd.fixture_fail_item();
            """);

        await host.Invoking(engine => engine.ProcessAsync()).Should().ThrowAsync<PostgresException>();

        (await host.ScalarAsync<string>("""
            SELECT concat_ws(' ',(SELECT count(*) FROM scfd.captures),(SELECT count(*) FROM scfd.posts),
              (SELECT count(*) FROM scfd.link_check_log),(SELECT count(*) FROM scfd.subscription_event))
            """)).Should().Be("0 0 0 0");
        await host.ExecuteAsync("DROP TRIGGER fixture_fail_item ON scfd.work_item");
        host.Clock.Advance(TimeSpan.FromSeconds(31));
        await host.DrainAsync();
        var complete = EngineHost.Data(await runs.GetAsync(run.Id));
        (complete.Status, complete.Captured, complete.Unchanged, complete.NewPosts, complete.Requests)
            .Should().Be((RunStatus.Completed, 1, 0, 1, 2), "the lost attempt left nothing to count twice");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subscription_event WHERE type='post.new'")).Should().Be(1);
    }

    [Theory]
    [InlineData(WorkType.Capture, 1, 0)]
    [InlineData(WorkType.PostPreviewCapture, 0, 2)]
    public async Task Completion_ShouldStoreTheFetchedPage_WhenItsRunMeetsTheTimeBudgetMeanwhile(
        WorkType type,
        int captures,
        int listings)
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(limits: new() { MaxDuration = TimeSpan.FromSeconds(10) });
        Fixtures(host, "mstar.uz", count: 2);
        // One read outlasts the run's budget but not its claim: the listing page of a preview, or whichever ad a capture reads first.
        if (type == WorkType.Capture)
        {
            Slow(host, "https://mstar.uz/events/1", Event("mstar.uz", 1), "text/html");
            Slow(host, "https://mstar.uz/events/2", Event("mstar.uz", 2), "text/html");
        }
        else
            Slow(host, "https://mstar.uz/sitemap.xml",
                "<urlset><url><loc>https://mstar.uz/events/1</loc></url><url><loc>https://mstar.uz/events/2</loc></url></urlset>", "application/xml");
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var run = EngineHost.Data(await runs.StartAsync(registration.PipelineId, type));

        await host.DrainAsync();

        var stopped = EngineHost.Data(await runs.GetAsync(run.Id));
        (stopped.Status, stopped.CompletionReasonType, stopped.Captured).Should().Be((RunStatus.Partial, (RunReasonType?)RunReasonType.TimeLimit, captures));
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.captures")).Should().Be(captures);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.discoveries")).Should().Be(listings);
        host.Fetcher.Calls.Should().HaveCount(type == WorkType.Capture ? 2 : 1, "the run reads nothing more");
    }

    [Fact]
    public async Task FollowUp_ShouldCaptureItsListing_WhenTheItemLimitCutsThePagesSecondCapture()
    {
        await using var host = await EngineHost.StartAsync(services => services.Configure<ScfdEngineOptions>(options => options.MaxItems = 1));
        var registration = await host.RegisterAsync(schedules:
            [new() { Type = WorkType.PostFollowUpCapture, ModeType = ScheduleModeType.Manual, Stage = new() { BatchSize = 1 } }]);
        Fixtures(host, "mstar.uz", count: 1);
        host.Fetcher.Set("https://mstar.uz/events/1", """
            <script type='application/ld+json'>[{"@type":"Event","@id":"#one","name":"The fixture one","startDate":"2026-11-01"},
            {"@type":"Event","@id":"#two","name":"The fixture two","startDate":"2026-11-02"}]</script>
            """);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        EngineHost.Data(await runs.StartAsync(registration.PipelineId, WorkType.PostPreviewCapture));
        await host.DrainAsync();
        var run = EngineHost.Data(await runs.StartAsync(registration.PipelineId, WorkType.PostFollowUpCapture));

        await host.DrainAsync();

        var limited = EngineHost.Data(await runs.GetAsync(run.Id));
        (limited.Captured, limited.CompletionReasonType).Should().Be((1, (RunReasonType?)RunReasonType.ItemLimit));
        (await host.ScalarAsync<string>("SELECT detail_state FROM scfd.discoveries")).Should().Be("captured");
    }

    [Fact]
    public async Task Run_ShouldStopAtItsByteLimit()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(limits: new() { MaxBytes = 1 });
        Fixtures(host, "mstar.uz", count: 2);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var run = EngineHost.Data(await runs.StartAsync(registration.PipelineId));

        await host.DrainAsync();

        var stopped = EngineHost.Data(await runs.GetAsync(run.Id));
        (stopped.Status, stopped.CompletionReasonType).Should().Be((RunStatus.Partial, (RunReasonType?)RunReasonType.ByteLimit));
        host.Fetcher.Calls.Should().ContainSingle("the listing page alone passes the limit");
    }

    [Fact]
    public async Task Start_ShouldReturnThePausedRun_WhenACaptureWaitsForItsCooldown()
    {
        await using var host = await EngineHost.StartAsync(services => services.ReplaceStepBrokers(_ => new RateLimitedEnumerate()));
        var registration = await host.RegisterAsync();
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var run = EngineHost.Data(await runs.StartAsync(registration.PipelineId));
        (await host.ProcessAsync()).Should().BeTrue();
        EngineHost.Data(await runs.GetAsync(run.Id)).Status.Should().Be(RunStatus.Paused);

        // Past the slot of the first start, which alone would hand the same run back.
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        EngineHost.Data(await runs.StartAsync(registration.PipelineId)).Id.Should().Be(run.Id, "a paused run is still the current one");
    }

    [Fact]
    public async Task Scheduler_ShouldQueueOneCurrentRunAndAdvanceItsNextSlot()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(schedules:
        [new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromMinutes(5), TimeZone = "Asia/Tashkent" }]);
        Fixtures(host, "mstar.uz", count: 1);
        using var scope = host.Services.CreateScope();
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();
        (await engine.QueueDueAsync()).Should().Be(1);
        (await engine.QueueDueAsync()).Should().Be(0);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.runs WHERE pipeline_id=@pipeline", ("pipeline", registration.PipelineId))).Should().Be(1);
        (await host.ScalarAsync<DateTimeOffset>("SELECT next_due_at FROM scfd.schedules WHERE pipeline_id=@pipeline", ("pipeline", registration.PipelineId)))
            .Should().Be(host.Clock.GetUtcNow().AddMinutes(5));

        await host.DrainAsync();
        host.Clock.Advance(TimeSpan.FromMinutes(30));
        (await engine.QueueDueAsync()).Should().Be(1, "missed ticks coalesce rather than creating a backlog of six runs");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.runs WHERE pipeline_id=@pipeline", ("pipeline", registration.PipelineId))).Should().Be(2);
    }

    [Fact]
    public async Task Scheduler_ShouldStoreACronSlotWithoutAWindowInUtc()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(schedules:
        [new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Cron, Cron = "0 1,7,13,19 * * *", TimeZone = "Asia/Tashkent" }]);
        Fixtures(host, "mstar.uz", count: 1);
        using var scope = host.Services.CreateScope();
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();
        await engine.QueueDueAsync();
        var due = await host.ScalarAsync<DateTimeOffset>(
            "SELECT next_due_at FROM scfd.schedules WHERE pipeline_id=@pipeline", ("pipeline", registration.PipelineId));

        due.Offset.Should().Be(TimeSpan.Zero);
        due.Should().BeAfter(host.Clock.GetUtcNow());
    }

    /// <summary>Serves a page twenty seconds after it was asked for, on the fixture's clock.</summary>
    private static void Slow(
        EngineHost host,
        string url,
        string body,
        string contentType)
    {
        host.Fetcher.Set(url, (_, _) =>
        {
            host.Clock.Advance(TimeSpan.FromSeconds(20));

            return Task.FromResult(host.Fetcher.Response(url, body, contentType));
        });
    }

    /// <summary>Names the reader a run was frozen with; a host without it is an older release than the run's.</summary>
    private static Task UseReaderAsync(
        EngineHost host,
        Guid run,
        string adapterKey)
    {
        return host.ExecuteAsync(
            "UPDATE scfd.runs SET frozen=jsonb_set(frozen,'{adapterKey}',to_jsonb(@key::text)) WHERE id=@run", ("key", adapterKey), ("run", run));
    }

    private static void Fixtures(
        EngineHost host,
        string site,
        int count)
    {
        host.Fetcher.Set($"https://{site}/sitemap.xml", "<urlset>" + string.Concat(Enumerable.Range(1, count)
            .Select(index => $"<url><loc>https://{site}/events/{index}</loc></url>")) + "</urlset>", "application/xml");
        for (var index = 1; index <= count; index++) host.Fetcher.Set($"https://{site}/events/{index}", Event(site, index));
    }

    private static string Event(string site, int index)
    {
        return
            $$"""
            <html lang="en"><script type="application/ld+json">{"@type":"Event","@id":"#event",
            "name":"The fixture {{index}}","description":"An event with music.","startDate":"2026-11-0{{index}}T19:00:00+05:00"}</script></html>
            """;
    }

    /// <summary>Plays the generic adapter's enumerate step as one that resumes after a rate limit.</summary>
    private sealed class RateLimitedEnumerate : IStepBroker
    {
        public string AdapterKey => "generic-site";
        public string StepKey => "enumerate";
        public bool ShouldResumeAfterRateLimit => true;

        public Task<StepResult> ExecuteAsync(
            StepItem item,
            IStepContext context,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new StepResult { OutcomeType = FetchOutcomeType.RateLimited, RetryAfter = TimeSpan.FromMinutes(20), ResourceUsage = new() { Requests = 1 } });
        }
    }
}
