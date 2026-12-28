using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoD.Sdk.Beta.Be.Scfd.Collection.Testing;
using WoD.Sdk.Beta.Be.Scfd.Module.Capabilities;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Runs;

namespace Scfd.Tests.Integration.Engine;

/// <summary>Runs the sample blockers through the claims, the real fetch and the store, and pins what stops.</summary>
/// <remarks>The answers are the corpus of <c>tests/Scfd.Collection.Tests.Unit/Blockers</c>.</remarks>
public sealed class BlockerChainTests
{
    private const string Site = "mstar.uz";
    private const string Neighbour = "other.uz";
    private static readonly DateTimeOffset Start = new(2026, 10, 27, 10, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan FetchPause = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan RefusalPause = TimeSpan.FromMinutes(15);

    [Theory]
    [InlineData("rate-limit-seconds")]
    [InlineData("rate-limit-date")]
    [InlineData("server-error")]
    [InlineData("connection-cut")]
    [InlineData("dns-filtered")]
    [InlineData("firewall-denied")]
    [InlineData("tls-refused")]
    [InlineData("network-sign-in-511")]
    [InlineData("cloudflare-interstitial")]
    [InlineData("turnstile")]
    [InlineData("waiting-room")]
    [InlineData("ip-block")]
    [InlineData("waf-rule")]
    [InlineData("geo-block")]
    [InlineData("legal-restriction")]
    [InlineData("login-redirect")]
    [InlineData("subscription-needed")]
    [InlineData("proxy-dead")]
    [InlineData("robots-forbidden")]
    public async Task BlockedHost_ShouldBeAskedForNothingUntilItsPauseEnds_WhileAnotherHostIsRead(string name)
    {
        var clock = new SkippingClock(Start);
        var blocker = BlockerCase.Read(Folder(name));
        var origin = Origin().Raise(Item(Site, 1), blocker);
        await using var host = await StartAsync(origin, clock);
        var pipeline = (await host.RegisterAsync(Site)).PipelineId;
        var run = await QueueAsync(host, pipeline);

        await DrainAsync(host, run);

        blocker.IsHostPaused.Should().BeTrue("the case belongs to a host");
        bool isRefusal = WorkCompletion.IsRefusal(blocker.OutcomeType);
        var asked = clock.GetUtcNow();
        var until = asked + (blocker.RetryAfter is { } wait ? wait - Late(blocker, asked) : isRefusal ? RefusalPause : FetchPause);
        var blocked = await ReadAsync(host, run);
        blocked.FetchOutcomeType.Should().Be(blocker.OutcomeType);
        blocked.Status.Should().Be(blocker.OutcomeType == FetchOutcomeType.HttpError ? RunStatus.Running : RunStatus.Failed,
            "an error leaves the run's other pages to the end of the pause; a refusal and a lost connection end it");
        (await PausesAsync(host)).Should().Be(((blocker.RetryAfter is null ? asked + FetchPause : until), until, blocker.ChallengeType?.ToString() ?? "", 1));

        var beside = await QueueAsync(host, (await host.RegisterAsync(Neighbour)).PipelineId);
        await host.DrainAsync();
        var read = await ReadAsync(host, beside);
        (read.Status, read.Captured).Should().Be((RunStatus.Completed, 2));

        int sent = origin.Requests.Count(uri => uri.Host == Site);
        await QueueAsync(host, pipeline);
        clock.Set(until - TimeSpan.FromSeconds(1));
        (await host.DrainAsync()).Should().Be(0, "the pause is still running");
        origin.Requests.Count(uri => uri.Host == Site).Should().Be(sent);

        Heal(origin);
        clock.Set(until);
        (await host.DrainAsync()).Should().BePositive("the pause is over");
        // A run an error left open ends without the page it lost; the run after it reads that page.
        clock.Set(until + TimeSpan.FromMinutes(1));
        var last = await QueueAsync(host, pipeline);
        await host.DrainAsync();

        (await ReadAsync(host, last)).Status.Should().Be(RunStatus.Completed);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_links WHERE url LIKE '%mstar.uz/item/%'")).Should().Be(2, "nothing is lost to the blocker");
        (await PausesAsync(host)).Failures.Should().Be(0);
    }

    [Theory]
    [InlineData("request-rejected-405", null)]
    [InlineData("captive-portal", null)]
    [InlineData("route-unavailable", null)]
    [InlineData("robots-path", null)]
    [InlineData("javascript-shell", FetchOutcomeType.CapabilityUnavailable)]
    [InlineData("age-gate", null)]
    public async Task BlockedPath_ShouldStopAlone_WhileTheHostsOtherPagesAreRead(string name, FetchOutcomeType? engine)
    {
        var clock = new SkippingClock(Start);
        var blocker = BlockerCase.Read(Folder(name));
        await using var host = await StartAsync(Origin().Raise(Item(Site, 1), blocker), clock);
        var run = await QueueAsync(host, (await host.RegisterAsync(Site)).PipelineId);

        await DrainAsync(host, run);

        blocker.IsHostPaused.Should().BeFalse("the case belongs to one path");
        var ended = await ReadAsync(host, run);
        (ended.Status, ended.Captured, ended.Failed, ended.FetchOutcomeType).Should().Be((RunStatus.Partial, 1, 1, engine ?? blocker.OutcomeType));
        ended.CompletionReasonType.Should().Be(RunReasonType.DetailFailures, "the run went on past the page");
        (await PausesAsync(host)).Should().Be(((DateTimeOffset?)null, (DateTimeOffset?)null, "", 0));
    }

    [Fact]
    public async Task Lane_ShouldKeepItsKindAndItsPause_WhenAReadInFlightOnlyMeetsTheHostsPause()
    {
        var clock = new SkippingClock(Start);
        await using var host = await StartAsync(Origin().Raise(Item(Site, 1), BlockerCase.Read(Folder("turnstile"))), clock);
        var pipeline = (await host.RegisterAsync(Site)).PipelineId;
        await QueueAsync(host, pipeline);
        (await host.ProcessAsync()).Should().BeTrue();
        await host.ExecuteAsync("UPDATE scfd.work_item SET priority=4 WHERE target LIKE '%/item/1'");
        using var scope = host.Services.CreateScope();
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();
        var refused = (await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Shared, CancellationToken.None))!;
        // The other item is hidden from its run's end, as an item another run holds is.
        await host.ExecuteAsync("UPDATE scfd.work_item SET state='done' WHERE state='running'");
        var late = (await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Shared, CancellationToken.None))!;
        await host.ExecuteAsync("UPDATE scfd.work_item SET state='running' WHERE id=@id", ("id", refused.Item.WorkItemId));

        await engine.ExecuteAsync(refused, CancellationToken.None);
        var first = await PausesAsync(host);
        await host.ExecuteAsync("UPDATE scfd.runs SET status='running'; UPDATE scfd.work_item SET state='running',lease_owner=@owner,lease_until=@until WHERE id=@id",
            ("owner", late.Owner), ("until", clock.GetUtcNow().AddMinutes(3)), ("id", late.Item.WorkItemId));
        await engine.ExecuteAsync(late, CancellationToken.None);

        first.Kind.Should().Be(nameof(ChallengeType.CaptchaTurnstile));
        (await PausesAsync(host)).Should().Be(first, "the host was asked once, so it refused once");
    }

    /// <summary>Gets how long after the start a wait named as a date was read, which shortens that wait.</summary>
    private static TimeSpan Late(BlockerCase blocker, DateTimeOffset asked) =>
        blocker.Answers[0].Contains("GMT", StringComparison.Ordinal) ? asked - Start : TimeSpan.Zero;

    private static string Folder(string name) => Path.Combine(AppContext.BaseDirectory, "Blockers", name);

    private static Uri Item(string site, int number) => new($"https://{site}/item/{number}");

    /// <summary>Answers a sitemap of two events on each site.</summary>
    private static BlockerOrigin Origin()
    {
        var origin = new BlockerOrigin();
        foreach (string site in new[] { Site, Neighbour })
        {
            origin.Page(new($"https://{site}/sitemap.xml"),
                $"<urlset><url><loc>{Item(site, 1)}</loc></url><url><loc>{Item(site, 2)}</loc></url></urlset>", "application/xml");
            foreach (int number in new[] { 1, 2 })
                origin.Page(Item(site, number), Event(number), "text/html");
        }

        return origin;
    }

    private static void Heal(BlockerOrigin origin) =>
        origin.Page(Item(Site, 1), Event(1), "text/html").Page(new($"https://{Site}/robots.txt"), "User-agent: *\nAllow: /", "text/plain");

    private static string Event(int number) => $$"""
        <html lang="en"><script type="application/ld+json">{"@type":"Event","@id":"#event",
        "name":"The fixture {{number}}","description":"An event with music.","startDate":"2026-11-0{{number}}T19:00:00+05:00"}</script></html>
        """;

    /// <summary>Wires the engine's host with the real fetch over the origin.</summary>
    private static Task<EngineHost> StartAsync(BlockerOrigin origin, TimeProvider clock) => EngineHost.StartAsync(services =>
    {
        services.RemoveAll<IPageFetcher>().RemoveAll<IFetchClientFactory>().RemoveAll<IChallengeDetector>();
        services.AddSingleton(clock).AddSingleton<IFetchTransportFactory>(origin);
        services.AddScfdFetching();
        services.Configure<ScfdEngineOptions>(options => options.LeaseDuration = TimeSpan.FromMinutes(3));
    });

    private static async Task<Guid> QueueAsync(EngineHost host, Guid pipeline)
    {
        using var scope = host.Services.CreateScope();

        return EngineHost.Data(await scope.ServiceProvider.GetRequiredService<IRunBroker>().StartAsync(pipeline)).Id;
    }

    /// <summary>Reads the sitemap and then the first event before the second, as far as the claims allow.</summary>
    private static async Task DrainAsync(EngineHost host, Guid run)
    {
        (await host.ProcessAsync()).Should().BeTrue();
        await host.ExecuteAsync("UPDATE scfd.work_item SET priority=4 WHERE run_id=@run AND target LIKE '%/item/1'", ("run", run));
        await host.DrainAsync();
    }

    private static async Task<RunModel> ReadAsync(EngineHost host, Guid run)
    {
        using var scope = host.Services.CreateScope();

        return EngineHost.Data(await scope.ServiceProvider.GetRequiredService<IRunBroker>().GetAsync(run));
    }

    /// <summary>Reads until when the fetch and the engine hold the site back, with the lane's kind and failures.</summary>
    private static async Task<(DateTimeOffset? Fetch, DateTimeOffset? Lane, string Kind, int Failures)> PausesAsync(EngineHost host) => (
        await host.ScalarAsync<DateTimeOffset?>("SELECT paused_until FROM scfd.host_state WHERE host_key='mstar.uz'"),
        await host.ScalarAsync<DateTimeOffset?>("SELECT max(paused_until) FROM scfd.host_lane WHERE host_key='mstar.uz'"),
        await host.ScalarAsync<string>("SELECT coalesce(max(last_challenge_type),'') FROM scfd.host_lane WHERE host_key='mstar.uz'"),
        await host.ScalarAsync<int>("SELECT max(consecutive_failures) FROM scfd.host_lane WHERE host_key='mstar.uz'"));

    /// <summary>Moves on by each wait that starts on it, so a paced fetch waits no real time.</summary>
    private sealed class SkippingClock(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset now = start;

        public override DateTimeOffset GetUtcNow() => now;

        internal void Set(DateTimeOffset moment) => now = moment;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            // Task.Delay hands its own task as the state; a deadline's timer is no wait and keeps real time.
            if (dueTime <= TimeSpan.Zero || state is not Task)
                return base.CreateTimer(callback, state, dueTime, period);

            now += dueTime;

            return base.CreateTimer(callback, state, TimeSpan.Zero, period);
        }
    }
}
