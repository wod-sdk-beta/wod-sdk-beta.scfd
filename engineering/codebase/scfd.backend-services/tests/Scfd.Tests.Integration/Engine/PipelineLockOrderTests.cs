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
        var readingBeside = Task.Run(() => host.ProcessAsync());
        await UntilAsync(async () => await host.ScalarAsync<long>(RowWaiters) == 2);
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

    private static async Task StartAsync(EngineHost host, Guid pipeline, WorkType type)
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
