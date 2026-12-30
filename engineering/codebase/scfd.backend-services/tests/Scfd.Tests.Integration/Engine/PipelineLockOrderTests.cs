using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Scfd.Tests.Integration.Delivery;
using Scfd.Tests.Integration.Posts;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using Capture = WoD.Sdk.Beta.Be.Scfd.Collection.Readers.Capture;

namespace Scfd.Tests.Integration.Engine;

/// <summary>Writers that meet at the rows of one source all end, in whatever order they reach them.</summary>
public sealed class PipelineLockOrderTests
{
    private const string RowWaiters =
        "SELECT count(*) FROM pg_stat_activity WHERE datname=current_database() AND wait_event_type='Lock' AND wait_event IN ('transactionid','tuple')";

    private const string AdvisoryWaiters =
        "SELECT count(*) FROM pg_stat_activity WHERE datname=current_database() AND wait_event_type='Lock' AND wait_event='advisory'";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Tick_ShouldQueueEveryDuePipeline_WhileAnImportHoldsTheirRowsInAnotherOrder(bool turnsOff)
    {
        await using var host = await EngineHost.StartAsync();
        // A preview of an unpublished section fails as it is queued, so the tick also turns its pipeline off.
        var type = turnsOff ? WorkType.PostPreviewCapture : WorkType.Capture;
        var pipelines = new List<Guid>();
        foreach (string section in new[] { "a", "b", "c" })
        {
            pipelines.Add((await host.RegisterAsync(pipelineScope: new() { Url = "https://mstar.uz/unpublished-" + section },
                schedules: [new() { Type = type, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(2) }])).PipelineId);
            host.Clock.Advance(TimeSpan.FromSeconds(1));
        }
        // The import reaches the rows as a, b, c. The tick takes c and then a; b is not due and holds the import back.
        var now = host.Clock.GetUtcNow();
        foreach (var (pipeline, due) in pipelines.Zip([now.AddMinutes(-1), now.AddDays(1), now.AddMinutes(-2)]))
            await host.ExecuteAsync("UPDATE scfd.schedules SET next_due_at=@due WHERE pipeline_id=@id; UPDATE scfd.pipelines SET auto_off_after=1 WHERE id=@id",
                ("due", due), ("id", pipeline));
        var source = await host.ScalarAsync<Guid>("SELECT DISTINCT content_source_id FROM scfd.pipelines");
        await using var rival = new NpgsqlConnection(host.ConnectionString);
        await rival.OpenAsync();
        await using var held = await rival.BeginTransactionAsync();
        await using (var take = new NpgsqlCommand($"SELECT 1 FROM scfd.pipelines WHERE id='{pipelines[1]}' FOR UPDATE", rival, held))
            await take.ExecuteNonQueryAsync();

        var importing = Task.Run(() => ImportAsync(host, source));
        await UntilAsync(async () => await host.ScalarAsync<long>(RowWaiters) == 1);
        var ticking = Task.Run(() => TickAsync(host));
        await UntilAsync(async () => ticking.IsCompleted || await host.ScalarAsync<long>(RowWaiters) == 2);
        await held.RollbackAsync();

        (await ticking).Should().Be(2, "a slot that lost a deadlock would wait for the next tick");
        (await importing).Should().BeOfType<Result<CaptureSaveResult>.Success>();
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_link_pipelines")).Should().Be(3);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.schedules WHERE is_enabled")).Should().Be(turnsOff ? 1 : 3);
    }

    [Fact]
    public async Task Tick_ShouldQueueASecondSection_WhileARefusalEndsARunWhoseSlotIsDueAgain()
    {
        await using var host = await EngineHost.StartAsync();
        var hourly = new ScheduleDeclaration { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1) };
        var refused = (await host.RegisterAsync(schedules: [hourly])).PipelineId;
        (await TickAsync(host)).Should().Be(1);
        host.Clock.Advance(TimeSpan.FromMinutes(61));
        var side = (await host.RegisterAsync(pipelineScope: new() { Url = "https://mstar.uz/side.xml" }, schedules: [hourly])).PipelineId;
        host.Fetcher.Set("https://mstar.uz/sitemap.xml", (_, _) => Task.FromResult(new FetchResponse
        {
            OutcomeType = FetchOutcomeType.Challenge, ResourceUsage = new() { Requests = 1 },
        }));
        // The tick locks both due schedule rows and waits here for the second section's pipeline row.
        await using var rival = new NpgsqlConnection(host.ConnectionString);
        await rival.OpenAsync();
        await using var held = await rival.BeginTransactionAsync();
        await using (var take = new NpgsqlCommand($"SELECT 1 FROM scfd.pipelines WHERE id='{side}' FOR NO KEY UPDATE", rival, held))
            await take.ExecuteNonQueryAsync();
        var ticking = Task.Run(() => TickAsync(host));
        await UntilAsync(async () => await host.ScalarAsync<long>(RowWaiters) == 1);

        // The refusal pauses the lane the second section is queued on and ends its run, which names the first schedule row.
        var refusing = Task.Run(() => host.ProcessAsync());
        await PostsLock.WaitForWaitersAsync(host.ConnectionString, 2);
        await held.RollbackAsync();

        (await refusing).Should().BeTrue("a refusal lost to a deadlock leaves its lane open");
        (await ticking).Should().Be(2, "the slot of the refused section finds its run ended");
        (await host.ScalarAsync<string>("SELECT string_agg(state,' ' ORDER BY id) FROM scfd.work_item WHERE pipeline_id=@id", ("id", refused)))
            .Should().Be("blocked queued");
        (await host.ScalarAsync<bool>("SELECT paused_until>@now FROM scfd.host_lane", ("now", host.Clock.GetUtcNow()))).Should().BeTrue();
    }

    [Fact]
    public async Task Completions_ShouldEnd_WhileAClaimAndACancelRunBesideThem()
    {
        await using var host = await EngineHost.StartAsync();
        string[] sites = ["mstar.uz", "voyage.uz", "elsewhere.uz"];
        var pipelines = new List<Guid>();
        foreach (string site in sites)
        {
            pipelines.Add((await host.RegisterAsync(site)).PipelineId);
            host.Fetcher.Set($"https://{site}/sitemap.xml", $"<urlset><url><loc>https://{site}/events/1</loc></url></urlset>", "application/xml");
            host.Fetcher.Set($"https://{site}/events/1", """
                <html lang="en"><script type="application/ld+json">{"@type":"Event","@id":"#event","name":"The fixture event",
                "description":"A music concert.","startDate":"2026-11-01T19:00:00+05:00"}</script></html>
                """);
        }
        using var firstScope = host.Services.CreateScope();
        using var secondScope = host.Services.CreateScope();
        using var besideScope = host.Services.CreateScope();
        var runs = besideScope.ServiceProvider.GetRequiredService<IRunBroker>();
        var firstEngine = firstScope.ServiceProvider.GetRequiredService<ScfdEngine>();
        var secondEngine = secondScope.ServiceProvider.GetRequiredService<ScfdEngine>();
        // Each run reads its listing page and leaves its ad claimed before the next one is queued.
        var first = EngineHost.Data(await runs.StartAsync(pipelines[0]));
        await host.ProcessAsync();
        var firstClaim = (await firstEngine.ClaimAsync(ScfdEngine.ClaimPoolType.Shared, CancellationToken.None))!;
        var second = EngineHost.Data(await runs.StartAsync(pipelines[1]));
        await host.ProcessAsync();
        var secondClaim = (await secondEngine.ClaimAsync(ScfdEngine.ClaimPoolType.Shared, CancellationToken.None))!;
        new[] { firstClaim.Item.RunId, secondClaim.Item.RunId }.Should().Equal(first.Id, second.Id);
        EngineHost.Data(await runs.StartAsync(pipelines[2]));
        // The first completion writes its lane last and waits there, with everything else it wrote held.
        await host.ExecuteAsync("UPDATE scfd.host_lane SET consecutive_failures=1 WHERE host_key='mstar.uz'");
        await using var rival = new NpgsqlConnection(host.ConnectionString);
        await rival.OpenAsync();
        await using var held = await rival.BeginTransactionAsync();
        await using (var take = new NpgsqlCommand("SELECT 1 FROM scfd.host_lane WHERE host_key='mstar.uz' FOR NO KEY UPDATE", rival, held))
            await take.ExecuteNonQueryAsync();

        var completingFirst = Task.Run(() => firstEngine.ExecuteAsync(firstClaim, CancellationToken.None));
        await PostsLock.WaitForWaitersAsync(host.ConnectionString, 1);
        var completingSecond = Task.Run(() => secondEngine.ExecuteAsync(secondClaim, CancellationToken.None));
        await PostsLock.WaitForWaitersAsync(host.ConnectionString, 2);
        var claimed = await besideScope.ServiceProvider.GetRequiredService<ScfdEngine>().ClaimAsync(ScfdEngine.ClaimPoolType.Shared, CancellationToken.None);
        EngineHost.Data(await runs.CancelAsync(second.Id));
        var cancellingFirst = Task.Run(() => runs.CancelAsync(first.Id));
        await PostsLock.WaitForWaitersAsync(host.ConnectionString, 3);
        await held.RollbackAsync();
        await Task.WhenAll(completingFirst, completingSecond, cancellingFirst);

        claimed.Should().NotBeNull("a claim waits for no completion");
        (await host.ScalarAsync<string>("SELECT status||' '||captured FROM scfd.runs WHERE id=@id", ("id", first.Id))).Should().Be("completed 1");
        (await host.ScalarAsync<string>("SELECT status||' '||captured FROM scfd.runs WHERE id=@id", ("id", second.Id))).Should().Be("cancelled 0");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.captures")).Should().Be(1);
    }

    [Fact]
    public async Task Pages_ShouldBothFinish_WhenTheyListTheSameAdsInOppositeOrder()
    {
        const string catalog = "https://mstar.uz/sitemap.xml";
        await using var host = await EngineHost.StartAsync();
        var first = (await host.RegisterAsync()).PipelineId;
        var second = (await host.RegisterAsync(pipelineScope: new() { Url = catalog })).PipelineId;
        // A lane of its own lets one worker complete the second page beside the first.
        await host.ExecuteAsync("UPDATE scfd.pipelines SET step_overrides='{\"enumerate\":{\"lane\":\"second\"}}' WHERE id=@id", ("id", second));
        host.Fetcher.Set(catalog, (_, _) => Task.FromResult(host.Fetcher.Response(catalog, "<urlset>" + string.Concat((host.Fetcher.Calls.Count % 2 == 0 ? new[] { 1, 3, 2 } : [2, 3, 1])
            .Select(ad => $"<url><loc>https://mstar.uz/events/{ad}</loc></url>")) + "</urlset>", "application/xml")));
        await StartAsync(host, first, WorkType.PostPreviewCapture);
        await host.DrainAsync();
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        await StartAsync(host, first, WorkType.PostPreviewCapture);
        await StartAsync(host, second, WorkType.PostPreviewCapture);
        await using var rival = new NpgsqlConnection(host.ConnectionString);
        await rival.OpenAsync();
        await using var held = await rival.BeginTransactionAsync();
        await using (var take = new NpgsqlCommand("SELECT 1 FROM scfd.discoveries WHERE url LIKE '%/3' FOR NO KEY UPDATE", rival, held))
            await take.ExecuteNonQueryAsync();

        var reading = Task.Run(() => host.ProcessAsync());
        await UntilAsync(async () => await host.ScalarAsync<long>(RowWaiters) == 1);
        // The second completion waits for the posts lock the first one holds, not for its listings.
        var readingBeside = Task.Run(() => host.ProcessAsync());
        await PostsLock.WaitForWaitersAsync(host.ConnectionString, 2);
        await held.RollbackAsync();

        (await Task.WhenAll(reading, readingBeside)).Should().OnlyContain(isRead => isRead);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.discovery_scopes")).Should().Be(6);
    }

    [Theory]
    [InlineData(WorkType.Capture)]
    [InlineData(WorkType.PostPreviewCapture)]
    public async Task PlanSync_ShouldMoveAPipeline_WhileAListingOfItCompletes(WorkType type)
    {
        const string listing = "https://mstar.uz/sitemap.xml";
        const string ad = "https://mstar.uz/events/1";
        const string moved = "https://mstar.uz/moved.xml";
        await using var host = await EngineHost.StartAsync();
        var finder = (await host.RegisterAsync()).PipelineId;
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        var planned = (await host.RegisterAsync(pipelineScope: new() { Url = listing })).PipelineId;
        host.Fetcher.Set(listing, $"<urlset><url><loc>{ad}</loc></url></urlset>", "application/xml");
        host.Fetcher.Set(ad, """
            <html lang="en"><script type="application/ld+json">{"@type":"Event","@id":"#event",
            "name":"The fixture","description":"An event with music.","startDate":"2026-11-01T19:00:00+05:00"}</script></html>
            """);
        await StartAsync(host, finder, WorkType.Capture);
        await host.DrainAsync();
        (await SyncPlanAsync(host, listing)).Updated.Should().Be(1, "the plan adopts the second pipeline");
        await StartAsync(host, planned, type);
        // The sync takes the rows by id: it holds the posts lock and waits for the finder's row.
        await using var rival = new NpgsqlConnection(host.ConnectionString);
        await rival.OpenAsync();
        await using var held = await rival.BeginTransactionAsync();
        await using (var take = new NpgsqlCommand($"SELECT 1 FROM scfd.pipelines WHERE id='{finder}' FOR UPDATE", rival, held))
            await take.ExecuteNonQueryAsync();

        var syncing = Task.Run(() => SyncPlanAsync(host, moved));
        await UntilAsync(async () => await host.ScalarAsync<long>(RowWaiters) == 1);
        // The listing waits for the posts lock before it names its pipeline, so the sync can take the row in full.
        var completing = Task.Run(() => host.ProcessAsync());
        await UntilAsync(async () => await host.ScalarAsync<long>(AdvisoryWaiters) == 1);
        await held.RollbackAsync();

        (await syncing).Updated.Should().Be(1, "a sync that ends in a deadlock stops the host's start");
        (await completing).Should().BeTrue("a listing that ends in a deadlock is read again");
        (await host.ScalarAsync<string>("SELECT scope->>'url' FROM scfd.pipelines WHERE id=@id", ("id", planned))).Should().Be(moved);
        (await host.ScalarAsync<string>("SELECT state FROM scfd.work_item WHERE pipeline_id=@id AND target=@listing", ("id", planned), ("listing", listing))).Should().Be("done");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_link_pipelines WHERE pipeline_id=@id", ("id", planned))).Should().Be(1, "the listing names the finder's ad");
    }

    [Fact]
    public async Task UpdatePipeline_ShouldMoveItAndListACheck_WhileAReadingOfItsSourceIsSaved()
    {
        await using var host = await EngineHost.StartAsync();
        var pipeline = (await host.RegisterAsync()).PipelineId;
        var source = await host.ScalarAsync<Guid>("SELECT content_source_id FROM scfd.pipelines");
        (await ImportAsync(host, source)).Should().BeOfType<Result<CaptureSaveResult>.Success>();
        await host.ExecuteAsync("UPDATE scfd.post_links SET check_capability='none'");
        // A saved reading holds its link first and the pipeline's key after it.
        await using var reading = new NpgsqlConnection(host.ConnectionString);
        await reading.OpenAsync();
        await using var held = await reading.BeginTransactionAsync();
        await using (var link = new NpgsqlCommand("SELECT 1 FROM scfd.post_links FOR NO KEY UPDATE", reading, held))
            await link.ExecuteNonQueryAsync();

        var updating = Task.Run(async () =>
        {
            using var scope = host.Services.CreateScope();

            return await scope.ServiceProvider.GetRequiredService<IRegistrationBroker>().UpdatePipelineAsync(pipeline, new PipelineUpdate
            {
                Scope = new() { Url = "https://mstar.uz/moved.xml" },
                Schedules = [new() { Type = WorkType.Check, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(2) }],
            });
        });
        await UntilAsync(async () => await host.ScalarAsync<long>(RowWaiters) == 1);
        await using (var name = new NpgsqlCommand($"SELECT 1 FROM scfd.pipelines WHERE id='{pipeline}' FOR KEY SHARE", reading, held))
            await name.ExecuteNonQueryAsync();
        await held.CommitAsync();

        (await updating).Should().BeOfType<Result<PipelineModel>.Success>();
        (await host.ScalarAsync<string>("SELECT check_capability FROM scfd.post_links")).Should().Be("full");
    }

    [Fact]
    public async Task Claim_ShouldNotDeadlock_WhenItFailsAnItemWhileAPageThatListsItsAdCompletes()
    {
        const string catalog = "https://mstar.uz/sitemap.xml";
        await using var host = await EngineHost.StartAsync();
        var pipeline = (await host.RegisterAsync(schedules:
        [
            new() { Type = WorkType.PostPreviewCapture, ModeType = ScheduleModeType.Manual, Stage = new() { BatchSize = 1 } },
            new() { Type = WorkType.PostFollowUpCapture, ModeType = ScheduleModeType.Manual, Stage = new() { BatchSize = 1, Parallel = 2 } },
        ])).PipelineId;
        host.Fetcher.Set(catalog, "<urlset><url><loc>https://mstar.uz/events/1</loc></url></urlset>", "application/xml");
        await StartAsync(host, pipeline, WorkType.PostPreviewCapture);
        await host.DrainAsync();
        await StartAsync(host, pipeline, WorkType.PostFollowUpCapture);
        // Every claim is lost with its worker, so the next one fails the item.
        for (int claim = 0; claim < ScfdEngine.MaxAttemptsPerItem; claim++)
        {
            (await ClaimAsync(host, ScfdEngine.ClaimPoolType.Parallel)).Should().NotBeNull();
            host.Clock.Advance(TimeSpan.FromSeconds(31));
        }

        // A failure count for the page to clear, so its completion writes the lane row after the listing.
        await host.ExecuteAsync("UPDATE scfd.host_lane SET consecutive_failures=1");
        await StartAsync(host, pipeline, WorkType.PostPreviewCapture);
        await using var rival = new NpgsqlConnection(host.ConnectionString);
        await rival.OpenAsync();
        await using var held = await rival.BeginTransactionAsync();
        await using (var take = new NpgsqlCommand("SELECT 1 FROM scfd.catalog_pages FOR NO KEY UPDATE", rival, held))
            await take.ExecuteNonQueryAsync();

        // The page holds the listing and waits; the claim then fails the item of that listing.
        var reading = Task.Run(() => host.ProcessAsync());
        await UntilAsync(async () => await host.ScalarAsync<long>(RowWaiters) == 1);
        var claiming = Task.Run(() => ClaimAsync(host, ScfdEngine.ClaimPoolType.Parallel));
        await UntilAsync(async () => await host.ScalarAsync<long>(RowWaiters) == 2);
        await held.RollbackAsync();

        (await reading).Should().BeTrue("a page that ends in a deadlock waits out its lease");
        (await claiming).Should().BeNull();
        (await host.ScalarAsync<string>("SELECT detail_state||' '||detail_attempts||' '||(reserved_run_id IS NULL) FROM scfd.discoveries"))
            .Should().Be("failed 1 true", "the failed item still releases its listing");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PartitionUpkeep_ShouldAddItsMonth_WhileAPageStoresItsCapture(bool isPageFirst)
    {
        const string ad = "https://mstar.uz/events/1";
        await using var host = await EngineHost.StartAsync();
        var pipeline = (await host.RegisterAsync()).PipelineId;
        host.Fetcher.Set("https://mstar.uz/sitemap.xml", $"<urlset><url><loc>{ad}</loc></url></urlset>", "application/xml");
        await StartAsync(host, pipeline, WorkType.Capture);
        await host.ProcessAsync();
        const string partitions = "SELECT array_agg(inhrelid::regclass::text ORDER BY 1) FROM pg_inherits WHERE inhparent='scfd.captures'::regclass";
        var months = await host.ScalarAsync<string[]>(partitions);
        await host.ExecuteAsync($"DROP TABLE {months[^1]}; UPDATE scfd.host_lane SET consecutive_failures=1");
        await using var rival = new NpgsqlConnection(host.ConnectionString);
        await rival.OpenAsync();
        await using var held = await rival.BeginTransactionAsync();
        async Task TakeAsync(string sql)
        {
            await using var take = new NpgsqlCommand(sql, rival, held);
            await take.ExecuteNonQueryAsync();
        }
        // The page writes its lane after its capture and waits there; a read of captures holds the upkeep back instead.
        if (!isPageFirst)
            await TakeAsync("SELECT count(*) FROM scfd.captures");
        host.Fetcher.Set(ad, async (_, _) =>
        {
            if (isPageFirst)
                await TakeAsync("SELECT 1 FROM scfd.host_lane FOR NO KEY UPDATE");

            return host.Fetcher.Response(ad, """
                <html lang="en"><script type="application/ld+json">{"@type":"Event","@id":"#event",
                "name":"The fixture","description":"An event with music.","startDate":"2026-11-01T19:00:00+05:00"}</script></html>
                """);
        });
        Func<Task>[] writers = [() => host.ProcessAsync(), () => host.Services.GetRequiredService<CapturePartitions>().EnsureAsync(CancellationToken.None)];

        var first = Task.Run(writers[isPageFirst ? 0 : 1]);
        await PostsLock.WaitForWaitersAsync(host.ConnectionString, 1);
        var second = Task.Run(writers[isPageFirst ? 1 : 0]);
        await PostsLock.WaitForWaitersAsync(host.ConnectionString, 2);
        await held.RollbackAsync();
        await Task.WhenAll(first, second);

        (await host.ScalarAsync<string[]>(partitions)).Should().Equal(months);
        (await host.ScalarAsync<string>("SELECT string_agg(state||' '||attempts,',') FROM scfd.work_item")).Should().Be("done 1,done 1", "the page is not read again");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.captures")).Should().Be(1);
    }

    private static async Task<ScfdEngine.WorkClaim?> ClaimAsync(EngineHost host, ScfdEngine.ClaimPoolType pool)
    {
        using var scope = host.Services.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<ScfdEngine>().ClaimAsync(pool, CancellationToken.None);
    }

    private static async Task StartAsync(
        EngineHost host,
        Guid pipeline,
        WorkType type)
    {
        using var scope = host.Services.CreateScope();
        EngineHost.Data(await scope.ServiceProvider.GetRequiredService<IRunBroker>().StartAsync(pipeline, type));
    }

    /// <summary>Syncs a plan of one target that starts from <paramref name="url"/>, in a transaction of its own.</summary>
    private static async Task<PipelinePlanSyncOutcome> SyncPlanAsync(EngineHost host, string url)
    {
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ScfdDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var source = await db.ContentSources.SingleAsync();
        var plan = new PipelinePlanDeclaration
        {
            ContentSourceKey = source.Key,
            Targets =
            [
                new()
                {
                    Key = "events", Name = "Events", Url = url, Selection = new() { Section = "events" }, Limits = new(),
                    Operations = [new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(2) }],
                },
            ],
        };
        var outcome = EngineHost.Data(await scope.ServiceProvider.GetRequiredService<PipelinePlanSyncService>()
            .SyncAsync([plan], new Dictionary<ContentSourceKey, ContentSourceEntity> { [source.Key] = source }));
        await transaction.CommitAsync();

        return outcome;
    }

    private static async Task<int> TickAsync(EngineHost host)
    {
        using var scope = host.Services.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<ScfdEngine>().QueueDueAsync();
    }

    private static async Task<Result<CaptureSaveResult>> ImportAsync(EngineHost host, Guid source)
    {
        const string url = "https://mstar.uz/events/imported";
        using var scope = host.Services.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<IPostBroker>().SaveCaptureAsync(source, null, new Capture
        {
            ExternalKey = "imported", Url = url, RequestUrl = url, FinalUrl = url, CapturedAtUtc = host.Clock.GetUtcNow(),
            Body = "text"u8.ToArray(), ContentProjection = "text", HttpStatus = 200, ContentType = "text/html",
        }, PostStoreTests.Envelope("An imported event", "text"));
    }

    private static async Task UntilAsync(Func<Task<bool>> isReached)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (!await isReached())
            await Task.Delay(10, deadline.Token);
    }
}
