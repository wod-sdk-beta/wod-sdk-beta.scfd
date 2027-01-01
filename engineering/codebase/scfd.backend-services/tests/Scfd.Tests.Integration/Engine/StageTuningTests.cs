using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Serialization;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace Scfd.Tests.Integration.Engine;

/// <summary>A stage's own tuning end to end: catalog walks, batch and budgets, empty slots, parallel claims.</summary>
public sealed class StageTuningTests
{
    private const string Host = "mstar.uz";
    private const string CatalogType = "application/x-fixture-catalog";

    [Fact]
    public async Task FullWalk_ShouldRestartAtTheEntryPage_ReadToTheLastPage_AndKeepKnownAdsCaptured()
    {
        await using var host = await StartAsync();
        var registration = await host.RegisterAsync(limits: new() { MaxRequests = 3 },
            schedules: [PostPreviewCapture(DiscoveryWalkType.Full), PostFollowUpCapture(batch: 1)]);
        PublishCatalog(host);

        var first = await RunAsync(host, registration.PipelineId, WorkType.PostPreviewCapture);

        first.Status.Should().Be(RunStatus.Completed);
        first.CompletionReasonType.Should().Be(RunReasonType.Exhausted);
        first.Pages.Should().Be(5, "the pipeline's request budget of 3 does not cut a full walk");
        first.Discovered.Should().Be(10);
        PageCalls(host).Should().Equal(Pages(5));

        (await RunAsync(host, registration.PipelineId, WorkType.PostFollowUpCapture)).Captured.Should().Be(1);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.discoveries WHERE detail_state='captured'")).Should().Be(1);

        string known = await host.ScalarAsync<string>("SELECT url FROM scfd.discoveries WHERE detail_state='captured'");
        host.Fetcher.Calls.Clear();

        var second = await RunAsync(host, registration.PipelineId, WorkType.PostPreviewCapture);

        second.Status.Should().Be(RunStatus.Completed);
        second.CompletionReasonType.Should().Be(RunReasonType.Exhausted);
        second.Pages.Should().Be(5);
        PageCalls(host).Should().Equal(Pages(5), "the second run starts at the entry page again");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.discoveries")).Should().Be(10);
        (await host.ScalarAsync<string>("SELECT url FROM scfd.discoveries WHERE detail_state='captured'")).Should().Be(known);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.discoveries WHERE detail_state='pending'")).Should().Be(9);
    }

    [Fact]
    public async Task FullWalk_ShouldStopAtTheTimeBudget_WhichStillBindsIt()
    {
        await using var host = await StartAsync();
        var registration = await host.RegisterAsync(limits: new() { MaxRequests = 3, MaxDuration = TimeSpan.FromSeconds(30) },
            schedules: [PostPreviewCapture(DiscoveryWalkType.Full)]);
        PublishCatalog(host);
        foreach (string page in Pages(5))
        {
            string body = CatalogBody(page, 5, 2);
            host.Fetcher.Set(page, (_, _) =>
            {
                host.Clock.Advance(TimeSpan.FromSeconds(20)); // Within the 30 s claim lease, past half of the 30 s time budget.
                return Task.FromResult(host.Fetcher.Response(page, body, CatalogType));
            });
        }

        var run = await RunAsync(host, registration.PipelineId, WorkType.PostPreviewCapture);

        run.Status.Should().Be(RunStatus.Partial);
        run.CompletionReasonType.Should().Be(RunReasonType.TimeLimit);
        run.Pages.Should().BeLessThan(5);
    }

    [Fact]
    public async Task ResumeWalk_ShouldKeepTodaysCursorAndRequestBudget()
    {
        await using var host = await StartAsync();
        var registration = await host.RegisterAsync(limits: new() { MaxRequests = 3 }, schedules: [PostPreviewCapture(walk: null)]);
        PublishCatalog(host);

        var first = await RunAsync(host, registration.PipelineId, WorkType.PostPreviewCapture);

        first.Status.Should().Be(RunStatus.Partial);
        first.CompletionReasonType.Should().Be(RunReasonType.RequestLimit);
        PageCalls(host).Should().Equal(Pages(3));
        host.Fetcher.Calls.Clear();

        var second = await RunAsync(host, registration.PipelineId, WorkType.PostPreviewCapture);

        second.Status.Should().Be(RunStatus.Completed);
        PageCalls(host).Should().Equal(Pages(5).Skip(3), "the next run resumes at the cursor");
        host.Fetcher.Calls.Clear();

        var third = await RunAsync(host, registration.PipelineId, WorkType.PostPreviewCapture);

        third.CompletionReasonType.Should().Be(RunReasonType.RequestLimit);
        PageCalls(host).Should().Equal(Pages(3), "a finished cycle starts at page 1 again");
    }

    [Fact]
    public async Task NewWalk_ShouldReadEveryPageWhileEachHoldsSomethingNew_AndStopAtTheFirstPageThatDoesNot()
    {
        await using var host = await StartAsync();
        var registration = await host.RegisterAsync(limits: new() { MaxRequests = 3 }, schedules: [PostPreviewCapture(DiscoveryWalkType.New)]);
        PublishCatalog(host);

        var everyPageNew = await RunAsync(host, registration.PipelineId, WorkType.PostPreviewCapture);

        everyPageNew.Status.Should().Be(RunStatus.Completed);
        everyPageNew.Pages.Should().Be(5, "every page held something new, and the request budget does not cut the walk");
        host.Fetcher.Calls.Clear();

        // A newest-first catalog gains one ad on its first page; page 2 holds only ads already held.
        string[] pages = Pages(5);
        host.Fetcher.Set(pages[0], CatalogBody(pages[0], 5, 2, extra: [$"https://{Host}/events/11"]), CatalogType);
        var stopped = await RunAsync(host, registration.PipelineId, WorkType.PostPreviewCapture);

        stopped.Status.Should().Be(RunStatus.Completed);
        stopped.CompletionReasonType.Should().Be(RunReasonType.Exhausted);
        stopped.Pages.Should().Be(2);
        PageCalls(host).Should().Equal(pages.Take(2));
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.discoveries")).Should().Be(11);
        host.Fetcher.Calls.Clear();

        // Nothing is new anywhere: the first page alone ends the walk.
        var quiet = await RunAsync(host, registration.PipelineId, WorkType.PostPreviewCapture);

        quiet.Pages.Should().Be(1);
        PageCalls(host).Should().Equal(pages.Take(1));
    }

    [Fact]
    public async Task NewWalk_ShouldCountAKnownAdThatAChangedFingerprintPutBackToPendingAsNew()
    {
        await using var host = await StartAsync();
        var registration = await host.RegisterAsync(schedules: [PostPreviewCapture(DiscoveryWalkType.New), PostFollowUpCapture(batch: 10)]);
        PublishCatalog(host);
        await RunAsync(host, registration.PipelineId, WorkType.PostPreviewCapture);

        (await RunAsync(host, registration.PipelineId, WorkType.PostFollowUpCapture)).Captured.Should().Be(10);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.discoveries WHERE detail_state='captured'")).Should().Be(10);
        host.Fetcher.Calls.Clear();

        // Every ad is held and captured, so the first page holds nothing new and the walk ends there.
        string[] pages = Pages(5);
        (await RunAsync(host, registration.PipelineId, WorkType.PostPreviewCapture)).Pages.Should().Be(1);
        PageCalls(host).Should().Equal(pages.Take(1));
        host.Fetcher.Calls.Clear();

        // The first page's first ad changed upstream: its fingerprint puts it back to pending, which counts as new.
        host.Fetcher.Set(pages[0], CatalogBody(pages[0], 5, 2, modified: new Dictionary<int, string> { [1] = "2026-11-01T09:00:00Z" }), CatalogType);
        var run = await RunAsync(host, registration.PipelineId, WorkType.PostPreviewCapture);

        run.Status.Should().Be(RunStatus.Completed);
        PageCalls(host).Should().Equal(pages.Take(2), "page 1 held a changed ad, so page 2 was read; it held nothing new");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.discoveries WHERE detail_state='pending'")).Should().Be(1);
    }

    [Fact]
    public async Task PostFollowUpCapture_ShouldCaptureItsWholeBatchOf100_UnderAPipelineRequestBudgetOf70()
    {
        await using var host = await StartAsync();
        var registration = await host.RegisterAsync(limits: new() { MaxRequests = 70 },
            schedules: [PostPreviewCapture(walk: null), PostFollowUpCapture(batch: 100)]);
        host.Fetcher.Set($"https://{Host}/sitemap.xml", CatalogBody($"https://{Host}/sitemap.xml", 1, 100), CatalogType);
        for (int index = 1; index <= 100; index++)
            host.Fetcher.Set($"https://{Host}/events/{index}", Event(index));
        await RunAsync(host, registration.PipelineId, WorkType.PostPreviewCapture);

        var run = await RunAsync(host, registration.PipelineId, WorkType.PostFollowUpCapture);

        run.Captured.Should().Be(100);
        run.Status.Should().Be(RunStatus.Completed);
        run.Requests.Should().Be(100);
    }

    [Fact]
    public async Task PostFollowUpCapture_ShouldFinishAListing_WhenItsPageHoldsMoreCapturesThanTheBatchHasListings()
    {
        await using var host = await StartAsync();
        PublishAds(host, Host, 2);
        foreach (int index in new[] { 1, 2 })
            host.Fetcher.Set($"https://{Host}/events/{index}", $$"""
                <script type='application/ld+json'>[{"@type":"Event","@id":"#one","name":"The fixture {{index}} one","startDate":"2026-11-01"},
                {"@type":"Event","@id":"#two","name":"The fixture {{index}} two","startDate":"2026-11-02"}]</script>
                """);
        var registration = await host.RegisterAsync(schedules: [PostPreviewCapture(walk: null), PostFollowUpCapture(batch: 1)]);
        await RunAsync(host, registration.PipelineId, WorkType.PostPreviewCapture);

        foreach (int listing in new[] { 1, 2 })
        {
            var run = await RunAsync(host, registration.PipelineId, WorkType.PostFollowUpCapture);

            (run.Status, run.Captured).Should().Be((RunStatus.Completed, 2));
            (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.discoveries WHERE detail_state='captured'")).Should().Be(listing, "each run takes the next listing");
        }
    }

    [Fact]
    public async Task ScheduledPostFollowUpCaptureSlot_ShouldInsertNoRunWhenNothingIsDue_AndStillAdvanceItsNextDueTime()
    {
        await using var host = await StartAsync();
        var registration = await host.RegisterAsync(schedules: [PostFollowUpCapture(batch: 5, every: TimeSpan.FromSeconds(15))]);
        using var scope = host.Services.CreateScope();
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();

        (await engine.QueueDueAsync()).Should().Be(0);

        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.runs WHERE pipeline_id=@p", ("p", registration.PipelineId))).Should().Be(0);
        (await host.ScalarAsync<DateTimeOffset>("SELECT next_due_at FROM scfd.schedules WHERE pipeline_id=@p AND type='post_follow_up_capture'",
            ("p", registration.PipelineId))).Should().Be(host.Clock.GetUtcNow().AddSeconds(15));
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.schedules WHERE pipeline_id=@p AND last_queued_at IS NOT NULL",
            ("p", registration.PipelineId))).Should().Be(0, "no run was queued, so the schedule does not look freshly queued");

        // A manual Post FollowUp Capture still records that it had nothing to do.
        var manual = await RunAsync(host, registration.PipelineId, WorkType.PostFollowUpCapture);

        manual.Status.Should().Be(RunStatus.Completed);
        manual.CompletionReasonType.Should().Be(RunReasonType.NoItems);
    }

    [Fact]
    public async Task ScheduledPostFollowUpCapture_ShouldQueueTwoRunsFifteenSecondsApart_AndNoneOnceNothingIsLeft()
    {
        await using var host = await StartAsync();
        var registration = await host.RegisterAsync(schedules: [PostPreviewCapture(walk: null), PostFollowUpCapture(batch: 1, every: TimeSpan.FromSeconds(15))]);
        host.Fetcher.Set($"https://{Host}/sitemap.xml", CatalogBody($"https://{Host}/sitemap.xml", 1, 2), CatalogType);
        for (int index = 1; index <= 2; index++)
            host.Fetcher.Set($"https://{Host}/events/{index}", Event(index));
        await RunAsync(host, registration.PipelineId, WorkType.PostPreviewCapture);
        using var scope = host.Services.CreateScope();
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();
        host.Clock.Advance(TimeSpan.FromSeconds(30));

        (await engine.QueueDueAsync()).Should().Be(1);

        await DrainAsync(host);
        host.Clock.Advance(TimeSpan.FromSeconds(15));
        (await engine.QueueDueAsync()).Should().Be(1);

        await DrainAsync(host);
        host.Clock.Advance(TimeSpan.FromSeconds(15));
        (await engine.QueueDueAsync()).Should().Be(0, "every discovery is captured");

        var slots = await host.ScalarAsync<DateTimeOffset[]>(
            "SELECT array_agg(scheduled_for ORDER BY scheduled_for) FROM scfd.runs WHERE pipeline_id=@p AND type='post_follow_up_capture' AND trigger_type='schedule'",
            ("p", registration.PipelineId));

        slots.Should().HaveCount(2);
        (slots[1] - slots[0]).Should().Be(TimeSpan.FromSeconds(15));
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.discoveries WHERE detail_state='captured'")).Should().Be(2);
    }

    [Fact]
    public async Task ParallelRun_ShouldClaimThreeItemsOnOneHostLane_WhileADefaultRunBesideItClaimsItsOne()
    {
        await using var host = await StartAsync();
        // One shared pool holds one source per site; the two runs are two pipelines over the one catalog.
        var parallel = await host.RegisterAsync(schedules: [PostPreviewCapture(walk: null), PostFollowUpCapture(batch: 5, parallel: 3, gapMs: 250)]);
        var plain = await host.RegisterAsync(schedules: [PostPreviewCapture(walk: null), PostFollowUpCapture(batch: 5)],
            pipelineScope: new() { Url = PublishAds(host, Host, 10) });
        await RunAsync(host, parallel.PipelineId, WorkType.PostPreviewCapture);
        await RunAsync(host, plain.PipelineId, WorkType.PostPreviewCapture);
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        EngineHost.Data(await runs.StartAsync(parallel.PipelineId, WorkType.PostFollowUpCapture));
        EngineHost.Data(await runs.StartAsync(plain.PipelineId, WorkType.PostFollowUpCapture));
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();
        var claims = new List<ScfdEngine.WorkClaim>();

        var shared = await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Shared, CancellationToken.None);

        shared.Should().NotBeNull();
        shared!.Frozen.Pipeline.Id.Should().Be(plain.PipelineId, "the default run draws from the shared pool");
        (await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Shared, CancellationToken.None))
            .Should().BeNull("one claim per host lane across the shared pool's runs; the parallel run is not in it");
        for (int attempt = 0; attempt < 5; attempt++)
            if (await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Parallel, CancellationToken.None) is { } claim)
                claims.Add(claim);

        claims.Should().HaveCount(3);
        claims.Should().OnlyContain(claim => claim.Frozen.Pipeline.Id == parallel.PipelineId);
        claims.Select(claim => claim.Item.WorkItemId).Should().OnlyHaveUniqueItems();
        claims.Select(claim => claim.Item.HostKey + "/" + claim.Item.Lane).Distinct().Should().ContainSingle()
            .Which.Should().Be(shared.Item.HostKey + "/" + shared.Item.Lane);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.work_item WHERE pipeline_id=@p AND state='running'", ("p", parallel.PipelineId)))
            .Should().Be(3);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.work_item WHERE pipeline_id=@p AND state='running'", ("p", plain.PipelineId)))
            .Should().Be(1);

        foreach (var claim in claims.Append(shared))
            await engine.ExecuteAsync(claim, CancellationToken.None);
        (await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Parallel, CancellationToken.None)).Should().NotBeNull("finished claims free the run's slots");
    }

    [Fact]
    public async Task ParallelRun_ShouldCloseEveryAttempt_WhenARefusalEndsItWhileAnotherItemRuns()
    {
        await using var host = await StartAsync();
        PublishAds(host, Host, 3);
        var registration = await host.RegisterAsync(schedules: [PostPreviewCapture(walk: null), PostFollowUpCapture(batch: 3, parallel: 2)]);
        await RunAsync(host, registration.PipelineId, WorkType.PostPreviewCapture);
        var run = await RunAsync(host, registration.PipelineId, WorkType.PostFollowUpCapture, drain: false);
        using var scope = host.Services.CreateScope();
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();
        var working = (await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Parallel, CancellationToken.None))!;
        var refused = (await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Parallel, CancellationToken.None))!;
        host.Fetcher.Set(refused.Item.Target, (_, _) => Task.FromResult(new FetchResponse { OutcomeType = FetchOutcomeType.Blocked, ResourceUsage = new() { Requests = 1 } }));

        await engine.ExecuteAsync(refused, CancellationToken.None);
        await engine.ExecuteAsync(working, CancellationToken.None);

        (await scope.ServiceProvider.GetRequiredService<PipelineStages>().AuditAsync(run.Id, 0, 10, CancellationToken.None))
            .Should().HaveCount(2).And.OnlyContain(attempt => attempt.FinishedAtUtc != null, "no work goes on in a run that ended");
        (await host.ScalarAsync<string>("SELECT state FROM scfd.work_item WHERE id=@id", ("id", working.Item.WorkItemId))).Should().Be("blocked");
        (await host.ScalarAsync<string>("SELECT status FROM scfd.runs WHERE id=@id", ("id", run.Id))).Should().Be("failed");
    }

    [Fact]
    public async Task PausedLane_ShouldKeepItsFailureCountAndKind_WhenAPageAskedForBeforeTheRefusalArrivesAfterIt()
    {
        await using var host = await StartAsync();
        string catalog = PublishAds(host, Host, 6);
        var parallel = await host.RegisterAsync(schedules: [PostPreviewCapture(walk: null), PostFollowUpCapture(batch: 2, parallel: 2)]);
        var plain = await host.RegisterAsync(schedules: [PostPreviewCapture(walk: null), PostFollowUpCapture(batch: 4)],
            pipelineScope: new() { Url = catalog });
        await RunAsync(host, parallel.PipelineId, WorkType.PostPreviewCapture);
        await RunAsync(host, plain.PipelineId, WorkType.PostPreviewCapture);
        await RunAsync(host, parallel.PipelineId, WorkType.PostFollowUpCapture, drain: false);
        await RunAsync(host, plain.PipelineId, WorkType.PostFollowUpCapture, drain: false);
        using var scope = host.Services.CreateScope();
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();
        // Two runs read the one lane: a refusal ends its own run, and the other's page is already under way.
        var working = (await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Shared, CancellationToken.None))!;
        var refused = (await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Parallel, CancellationToken.None))!;
        TimeSpan first = scope.ServiceProvider.GetRequiredService<IOptions<ScfdEngineOptions>>().Value.RefusalBackoff;

        await RefuseAsync(refused);
        await engine.ExecuteAsync(working, CancellationToken.None);

        (await host.ScalarAsync<string>("SELECT state FROM scfd.work_item WHERE id=@id", ("id", working.Item.WorkItemId))).Should().Be("done");
        (await LaneAsync()).Should().Be($"1 CaptchaTurnstile {first}", "a page asked for before the refusal says nothing of the host after it");
        (await host.ScalarAsync<bool>("SELECT recovered_at IS NULL FROM scfd.host_lane")).Should().BeTrue();

        host.Clock.Advance(first);
        await RefuseAsync((await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Shared, CancellationToken.None))!);

        (await LaneAsync()).Should().Be($"2 CaptchaTurnstile {first * 2}", "the second refusal in a row waits twice as long");

        async Task RefuseAsync(ScfdEngine.WorkClaim claim)
        {
            host.Fetcher.Set(claim.Item.Target, (_, _) => Task.FromResult(new FetchResponse
            {
                OutcomeType = FetchOutcomeType.Challenge, ChallengeType = ChallengeType.CaptchaTurnstile, ResourceUsage = new() { Requests = 1 },
            }));
            await engine.ExecuteAsync(claim, CancellationToken.None);
        }

        Task<string> LaneAsync()
        {
            return host.ScalarAsync<string>(
                "SELECT consecutive_failures||' '||coalesce(last_challenge_type,'-')||' '||(paused_until-@now) FROM scfd.host_lane",
                ("now", host.Clock.GetUtcNow()));
        }
    }

    [Fact]
    public async Task WorkItemsOfAGapOrParallelRun_ShouldCarryTheirPaceInThePlan_AndOtherRunsNone()
    {
        await using var host = await StartAsync();
        // One shared pool holds one source per site; the gapped and parallel runs are two pipelines over one catalog.
        const string plainSite = "plain.mstar.uz";
        var gapped = await host.RegisterAsync(schedules: [PostPreviewCapture(walk: null, gapMs: 100), PostFollowUpCapture(batch: 2, gapMs: 250)]);
        var parallel = await host.RegisterAsync(schedules: [PostPreviewCapture(walk: null), PostFollowUpCapture(batch: 2, parallel: 3)],
            pipelineScope: new() { Url = PublishAds(host, Host, 4) });
        PublishAds(host, plainSite, 2);
        var plain = await host.RegisterAsync(plainSite, schedules: [PostPreviewCapture(walk: null), PostFollowUpCapture(batch: 2)]);
        foreach (var registration in new[] { gapped, parallel, plain })
        {
            await RunAsync(host, registration.PipelineId, WorkType.PostPreviewCapture);
            await RunAsync(host, registration.PipelineId, WorkType.PostFollowUpCapture, drain: false);
        }

        async Task<ResolvedPlan[]> Plans(Guid pipeline, string kind)
        {
            var json = await host.ScalarAsync<string[]>(
                "SELECT array_agg(w.plan_ref::text) FROM scfd.work_item w JOIN scfd.runs r ON r.id=w.run_id WHERE w.pipeline_id=@p AND r.type=@kind",
                ("p", pipeline), ("kind", kind));

            return [.. json.Select(text => JsonSerializer.Deserialize<ResolvedPlan>(text, JsonOptionsConstants.Default)!)];
        }

        var postPreviewCaptureGap = await Plans(gapped.PipelineId, "post_preview_capture");

        postPreviewCaptureGap.Should().OnlyContain(plan => plan.Requirements.Pace != null && plan.Requirements.Pace.Gap == TimeSpan.FromMilliseconds(100));

        var gap = await Plans(gapped.PipelineId, "post_follow_up_capture");

        gap.Should().HaveCount(2).And.OnlyContain(plan => plan.Requirements.Pace != null && plan.Requirements.Pace.Gap == TimeSpan.FromMilliseconds(250));

        var parallelOnly = await Plans(parallel.PipelineId, "post_follow_up_capture");

        parallelOnly.Should().HaveCount(2).And.OnlyContain(plan => plan.Requirements.Pace != null && plan.Requirements.Pace.Gap == null);
        (await Plans(plain.PipelineId, "post_follow_up_capture")).Should().HaveCount(2).And.OnlyContain(plan => plan.Requirements.Pace == null);
        (await Plans(plain.PipelineId, "post_preview_capture")).Should().OnlyContain(plan => plan.Requirements.Pace == null);
    }

    private static Task<EngineHost> StartAsync()
    {
        return EngineHost.StartAsync(services =>
            services.Insert(0, ServiceDescriptor.Singleton<ICaptureReader>(new CatalogReader())));
    }

    private static ScheduleDeclaration PostPreviewCapture(DiscoveryWalkType? walk, int? gapMs = null)
    {
        return new()
        {
            Type = WorkType.PostPreviewCapture, ModeType = ScheduleModeType.Manual, Stage = new() { BatchSize = 10, WalkType = walk, GapMs = gapMs },
        };
    }

    private static ScheduleDeclaration PostFollowUpCapture(
        int batch,
        TimeSpan? every = null,
        int? parallel = null,
        int? gapMs = null)
    {
        return new()
        {
            Type = WorkType.PostFollowUpCapture, ModeType = every is null ? ScheduleModeType.Manual : ScheduleModeType.Interval, Every = every,
            Stage = new() { BatchSize = batch, Parallel = parallel, GapMs = gapMs },
        };
    }

    /// <summary>Gets the catalog's page addresses: the entry page, then the numbered pages.</summary>
    private static string[] Pages(int count)
    {
        return [$"https://{Host}/sitemap.xml", .. Enumerable.Range(2, count - 1).Select(page => $"https://{Host}/catalog/{page}")];
    }

    private static IEnumerable<string> PageCalls(EngineHost host)
    {
        return host.Fetcher.Calls.Where(call => !call.Contains("/events/", StringComparison.Ordinal));
    }

    /// <summary>Publishes a one-page catalog of <paramref name="ads"/> ads; returns the entry page.</summary>
    private static string PublishAds(
        EngineHost host,
        string site,
        int ads)
    {
        string entry = $"https://{site}/sitemap.xml";
        host.Fetcher.Set(entry, string.Join('\n', Enumerable.Range(1, ads).Select(index => $"listing https://{site}/events/{index}")), CatalogType);
        for (int index = 1; index <= ads; index++)
            host.Fetcher.Set($"https://{site}/events/{index}", Event(index));

        return entry;
    }

    /// <summary>Publishes a 5-page catalog of 2 ads a page, each page naming the next.</summary>
    private static void PublishCatalog(EngineHost host)
    {
        foreach (string page in Pages(5))
            host.Fetcher.Set(page, CatalogBody(page, 5, 2), CatalogType);
        for (int index = 1; index <= 11; index++)
            host.Fetcher.Set($"https://{Host}/events/{index}", Event(index));
    }

    /// <summary>Builds one catalog page: one line per ad, and the next page's address unless it is the last.</summary>
    private static string CatalogBody(
        string page,
        int pages,
        int perPage,
        string[]? extra = null,
        Dictionary<int, string>? modified = null)
    {
        int number = Array.IndexOf(Pages(pages), page) + 1;
        var lines = new List<string>();
        foreach (string url in extra ?? [])
            lines.Add("listing " + url);
        for (int offset = 1; offset <= perPage; offset++)
        {
            int index = (number - 1) * perPage + offset;
            lines.Add($"listing https://{Host}/events/{index}" + (modified?.TryGetValue(index, out string? stamp) == true ? " " + stamp : ""));
        }
        if (number < pages)
            lines.Add("next " + Pages(pages)[number]);

        return string.Join('\n', lines);
    }

    private static string Event(int index)
    {
        return
            $$"""
            <html lang="en"><script type="application/ld+json">{"@type":"Event","@id":"#event",
            "name":"The fixture {{index}}","description":"An event with music.","startDate":"2026-11-01T19:00:00+05:00"}</script></html>
            """;
    }

    private static async Task<RunModel> RunAsync(
        EngineHost host,
        Guid pipelineId,
        WorkType kind,
        bool drain = true)
    {
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var queued = EngineHost.Data(await runs.StartAsync(pipelineId, kind));
        if (drain)
            await DrainAsync(host);

        return EngineHost.Data(await runs.GetAsync(queued.Id));
    }

    private static async Task DrainAsync(EngineHost host)
    {
        for (int claimed = 0; await host.ProcessAsync(); claimed++)
            if (claimed > 1000) throw new InvalidOperationException("The fixture queue did not drain.");
    }

    /// <summary>Reads the fixture's <c>listing &lt;url&gt; [lastmod]</c> and <c>next &lt;url&gt;</c> lines.</summary>
    private sealed class CatalogReader : ICaptureReader
    {
        public string Key => "fixture-catalog";

        public bool CanRead(FetchedDocument document)
        {
            return document.ContentType == CatalogType;
        }

        public Task<Result<CaptureReadResult>> ReadAsync(FetchedDocument document, CancellationToken cancellationToken = default)
        {
            var discovered = Encoding.UTF8.GetString(document.Body.Span).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(line => line.Split(' '))
                .Select(parts => new DiscoveredUrl
                {
                    Url = parts[1], IsListing = parts[0] == "next",
                    LastModifiedUtc = parts.Length > 2 ? DateTimeOffset.Parse(parts[2], System.Globalization.CultureInfo.InvariantCulture) : null,
                }).ToList();
            return Task.FromResult(Result<CaptureReadResult>.Ok(new() { Discovered = discovered, IsComplete = true }));
        }
    }
}
