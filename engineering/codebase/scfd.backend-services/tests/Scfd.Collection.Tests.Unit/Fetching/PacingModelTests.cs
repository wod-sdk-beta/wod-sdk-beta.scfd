using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

namespace Scfd.Collection.Tests.Unit.Fetching;

/// <summary>Pins the pacing model over virtual time: the gap, the named wait and the deadline.</summary>
public sealed class PacingModelTests
{
    private static readonly TimeSpan[] Paces = [TimeSpan.Zero, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(60)];
    private static readonly int?[] CrawlDelays = [null, null, 5, 45, 120];
    private static readonly TimeSpan?[] OwnGaps = [null, TimeSpan.FromMilliseconds(250), TimeSpan.FromSeconds(2)];
    private static readonly TimeSpan[] Latencies = [TimeSpan.Zero, TimeSpan.Zero, TimeSpan.FromMilliseconds(300), TimeSpan.FromSeconds(3)];
    private static readonly TimeSpan[] Holds = [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(100)];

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

        simulation.Transport.Reply = uri => uri.AbsolutePath == "/robots.txt"
            ? ("User-agent: *\n" + (origins[uri.GetLeftPart(UriPartial.Authority)] is { } delay ? $"Crawl-delay: {delay}\n" : string.Empty) + "Allow: /", TimeSpan.Zero, null)
            : ("content", callers.Single(caller => uri.AbsolutePath.StartsWith(caller.Path + "/", StringComparison.Ordinal)).Latency, null);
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
        // Rule A: the next request to a host starts no sooner than the gap of the one before it.
        foreach (string host in hosts)
        {
            var onHost = starts.Where(start => start.Uri.Host == host).OrderBy(start => start.At).ToArray();
            for (int index = 1; index < onHost.Length; index++)
            {
                var (uri, at) = onHost[index - 1];
                var crawl = TimeSpan.FromSeconds(origins[uri.GetLeftPart(UriPartial.Authority)] ?? 0);
                var caller = callers.SingleOrDefault(candidate => uri.AbsolutePath.StartsWith(candidate.Path + "/", StringComparison.Ordinal));
                TimeSpan gap = caller is null ? Longer(crawl, callers.Where(candidate => candidate.Origin.EndsWith(host, StringComparison.Ordinal)).Min(candidate => candidate.Gap))
                    : Longer(caller.Gap, caller.IsObeying ? crawl : TimeSpan.Zero);

                (onHost[index].At - at).Should().BeGreaterThanOrEqualTo(gap, $"{onHost[index].Uri} follows {uri} ({because})");
            }
        }

        // Rule C: a page that was not asked for names its wait, and every page is read once in the end.
        foreach (var ask in asks)
        {
            if (ask.OutcomeType == FetchOutcomeType.FetchTimeout)
                (ask.RetryAfter is not null && ask.PageRequests == 0).Should().BeTrue($"{ask.Uri} was not asked for and must say when to ask ({because})");
            else
                (ask.OutcomeType, ask.PageRequests).Should().Be((FetchOutcomeType.Ok, 1), $"{ask.Uri} ({because})");
            // Rule E: no fetch outlasts its deadline, whoever holds the host.
            (ask.Ended - ask.Asked).Should().BeLessThanOrEqualTo(simulation.Options.Timeout, $"{ask.Uri} ({because})");
        }

        int pages = callers.Sum(caller => caller.Pages);
        asks.Count(ask => ask.OutcomeType == FetchOutcomeType.Ok).Should().Be(pages, because);
        starts.Count(start => start.Uri.AbsolutePath != "/robots.txt").Should().Be(pages, $"no page is asked for twice ({because})");
        // Rule D: the rules of an origin are read once while they are kept.
        if (simulation.Clock.GetUtcNow() - started < simulation.Options.RobotsCacheDuration)
            starts.Where(start => start.Uri.AbsolutePath == "/robots.txt").GroupBy(start => start.Uri.GetLeftPart(UriPartial.Authority))
                .Should().OnlyContain(origin => origin.Count() == 1, because);
    }

    /// <summary>Reads a page as a loop owner does: it waits out each named wait and asks again.</summary>
    private static async Task ReadAsync(FetchSimulation simulation, List<Ask> asks, FetchRequest request)
    {
        while (true)
        {
            var asked = simulation.Clock.GetUtcNow();
            int before = simulation.Transport.Starts.Count(start => start.Uri == request.Uri);
            var response = await simulation.Fetcher.FetchAsync(request);
            lock (asks)
                asks.Add(new Ask(request.Uri, asked, simulation.Clock.GetUtcNow(), response.OutcomeType, response.RetryAfter,
                    simulation.Transport.Starts.Count(start => start.Uri == request.Uri) - before));

            if (response is not { OutcomeType: FetchOutcomeType.FetchTimeout, RetryAfter: { } wait })
                return;

            await Task.Delay(wait > TimeSpan.FromMilliseconds(1) ? wait : TimeSpan.FromMilliseconds(1), simulation.Clock);
        }
    }

    private static T Pick<T>(Random random, T[] values) => values[random.Next(values.Length)];

    private static TimeSpan Longer(TimeSpan left, TimeSpan right) => left > right ? left : right;

    private sealed record Caller(string Origin, string Path, bool IsPaced, TimeSpan? OwnGap, TimeSpan Gap, bool IsObeying, int Pages,
        TimeSpan StartsAfter, TimeSpan Latency);

    private sealed record Ask(Uri Uri, DateTimeOffset Asked, DateTimeOffset Ended, FetchOutcomeType OutcomeType, TimeSpan? RetryAfter, int PageRequests);
}
