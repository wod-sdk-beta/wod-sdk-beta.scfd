using System.Collections.Concurrent;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Options;
using Npgsql;
using Scfd.Tests.Integration.Delivery;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using ClaimPoolType = WoD.Sdk.Beta.Be.Scfd.Module.Engine.ScfdEngine.ClaimPoolType;
using WorkClaim = WoD.Sdk.Beta.Be.Scfd.Module.Engine.ScfdEngine.WorkClaim;

namespace Scfd.Tests.Integration.Engine;

/// <summary>What the engine's limits and counts are worth when two worker processes share one database.</summary>
public sealed class TwoWorkerTests
{
    private const string Site = "mstar.uz";
    private const string OtherSite = "elsewhere.uz";
    private const string LateWorker = "late worker";
    private const long Gate = 90210;

    [Theory]
    [InlineData("Shared", 1)]
    [InlineData("Parallel", 3)]
    public async Task Claim_ShouldKeepTheLimit_WhenAnotherWorkerClaimsWhileItReadsTheQueue(string pool, int limit)
    {
        await using var host = await EngineHost.StartAsync();
        await QueueListingsAsync(host, items: 6, parallel: limit);
        await using var early = host.NewProcess("early worker");
        await using var late = host.NewProcess(LateWorker);
        var from = Enum.Parse<ClaimPoolType>(pool);
        await using var gate = await HoldLateClaimsAsync(host);

        // The late claim has read which items run and waits before it takes one; the early worker fills the limit then.
        var waiting = ClaimAsync(late, from);
        await PostsLock.WaitForWaitersAsync(host.ConnectionString, 1);
        for (int claimed = 0; claimed < limit; claimed++)
            (await ClaimAsync(early, from)).Should().NotBeNull();
        await gate.DisposeAsync();

        ((await waiting)?.Item.Target).Should().BeNull("the early worker's claims fill the limit");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.work_item WHERE state='running'")).Should().Be(limit);
    }

    [Fact]
    public async Task Queue_ShouldEndWithEveryItemReadAndEveryPostSavedOnce_WhenTwoWorkersShareIt()
    {
        const int listings = 40, pages = 15, parallel = 4;
        await using var host = await EngineHost.StartAsync();
        await QueueListingsAsync(host, listings, parallel);
        var other = (await host.RegisterAsync(OtherSite)).PipelineId;
        PublishCatalog(host, OtherSite, pages);
        var inParallel = new Gauge(reach: parallel);
        var inLane = new Gauge(reach: 1);
        for (int index = 1; index <= listings; index++)
            PublishEvent(host, Site, index, inParallel);
        for (int index = 1; index <= pages; index++)
            PublishEvent(host, OtherSite, index, inLane);
        await StartAsync(host, other, WorkType.Capture);

        await WorkAsync(host);

        host.Fetcher.Calls.Should().OnlyHaveUniqueItems().And.HaveCount(listings + pages + 2, "each site also has its catalog");
        (await host.ScalarAsync<string>("SELECT string_agg(DISTINCT state||' '||attempts,',') FROM scfd.work_item")).Should().Be("done 1");
        (await host.ScalarAsync<string>("SELECT string_agg(DISTINCT status||' '||failed,',') FROM scfd.runs")).Should().Be("completed 0");
        (await host.ScalarAsync<string>("SELECT (SELECT count(*) FROM scfd.posts)||' '||(SELECT count(*) FROM scfd.captures)||' '||sum(new_posts) FROM scfd.runs"))
            .Should().Be($"{listings + pages} {listings + pages} {listings + pages}");
        inParallel.Peak.Should().Be(parallel);
        inLane.Peak.Should().Be(1);
    }

    [Fact]
    public async Task RequestBudget_ShouldHold_WhenTwoWorkersReadOneRunInParallel()
    {
        const int budget = 10;
        await using var host = await EngineHost.StartAsync(services => services.Configure<ScfdEngineOptions>(options => options.MaxRequests = budget));
        var (_, runId) = await QueueListingsAsync(host, items: 30, parallel: 4);
        for (int index = 1; index <= 30; index++)
            PublishEvent(host, Site, index, new Gauge(reach: 1));
        host.Fetcher.Calls.Clear();

        await WorkAsync(host);

        host.Fetcher.Calls.Should().HaveCount(budget, "a page read past the budget is thrown away and read again by the next run");
        (await host.ScalarAsync<string>("SELECT requests||' '||captured||' '||completion_reason_type FROM scfd.runs WHERE id=@id", ("id", runId)))
            .Should().Be($"{budget} {budget} request_limit");
    }

    [Fact]
    public async Task Item_ShouldBeReadByTheHostWithItsReader_WhenAHostWithoutItAsksFirstEachTime()
    {
        bool isOlder = false;
        await using var host = await EngineHost.StartAsync(services =>
        {
            if (isOlder)
                services.RemoveAll<IStepBroker>();
        });
        var (_, runId) = await QueueListingsAsync(host, items: 1, parallel: 1);
        PublishEvent(host, Site, 1, new Gauge(reach: 1));
        isOlder = true;
        await using var older = host.NewProcess("older release");
        var from = host.Clock.GetUtcNow();

        // A worker polls again from the end of its claim, so the host that put an item back asks as soon as it is due.
        while (await host.ScalarAsync<bool>("SELECT finished_at IS NULL FROM scfd.runs WHERE id=@id", ("id", runId))
            && host.Clock.GetUtcNow() - from < TimeSpan.FromMinutes(10))
        {
            await TryProcessAsync(older);
            await TryProcessAsync(host.Services);
            host.Clock.Advance(TimeSpan.FromSeconds(2));
        }

        (await host.ScalarAsync<string>("SELECT status||' '||captured||' '||failed FROM scfd.runs WHERE id=@id", ("id", runId))).Should().Be("completed 1 0");
        (host.Clock.GetUtcNow() - from).Should().BeLessThan(TimeSpan.FromMinutes(2));
    }

    [Fact]
    public async Task AutoOff_ShouldCountEachFailedRunOnce_WhenTwoWorkersEndTwoRunsAtOnce()
    {
        const int rounds = 8;
        var events = new FakeLoggerProvider();
        await using var host = await EngineHost.StartAsync(services => services.AddSingleton<ILoggerProvider>(events));
        var (pipeline, first) = await QueueListingsAsync(host, items: 1, parallel: 2);
        await using (var scope = host.Services.CreateAsyncScope())
            EngineHost.Data(await scope.ServiceProvider.GetRequiredService<IRunBroker>().CancelAsync(first));
        await using var one = host.NewProcess("first worker");
        await using var two = host.NewProcess("second worker");
        for (int round = 0; round < rounds; round++)
        {
            // Two runs fail in each round, so a threshold of two is met by the second of them and one of three is not.
            int after = 2 + round % 2;
            host.Clock.Advance(TimeSpan.FromMinutes(1));
            await host.ExecuteAsync("""
                UPDATE scfd.pipelines SET failures_since=@now,auto_off_after=@after,auto_off_at=NULL,auto_off_run_id=NULL,auto_off_failures=NULL,auto_off_reason=NULL;
                UPDATE scfd.schedules SET is_enabled=true,mode_type='interval',every_interval='1 day',next_due_at=@now+interval '1 day' WHERE pipeline_id=@id;
                UPDATE scfd.discoveries SET detail_state='pending',detail_attempts=0,next_detail_at=@now,reserved_run_id=NULL
                """, ("now", host.Clock.GetUtcNow()), ("after", after), ("id", pipeline));
            var bothAsked = new Barrier(2);
            foreach (string url in new[] { Catalog(Site), Listing(Site, 1) })
                host.Fetcher.Set(url, (_, _) => Task.Run(() =>
                {
                    bothAsked.SignalAndWait(TimeSpan.FromSeconds(20)).Should().BeTrue("the two runs are read at the same time");
                    return new FetchResponse { OutcomeType = FetchOutcomeType.NetworkError, ResourceUsage = new() { Requests = 1 } };
                }));
            await StartAsync(host, pipeline, WorkType.Capture);
            host.Clock.Advance(TimeSpan.FromSeconds(1));
            var newest = await StartAsync(host, pipeline, WorkType.PostFollowUpCapture);

            await Task.WhenAll(ProcessAsync(one), ProcessAsync(two));

            bool isOff = after == 2;
            (await host.ScalarAsync<string>("SELECT COALESCE(auto_off_failures||' '||auto_off_run_id,'on') FROM scfd.pipelines WHERE id=@id", ("id", pipeline)))
                .Should().Be(isOff ? $"2 {newest}" : "on", "round {0}", round);
            (await host.ScalarAsync<bool>("SELECT bool_or(is_enabled) FROM scfd.schedules WHERE pipeline_id=@id", ("id", pipeline))).Should().Be(!isOff);
            events.Collector.GetSnapshot(clear: true).Count(record => record.Id.Id == 1018).Should().Be(isOff ? 1 : 0, "a pipeline goes off once");
        }
    }

    /// <summary>Runs two workers with their own services until no run is left to work on.</summary>
    private static async Task WorkAsync(EngineHost host)
    {
        await using var first = host.NewProcess("first worker");
        await using var second = host.NewProcess("second worker");
        ScfdWorker[] workers = [NewWorker(first), NewWorker(second)];
        await Task.WhenAll(workers.Select(worker => worker.StartAsync(CancellationToken.None)));

        try
        {
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
            while (await host.ScalarAsync<bool>("SELECT EXISTS(SELECT 1 FROM scfd.runs WHERE status IN ('queued','running','paused'))"))
                await Task.Delay(50, deadline.Token);
        }
        finally
        {
            await Task.WhenAll(workers.Select(worker => worker.StopAsync(CancellationToken.None)));
            foreach (var worker in workers)
                worker.Dispose();
        }
    }

    private static ScfdWorker NewWorker(IServiceProvider process)
    {
        return new(process.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new ScfdEngineOptions { PollInterval = TimeSpan.FromMilliseconds(20), ParallelSlots = 8 }), SystemUtcClock.Instance, TimeProvider.System,
            NullLogger<ScfdWorker>.Instance);
    }

    /// <summary>Queues a follow-up run over a section's listings, each still to be read.</summary>
    /// <returns>The pipeline and its run.</returns>
    private static async Task<(Guid PipelineId, Guid RunId)> QueueListingsAsync(
        EngineHost host,
        int items,
        int parallel)
    {
        var pipeline = (await host.RegisterAsync(Site, schedules:
        [
            new() { Type = WorkType.PostPreviewCapture, ModeType = ScheduleModeType.Manual, Stage = new() },
            new() { Type = WorkType.PostFollowUpCapture, ModeType = ScheduleModeType.Manual, Stage = new() { BatchSize = items, Parallel = parallel } },
        ])).PipelineId;
        PublishCatalog(host, Site, items);
        await StartAsync(host, pipeline, WorkType.PostPreviewCapture);
        await host.DrainAsync();
        host.Clock.Advance(TimeSpan.FromSeconds(1));

        return (pipeline, await StartAsync(host, pipeline, WorkType.PostFollowUpCapture));
    }

    private static async Task<Guid> StartAsync(
        EngineHost host,
        Guid pipeline,
        WorkType kind)
    {
        using var scope = host.Services.CreateScope();

        return EngineHost.Data(await scope.ServiceProvider.GetRequiredService<IRunBroker>().StartAsync(pipeline, kind)).Id;
    }

    private static void PublishCatalog(
        EngineHost host,
        string site,
        int items)
    {
        host.Fetcher.Set(Catalog(site),
            "<urlset>" + string.Concat(Enumerable.Range(1, items).Select(index => $"<url><loc>{Listing(site, index)}</loc></url>")) + "</urlset>", "application/xml");
    }

    /// <summary>Publishes an event page that takes a moment to answer, counted by the gauge meanwhile.</summary>
    private static void PublishEvent(
        EngineHost host,
        string site,
        int index,
        Gauge gauge)
    {
        host.Fetcher.Set(Listing(site, index), async (_, token) =>
        {
            await gauge.HoldAsync(TimeSpan.FromMilliseconds(30), token);

            return host.Fetcher.Response(Listing(site, index), $$"""
                <html lang="en"><script type="application/ld+json">{"@type":"Event","@id":"#event","name":"Event {{index}} of {{site}}",
                "description":"The evening number {{index}} at {{site}}.","startDate":"2026-11-01T19:00:00+05:00"}</script></html>
                """);
        });
    }

    /// <summary>Makes a claim of the late worker wait inside its statement until the returned gate is disposed.</summary>
    private static async Task<NpgsqlConnection> HoldLateClaimsAsync(EngineHost host)
    {
        var gate = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(host.ConnectionString) { Pooling = false }.ConnectionString);
        await gate.OpenAsync();
        await using var command = new NpgsqlCommand($"""
            CREATE FUNCTION scfd.fixture_gate() RETURNS boolean LANGUAGE plpgsql VOLATILE AS $$
            BEGIN
              IF current_setting('application_name')='{LateWorker}' AND current_query() LIKE '%SKIP LOCKED%' THEN PERFORM pg_advisory_xact_lock_shared({Gate}); END IF;
              RETURN true;
            END $$;
            ALTER TABLE scfd.content_source_settings RENAME TO fixture_settings;
            CREATE VIEW scfd.content_source_settings AS SELECT * FROM scfd.fixture_settings WHERE scfd.fixture_gate();
            SELECT pg_advisory_lock({Gate})
            """, gate);
        await command.ExecuteNonQueryAsync();

        return gate;
    }

    private static async Task<WorkClaim?> ClaimAsync(IServiceProvider process, ClaimPoolType pool)
    {
        await using var scope = process.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<ScfdEngine>().ClaimAsync(pool, CancellationToken.None);
    }

    /// <summary>Works one item; asks again while the other worker's claim holds the lane both items wait for.</summary>
    private static async Task ProcessAsync(IServiceProvider process)
    {
        await using var scope = process.CreateAsyncScope();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        while (!await scope.ServiceProvider.GetRequiredService<ScfdEngine>().ProcessNextAsync())
            await Task.Delay(10, deadline.Token);
    }

    private static async Task<bool> TryProcessAsync(IServiceProvider process)
    {
        await using var scope = process.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<ScfdEngine>().ProcessNextAsync();
    }

    private static string Catalog(string site)
    {
        return $"https://{site}/sitemap.xml";
    }

    private static string Listing(string site, int index)
    {
        return $"https://{site}/events/{index}";
    }

    /// <summary>Counts how many fetches are under way at once, and holds them until that many were.</summary>
    private sealed class Gauge(int reach)
    {
        private readonly ConcurrentBag<int> _seen = [];
        private int _current;

        internal int Peak => _seen.Max();

        internal async Task HoldAsync(TimeSpan time, CancellationToken token)
        {
            _seen.Add(Interlocked.Increment(ref _current));
            do
                await Task.Delay(time, token);
            while (Peak < reach);
            Interlocked.Decrement(ref _current);
        }
    }
}
