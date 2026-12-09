using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;

namespace Scfd.Tests.Integration.Engine;

/// <summary>Runs the real <see cref="ScfdWorker"/> over the real engine and PostgreSQL, with fixture fetches and a fake clock for
/// its poll interval, and watches how often it ticks and how many claims it runs at once.</summary>
public sealed class ScfdWorkerTests
{
    private static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(300);
    private const int IdleRounds = 5;

    [Fact]
    public async Task IdleWorker_ShouldWaitThePollIntervalBetweenTicks_AfterAClaimHasFinished()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(schedules: [PostPreviewCaptureSchedule()]);
        const string sitemap = "https://mstar.uz/sitemap.xml";
        var released = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        host.Fetcher.Set(sitemap, async (_, token) =>
        {
            await released.Task.WaitAsync(token);

            return host.Fetcher.Response(sitemap, "<urlset><url><loc>https://mstar.uz/events/1</loc></url></urlset>", "application/xml");
        });
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var run = EngineHost.Data(await runs.StartAsync(registration.PipelineId, WorkType.PostPreviewCapture));
        var ticks = new TickCounter(host.Services.GetRequiredService<IServiceScopeFactory>());
        var clock = new PollClock();
        using var worker = NewWorker(ticks, clock, parallelSlots: 4);

        await worker.StartAsync(CancellationToken.None);

        try
        {
            // The claim holds its fetch, so the worker waits on its first poll or on the claim, whichever ends first.
            await WaitForAsync(() => clock.Polls >= 1, "the worker to wait on its first poll while the claim runs");
            released.SetResult();
            await WaitForAsync(async () => EngineHost.Data(await runs.GetAsync(run.Id)).Status == RunStatus.Completed, "the claim to finish");
            // The claim's end wakes the worker once, and it then waits on a poll alone: its second.
            await WaitForAsync(() => clock.Polls >= 2, "the worker to wait on a poll after the claim ended");
            int before = ticks.Created;

            // Each tick opens one scope, so a worker that waits the poll interval ticks once for each interval the clock passes; one
            // that re-queries the queue at once with no wait ticks again and again while the clock stands still.
            for (int round = 1; round <= IdleRounds; round++)
            {
                clock.Advance(Poll);
                await WaitForAsync(() => clock.Polls >= 2 + round, $"the worker to wait on poll {2 + round}");
            }

            // A spin takes real time to show: the one real wait of this test, a quiet check on a clock that stands still.
            await Task.Delay(TimeSpan.FromMilliseconds(100));

            (ticks.Created - before).Should().Be(IdleRounds, "an idle worker waits the poll interval between its ticks, finished claims or not");
            clock.Polls.Should().Be(2 + IdleRounds, "each tick of an idle worker starts exactly one poll");
        }
        finally
        {
            await worker.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task WorkerWithNoParallelRun_ShouldRunOneClaimAtATime_AndTakeEveryClaim()
    {
        await using var host = await EngineHost.StartAsync();
        var inFlight = new Gauge();
        string[] sites = ["alpha.uz", "bravo.uz", "charlie.uz"];
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var started = new List<Guid>();
        foreach (string site in sites)
        {
            var registration = await host.RegisterAsync(site, schedules: [PostPreviewCaptureSchedule()]);
            string url = $"https://{site}/sitemap.xml";
            host.Fetcher.Set(url, async (_, token) =>
            {
                await inFlight.HoldAsync(TimeSpan.FromMilliseconds(250), token);

                return host.Fetcher.Response(url, "<urlset></urlset>", "application/xml");
            });
            started.Add(EngineHost.Data(await runs.StartAsync(registration.PipelineId, WorkType.PostPreviewCapture)).Id);
        }
        var ticks = new TickCounter(host.Services.GetRequiredService<IServiceScopeFactory>());
        var clock = new FakeTimeProvider();
        using var worker = NewWorker(ticks, clock, parallelSlots: 4);

        await worker.StartAsync(CancellationToken.None);

        try
        {
            await WaitForAsync(async () => (await Task.WhenAll(started.Select(async id => EngineHost.Data(await runs.GetAsync(id)).Status)))
                .All(status => status == RunStatus.Completed), "the three runs to finish", clock);
        }
        finally
        {
            await worker.StopAsync(CancellationToken.None);
        }

        host.Fetcher.Calls.Should().BeEquivalentTo(sites.Select(site => $"https://{site}/sitemap.xml"));
        inFlight.Peak.Should().Be(1, "with no parallel run only the shared slot works, one claim at a time");
    }

    [Fact]
    public async Task WorkerWithAParallelRun_ShouldFetchItsItemsAtOnce()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(schedules:
        [
            PostPreviewCaptureSchedule(),
            new() { Type = WorkType.PostFollowUpCapture, ModeType = ScheduleModeType.Manual, Stage = new() { BatchSize = 3, Parallel = 3 } },
        ]);
        host.Fetcher.Set("https://mstar.uz/sitemap.xml", "<urlset>" + string.Concat(Enumerable.Range(1, 3)
            .Select(index => $"<url><loc>https://mstar.uz/events/{index}</loc></url>")) + "</urlset>", "application/xml");
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        EngineHost.Data(await runs.StartAsync(registration.PipelineId, WorkType.PostPreviewCapture));

        (await host.DrainAsync()).Should().Be(1);
        var inFlight = new Gauge();
        for (int index = 1; index <= 3; index++)
        {
            string url = $"https://mstar.uz/events/{index}";
            host.Fetcher.Set(url, async (_, token) =>
            {
                await inFlight.HoldAsync(TimeSpan.FromMilliseconds(400), token);

                return host.Fetcher.Response(url, "<html></html>");
            });
        }
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        var postFollowUpCapture = EngineHost.Data(await runs.StartAsync(registration.PipelineId, WorkType.PostFollowUpCapture));
        var ticks = new TickCounter(host.Services.GetRequiredService<IServiceScopeFactory>());
        var clock = new FakeTimeProvider();
        using var worker = NewWorker(ticks, clock, parallelSlots: 4);

        await worker.StartAsync(CancellationToken.None);

        try
        {
            await WaitForAsync(async () => EngineHost.Data(await runs.GetAsync(postFollowUpCapture.Id)).Status
                is not (RunStatus.Queued or RunStatus.Running), "the Post FollowUp Capture run to end", clock);
        }
        finally
        {
            await worker.StopAsync(CancellationToken.None);
        }

        inFlight.Peak.Should().BeGreaterThan(1, "a run that sets parallel fetches runs its claims in the parallel slots");
    }

    [Fact]
    public async Task Worker_ShouldStillRunTheClaims_WhenEverySchedulerTickThrows()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(schedules: [PostPreviewCaptureSchedule()]);
        var scheduled = await host.RegisterAsync("bravo.uz", schedules:
            [new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromMinutes(5) }]);
        host.Fetcher.Set("https://mstar.uz/sitemap.xml", "<urlset></urlset>", "application/xml");
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var run = EngineHost.Data(await runs.StartAsync(registration.PipelineId, WorkType.PostPreviewCapture));
        // Every write to a schedule row fails, the scheduler's own fallback included, so each tick's queueing throws as a whole.
        await host.ExecuteAsync("""
            CREATE FUNCTION scfd.fixture_refuse_schedule() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN RAISE EXCEPTION 'fixture: schedules cannot be written'; END $$;
            CREATE TRIGGER fixture_refuse_schedule BEFORE UPDATE ON scfd.schedules FOR EACH ROW EXECUTE FUNCTION scfd.fixture_refuse_schedule();
            """);
        var clock = new FakeTimeProvider();
        using var worker = NewWorker(host.Services.GetRequiredService<IServiceScopeFactory>(), clock, parallelSlots: 1);

        await worker.StartAsync(CancellationToken.None);

        try
        {
            await WaitForAsync(async () => EngineHost.Data(await runs.GetAsync(run.Id)).Status == RunStatus.Completed,
                "the queued run to finish while the scheduler fails", clock);
        }
        finally
        {
            await worker.StopAsync(CancellationToken.None);
        }

        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.runs WHERE pipeline_id=@pipeline", ("pipeline", scheduled.PipelineId)))
            .Should().Be(0, "the failed tick rolled its queueing back");
    }

    private static ScfdWorker NewWorker(IServiceScopeFactory scopes, FakeTimeProvider clock, int parallelSlots) => new(scopes,
        Options.Create(new ScfdEngineOptions { Enabled = true, PollInterval = Poll, ParallelSlots = parallelSlots }),
        clock, NullLogger<ScfdWorker>.Instance);

    private static ScheduleDeclaration PostPreviewCaptureSchedule() => new() { Type = WorkType.PostPreviewCapture, ModeType = ScheduleModeType.Manual, Stage = new() };

    private static Task WaitForAsync(Func<bool> done, string what) => WaitForAsync(() => Task.FromResult(done()), what);

    /// <summary>Waits for a condition that DB work or the worker's own ticks settle; the wait itself is real time. A worker clock
    /// passed in lets one poll interval pass for each check that finds the work undone, so no claim waits on a poll that stands still.</summary>
    private static async Task WaitForAsync(Func<Task<bool>> done, string what, FakeTimeProvider? workerClock = null)
    {
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (!await done())
        {
            if (DateTime.UtcNow > deadline)
                throw new TimeoutException("Timed out waiting for " + what + ".");

            workerClock?.Advance(Poll);
            await Task.Delay(25);
        }
    }

    /// <summary>A fake clock that counts the timers it hands out; the worker starts one for each wait on its poll interval.</summary>
    private sealed class PollClock() : FakeTimeProvider(new DateTimeOffset(2026, 10, 27, 9, 0, 0, TimeSpan.Zero))
    {
        private int polls;

        internal int Polls => Volatile.Read(ref polls);

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = base.CreateTimer(callback, state, dueTime, period);
            Interlocked.Increment(ref polls);

            return timer;
        }
    }

    /// <summary>Counts the scopes the worker opens; it opens one for each tick and one for each claim it runs.</summary>
    private sealed class TickCounter(IServiceScopeFactory inner) : IServiceScopeFactory
    {
        private int created;

        internal int Created => Volatile.Read(ref created);

        public IServiceScope CreateScope()
        {
            Interlocked.Increment(ref created);
            return inner.CreateScope();
        }
    }

    /// <summary>Holds a fetch for a while and records how many fetches were held at once.</summary>
    private sealed class Gauge
    {
        private int current;
        private int peak;

        internal int Peak => Volatile.Read(ref peak);

        internal async Task HoldAsync(TimeSpan time, CancellationToken token)
        {
            int now = Interlocked.Increment(ref current);
            int seen;
            while ((seen = Volatile.Read(ref peak)) < now && Interlocked.CompareExchange(ref peak, now, seen) != seen)
            {
            }

            try
            {
                await Task.Delay(time, token);
            }
            finally
            {
                Interlocked.Decrement(ref current);
            }
        }
    }
}
