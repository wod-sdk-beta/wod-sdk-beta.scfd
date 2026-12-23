using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Scfd.Tests.Integration.Posts;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using Capture = WoD.Sdk.Beta.Be.Scfd.Collection.Readers.Capture;

namespace Scfd.Tests.Integration.Engine;

/// <summary>Writers that meet at the pipeline rows of one source all end, in whatever order they reach them.</summary>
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

    [Theory]
    [InlineData(WorkType.Capture, true)]
    [InlineData(WorkType.PostPreviewCapture, true)]
    [InlineData(WorkType.PostPreviewCapture, false)]
    public async Task PlanSync_ShouldMoveAPipeline_WhileAListingOfItCompletes(WorkType type, bool isSyncTheVictim)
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
        var completing = Task.Run(() => host.ProcessAsync());
        // PostgreSQL ends the session whose wait turns one second old inside the deadlock.
        await UntilAsync(async () => await host.ScalarAsync<long>(AdvisoryWaiters + (isSyncTheVictim ? " AND query_start<clock_timestamp()-interval '1.5 s'" : "")) == 1);
        await held.RollbackAsync();

        (await syncing).Updated.Should().Be(1, "a sync that ends in a deadlock stops the host's start");
        if (isSyncTheVictim)
            (await completing).Should().BeTrue();
        else
        {
            (await FluentActions.Awaiting(() => completing).Should().ThrowAsync<PostgresException>()).Which.SqlState.Should().Be(PostgresErrorCodes.DeadlockDetected);
            host.Clock.Advance(TimeSpan.FromMinutes(1));
            (await host.DrainAsync()).Should().BePositive("the listing is read again once its lease has run out");
        }
        (await host.ScalarAsync<string>("SELECT scope->>'url' FROM scfd.pipelines WHERE id=@id", ("id", planned))).Should().Be(moved);
        (await host.ScalarAsync<string>("SELECT state FROM scfd.work_item WHERE pipeline_id=@id AND target=@listing", ("id", planned), ("listing", listing))).Should().Be("done");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_link_pipelines WHERE pipeline_id=@id", ("id", planned))).Should().Be(1, "the listing names the finder's ad");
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
