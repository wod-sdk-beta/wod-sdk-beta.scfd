using System.Net;
using System.Net.Http.Headers;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

namespace Scfd.Collection.Tests.Unit.Fetching;

/// <summary>Pins the pacing model over virtual time: the gap, the named wait, the pause and the deadline.</summary>
public sealed class PacingModelTests
{
    private static readonly TimeSpan[] Paces = [TimeSpan.Zero, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(60)];
    private static readonly int?[] CrawlDelays = [null, null, 5, 45, 120];
    private static readonly TimeSpan?[] OwnGaps = [null, TimeSpan.FromMilliseconds(250), TimeSpan.FromSeconds(2)];
    private static readonly TimeSpan[] Latencies = [TimeSpan.Zero, TimeSpan.Zero, TimeSpan.FromMilliseconds(300), TimeSpan.FromSeconds(3)];
    private static readonly TimeSpan[] Holds = [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(100)];
    private static readonly TroubleType[] Troubles = [TroubleType.None, TroubleType.None, TroubleType.None, TroubleType.None, TroubleType.Failed, TroubleType.Silent];
    private static readonly TimeSpan Never = TimeSpan.FromDays(20);

    [Fact]
    public async Task PacedFetches_ShouldKeepTheirGap_WhenAnUnpacedReadHeldTheHostMeanwhile()
    {
        var simulation = new FetchSimulation();
        simulation.Transport.Reply = uri => ("content", uri.AbsolutePath == "/slow" ? TimeSpan.FromSeconds(1) : TimeSpan.Zero, null);
        var asks = new List<Ask>();
        var actors = Enumerable.Range(0, 5).Select(detail => simulation.Start(() => ReadAsync(simulation, asks, new FetchRequest
        {
            Uri = new Uri($"https://example.com/detail/{detail}"), RobotsPolicyType = RobotsPolicyType.Ignore, Pace = new RequestPace(),
        }))).ToList();
        actors.Add(simulation.Start(async () =>
        {
            await Task.Delay(TimeSpan.FromSeconds(1), simulation.Clock);
            await ReadAsync(simulation, asks, new FetchRequest { Uri = new Uri("https://example.com/slow"), RobotsPolicyType = RobotsPolicyType.Ignore });
        }));

        simulation.Run();
        await Task.WhenAll(actors);

        var starts = simulation.Transport.Starts.Select(start => start.At).Order().ToArray();
        starts.Should().HaveCount(6, "each page is asked for once");
        starts.Zip(starts.Skip(1), (first, second) => second - first).Should().OnlyContain(gap => gap >= TimeSpan.FromSeconds(2));
    }

    [Theory]
    [InlineData("failed", 5, new[] { 0, 1, 2, 3 }, FetchOutcomeType.NetworkError)]
    [InlineData("oversize", 5, new[] { 0, 1, 2 }, FetchOutcomeType.ResponseTooLarge)]
    [InlineData("silent", 3600, new[] { 0, 35, 36 }, FetchOutcomeType.FetchTimeout)]
    public async Task QueuedFetches_ShouldSendNothing_WhenTheRequestAheadOfThemFails(
        string kind,
        int latency,
        int[] arrivals,
        FetchOutcomeType expected)
    {
        var simulation = new FetchSimulation();
        var started = simulation.Clock.GetUtcNow();
        if (kind == "oversize")
            simulation.Options.MaximumResponseBytes = 10;
        simulation.Transport.Reply = _ => (new string('x', 100), TimeSpan.FromSeconds(latency), null);
        simulation.Transport.Fault = _ => kind == "failed" ? new HttpRequestException("reset") : null;
        var answers = new (FetchResponse Response, TimeSpan Ended)[arrivals.Length];
        var actors = arrivals.Select((arrival, index) => simulation.Start(async () =>
        {
            if (arrival > 0)
                await Task.Delay(TimeSpan.FromSeconds(arrival), simulation.Clock);
            var response = await simulation.Fetcher.FetchAsync(new FetchRequest { Uri = new Uri($"https://example.com/{index}"), RobotsPolicyType = RobotsPolicyType.Ignore });
            answers[index] = (response, simulation.Clock.GetUtcNow() - started);
        })).ToArray();

        simulation.Run();
        await Task.WhenAll(actors);

        simulation.Transport.Starts.Should().ContainSingle("the pause is recorded before the lock is given up").Which.Uri.AbsolutePath.Should().Be("/0");
        answers.Should().OnlyContain(answer => answer.Response.OutcomeType == expected);
        var ended = TimeSpan.FromSeconds(Math.Min(latency, 60));
        answers.Should().OnlyContain(answer => answer.Ended == ended, "the record of a failure waits for nobody");
        var state = simulation.Hosts.State("example.com");
        state.ConsecutiveFailures.Should().Be(1);
        state.PausedUntil.Should().Be(started + ended + simulation.Options.RefusalBackoff);
    }

    [Theory]
    [InlineData(20, false)]
    [InlineData(20, true)]
    [InlineData(33, false)]
    [InlineData(33, true)]
    public async Task Fetch_ShouldWaitForTheHostsLockUntilItsOwnDeadline_WhoeverHoldsIt(int seconds, bool paced)
    {
        var simulation = new FetchSimulation();
        await using var held = await simulation.Hosts.AcquireAsync("example.com", CancellationToken.None);
        FetchResponse? response = null;
        var actors = new[]
        {
            simulation.Start(async () =>
            {
                await Task.Delay(TimeSpan.FromSeconds(seconds), simulation.Clock);
                await held.DisposeAsync();
            }),
            simulation.Start(async () => response = await simulation.Fetcher.FetchAsync(new FetchRequest
            {
                Uri = new Uri("https://example.com/page"), RobotsPolicyType = RobotsPolicyType.Ignore, Pace = paced ? new RequestPace() : null,
            })),
        };

        simulation.Run();
        await Task.WhenAll(actors);

        // A reply needs half the deadline, so a longer wait puts the page off, as a next start that far away does.
        bool isRead = seconds < 30;
        response!.OutcomeType.Should().Be(isRead ? FetchOutcomeType.Ok : FetchOutcomeType.FetchTimeout);
        response.IsDeferred.Should().Be(!isRead);
        simulation.Transport.Starts.Should().HaveCount(isRead ? 1 : 0);
        simulation.Hosts.State("example.com").ConsecutiveFailures.Should().Be(0);
    }

    [Fact]
    public async Task PacedRefusal_ShouldStillPauseTheHost_WhenAnUnpacedReadHoldsItsLockMeanwhile()
    {
        var simulation = new FetchSimulation();
        simulation.Transport.Reply = uri => ("content", TimeSpan.FromSeconds(uri.AbsolutePath == "/slow" ? 40 : 5), null);
        simulation.Transport.Response = uri => uri.AbsolutePath == "/slow" ? null
            : new HttpResponseMessage(HttpStatusCode.TooManyRequests) { Headers = { RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromHours(2)) } };
        FetchResponse? refused = null;
        var actors = new[]
        {
            simulation.Start(async () => refused = await simulation.Fetcher.FetchAsync(new FetchRequest
            {
                Uri = new Uri("https://example.com/page"), RobotsPolicyType = RobotsPolicyType.Ignore, Pace = new RequestPace(),
            })),
            simulation.Start(async () =>
            {
                await Task.Delay(TimeSpan.FromSeconds(1), simulation.Clock);
                await simulation.Fetcher.FetchAsync(new FetchRequest { Uri = new Uri("https://example.com/slow"), RobotsPolicyType = RobotsPolicyType.Ignore });
            }),
        };

        simulation.Run();
        await Task.WhenAll(actors);

        refused!.OutcomeType.Should().Be(FetchOutcomeType.RateLimited);
        refused.RetryAfter.Should().Be(TimeSpan.FromHours(2));
        simulation.Hosts.State("example.com").RetryAfterUntil.Should().Be(simulation.Clock.GetUtcNow().AddHours(2), "the record waited 37 s for the lock");
    }

    [Fact]
    public async Task PacedFetch_ShouldGiveUpItsRecord_WhenTheHostStaysLockedForAnotherDeadline()
    {
        var simulation = new FetchSimulation();
        var started = simulation.Clock.GetUtcNow();
        simulation.Transport.Reply = _ => ("content", TimeSpan.FromSeconds(5), null);
        FetchResponse? response = null;
        TimeSpan ended = default;
        var actors = new[]
        {
            simulation.Start(async () =>
            {
                response = await simulation.Fetcher.FetchAsync(new FetchRequest
                {
                    Uri = new Uri("https://example.com/page"), RobotsPolicyType = RobotsPolicyType.Ignore, Pace = new RequestPace(),
                });
                ended = simulation.Clock.GetUtcNow() - started;
            }),
            simulation.Start(async () =>
            {
                await Task.Delay(TimeSpan.FromSeconds(1), simulation.Clock);
                await using var held = await simulation.Hosts.AcquireAsync("example.com", CancellationToken.None);
                await Task.Delay(TimeSpan.FromMinutes(10), simulation.Clock);
            }),
        };

        simulation.Run();
        await Task.WhenAll(actors);

        ended.Should().Be(TimeSpan.FromSeconds(65), "the reply came after 5 s and its record waits for the lock at most as long as a fetch may");
        response!.OutcomeType.Should().Be(FetchOutcomeType.FetchTimeout);
        response.IsDeferred.Should().BeFalse("the page was asked for");
    }

    [Fact]
    public async Task RandomSchedules_ShouldKeepEachGapNameEachWaitAndEndByTheDeadline()
    {
        for (int seed = 1; seed <= 40; seed++)
            await CheckAsync(seed);
    }

    private static async Task CheckAsync(int seed)
    {
        var random = new Random(seed);
        var simulation = new FetchSimulation();
        var origins = new Dictionary<string, int?>();
        var callers = new List<Caller>();
        var actors = new List<Task>();
        var asks = new List<Ask>();
        string[] hosts = [.. Enumerable.Range(0, random.Next(1, 3)).Select(index => $"h{index}.example")];

        foreach (string host in hosts)
        {
            TimeSpan pace = Pick(random, Paces);
            simulation.Hosts.State(host).MinimumDelayMilliseconds = (int)pace.TotalMilliseconds;
            origins[$"http://{host}"] = Pick(random, CrawlDelays);
            origins[$"https://{host}"] = Pick(random, CrawlDelays);

            for (int index = random.Next(1, 6); index > 0; index--)
            {
                bool isPaced = random.Next(2) == 0;
                TimeSpan? ownGap = isPaced ? Pick(random, OwnGaps) : null;
                callers.Add(new Caller($"{(random.Next(3) == 0 ? "http" : "https")}://{host}", $"/c{callers.Count}", isPaced, ownGap,
                    ownGap ?? (pace > simulation.Options.MinimumDelay ? pace : simulation.Options.MinimumDelay), IsObeying: random.Next(4) > 0,
                    Pages: random.Next(1, 5), StartsAfter: TimeSpan.FromSeconds(random.Next(0, 31)), Latency: Pick(random, Latencies)));
            }

            for (int index = random.Next(0, 3); index > 0; index--)
            {
                TimeSpan at = TimeSpan.FromSeconds(random.Next(0, 120)), hold = Pick(random, Holds);
                actors.Add(simulation.Start(async () =>
                {
                    if (at > TimeSpan.Zero)
                        await Task.Delay(at, simulation.Clock);
                    await using var held = await simulation.Hosts.AcquireAsync(host, CancellationToken.None);
                    await Task.Delay(hold, simulation.Clock);
                }));
            }
        }

        // A page or a robots.txt may fail or stay silent the first time it is asked for.
        string[] urls = [.. origins.Keys.Select(origin => origin + "/robots.txt"),
            .. callers.SelectMany(caller => Enumerable.Range(0, caller.Pages).Select(page => $"{caller.Origin}{caller.Path}/{page}"))];
        var troubles = urls.ToDictionary(url => url, _ => Pick(random, Troubles), StringComparer.Ordinal);

        TroubleType Trouble(Uri uri)
        {
            return simulation.Transport.Starts.Count(start => start.Uri == uri) == 1 ? troubles[uri.AbsoluteUri] : TroubleType.None;
        }

        simulation.Transport.Fault = uri => Trouble(uri) == TroubleType.Failed ? new HttpRequestException("reset") : null;
        simulation.Transport.Reply = uri => uri.AbsolutePath == "/robots.txt"
            ? ("User-agent: *\n" + (origins[uri.GetLeftPart(UriPartial.Authority)] is { } delay ? $"Crawl-delay: {delay}\n" : string.Empty) + "Allow: /",
                Trouble(uri) == TroubleType.Silent ? Never : TimeSpan.Zero, null)
            : ("content", Trouble(uri) == TroubleType.Silent ? Never : CallerOf(uri)!.Latency, null);

        Caller? CallerOf(Uri uri)
        {
            return callers.SingleOrDefault(caller => uri.AbsolutePath.StartsWith(caller.Path + "/", StringComparison.Ordinal));
        }

        var started = simulation.Clock.GetUtcNow();
        actors.AddRange(callers.Select(caller => simulation.Start(async () =>
        {
            if (caller.StartsAfter > TimeSpan.Zero)
                await Task.Delay(caller.StartsAfter, simulation.Clock);
            for (int page = 0; page < caller.Pages; page++)
                await ReadAsync(simulation, asks, new FetchRequest
                {
                    Uri = new Uri($"{caller.Origin}{caller.Path}/{page}"),
                    RobotsPolicyType = caller.IsObeying ? RobotsPolicyType.Obey : RobotsPolicyType.Ignore,
                    Pace = caller.IsPaced ? new RequestPace { Gap = caller.OwnGap } : null,
                });
        })));

        simulation.Run();
        await Task.WhenAll(actors);

        string because = $"seed {seed}";
        var starts = simulation.Transport.Starts;
        var troubled = new HashSet<(Uri Uri, DateTimeOffset At)>(starts.GroupBy(start => start.Uri).Select(sends => sends.MinBy(send => send.At))
            .Where(first => troubles[first.Uri.AbsoluteUri] != TroubleType.None).Select(first => (first.Uri, first.At)));
        starts.Should().OnlyContain(start => !start.WasPaused, $"a paused host is sent nothing ({because})");
        // Rule A: the next request to a host starts no sooner than the gap of the one before it.
        foreach (string host in hosts)
        {
            var onHost = starts.Where(start => start.Uri.Host == host).OrderBy(start => start.At).ToArray();
            for (int index = 1; index < onHost.Length; index++)
            {
                var (uri, at, _) = onHost[index - 1];
                var crawl = TimeSpan.FromSeconds(origins[uri.GetLeftPart(UriPartial.Authority)] ?? 0);
                var caller = CallerOf(uri);
                var smallest = callers.Where(candidate => candidate.Origin.EndsWith(host, StringComparison.Ordinal)).Min(candidate => candidate.Gap);
                TimeSpan gap = caller is null ? Longer(crawl, smallest) : Longer(caller.Gap, caller.IsObeying ? crawl : TimeSpan.Zero);
                // One that kept the lock and got no reply pauses the host before the next can take a turn.
                if (troubled.Contains((uri, at)) && caller is not { IsPaced: true })
                    gap = simulation.Options.RefusalBackoff;

                (onHost[index].At - at).Should().BeGreaterThanOrEqualTo(gap, $"{onHost[index].Uri} follows {uri} ({because})");
            }
        }

        // Rule C: a page that was not asked for names its wait, and every page is read once in the end.
        foreach (var ask in asks)
        {
            if (ask.IsDeferred)
                (ask.OutcomeType, ask.RetryAfter is not null, ask.PageRequests).Should().Be((FetchOutcomeType.FetchTimeout, true, 0),
                    $"{ask.Uri} was not asked for and must say when to ask ({because})");
            else if (ask.OutcomeType == FetchOutcomeType.Ok)
                ask.PageRequests.Should().Be(1, $"{ask.Uri} ({because})");
            // Rule E: no fetch outlasts its deadline; a paced one that was sent may wait for the lock once more, for its record.
            bool hasRecord = !ask.IsDeferred && CallerOf(ask.Uri)!.IsPaced;
            (ask.Ended - ask.Asked).Should().BeLessThanOrEqualTo(simulation.Options.Timeout * (hasRecord ? 2 : 1), $"{ask.Uri} ({because})");
        }

        asks.Count(ask => ask.OutcomeType == FetchOutcomeType.Ok).Should().Be(callers.Sum(caller => caller.Pages), because);
        // A robots.txt that stayed silent fails the one read that asked for it, and a page is asked for again only after it failed.
        asks.Count(ask => ask is { OutcomeType: FetchOutcomeType.FetchTimeout, IsDeferred: false, PageRequests: 0 }).Should()
            .Be(troubled.Count(send => send.Uri.AbsolutePath == "/robots.txt" && troubles[send.Uri.AbsoluteUri] == TroubleType.Silent), because);
        foreach (var caller in callers.Where(caller => !caller.IsPaced))
            starts.Count(start => CallerOf(start.Uri) == caller).Should().Be(caller.Pages + troubled.Count(send => CallerOf(send.Uri) == caller),
                $"no page is asked for twice ({because})");
        // Rule D: the rules of an origin are read once while they are kept.
        if (simulation.Clock.GetUtcNow() - started < simulation.Options.RobotsCacheDuration)
            starts.Where(start => start.Uri.AbsolutePath == "/robots.txt" && !troubled.Contains((start.Uri, start.At)))
                .GroupBy(start => start.Uri.GetLeftPart(UriPartial.Authority)).Should().OnlyContain(origin => origin.Count() == 1, because);
    }

    /// <summary>Reads a page as a loop owner does: it waits out each named wait or pause and asks again.</summary>
    private static async Task ReadAsync(
        FetchSimulation simulation,
        List<Ask> asks,
        FetchRequest request)
    {
        for (int ask = 0; ask < 500; ask++)
        {
            var asked = simulation.Clock.GetUtcNow();
            int before = simulation.Transport.Starts.Count(start => start.Uri == request.Uri);
            var response = await simulation.Fetcher.FetchAsync(request);
            lock (asks)
                asks.Add(new Ask(request.Uri, asked, simulation.Clock.GetUtcNow(), response.OutcomeType, response.IsDeferred, response.RetryAfter,
                    simulation.Transport.Starts.Count(start => start.Uri == request.Uri) - before));

            if (response.OutcomeType == FetchOutcomeType.Ok)
                return;

            var wait = response.RetryAfter ?? simulation.Options.RefusalBackoff;
            await Task.Delay(wait > TimeSpan.FromMilliseconds(1) ? wait : TimeSpan.FromMilliseconds(1), simulation.Clock);
        }

        throw new InvalidOperationException($"{request.Uri} was asked for 500 times and never read.");
    }

    private static T Pick<T>(Random random, T[] values)
    {
        return values[random.Next(values.Length)];
    }

    private static TimeSpan Longer(TimeSpan left, TimeSpan right)
    {
        return left > right ? left : right;
    }

    private sealed record Caller(
        string Origin,
        string Path,
        bool IsPaced,
        TimeSpan? OwnGap,
        TimeSpan Gap,
        bool IsObeying,
        int Pages,
        TimeSpan StartsAfter,
        TimeSpan Latency);

    private sealed record Ask(
        Uri Uri,
        DateTimeOffset Asked,
        DateTimeOffset Ended,
        FetchOutcomeType OutcomeType,
        bool IsDeferred,
        TimeSpan? RetryAfter,
        int PageRequests);

    /// <summary>Refers to how the first request for a URL ends.</summary>
    private enum TroubleType
    {
        None,
        Failed,
        Silent,
    }
}
