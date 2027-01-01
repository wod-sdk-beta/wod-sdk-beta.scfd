using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Capabilities;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Runs;

namespace Scfd.Tests.Integration.Engine;

/// <summary>The host-pause lift, <see cref="ScfdEngine.UnpauseHostAsync"/>, over the real engine.</summary>
public sealed class HostUnpauseTests
{
    [Fact]
    public async Task UnpauseHost_ShouldReturnTheOldValues_LiftTheLaneAndHostPauses_AndLetTheNextClaimProceed()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync();
        Fixtures(host, count: 2);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var refused = EngineHost.Data(await runs.StartAsync(registration.PipelineId));
        await host.ProcessAsync();
        host.Fetcher.Set("https://mstar.uz/events/1", (_, _) => Task.FromResult(new FetchResponse
        {
            OutcomeType = FetchOutcomeType.Challenge, ChallengeType = ChallengeType.CaptchaTurnstile, ResourceUsage = new() { Requests = 1 },
        }));
        await host.ExecuteAsync("UPDATE scfd.work_item SET priority=4 WHERE run_id=@run AND target='https://mstar.uz/events/1'", ("run", refused.Id));
        (await host.ProcessAsync()).Should().BeTrue();
        var lanePause = host.Clock.GetUtcNow().AddMinutes(15);
        var hostPause = host.Clock.GetUtcNow().AddHours(1);
        var retryAfter = host.Clock.GetUtcNow().AddMinutes(30);
        await host.ExecuteAsync(
            "UPDATE scfd.host_state SET paused_until=@paused,retry_after_until=@retry,pause_reason='Challenge' WHERE host_key='mstar.uz'",
            ("paused", hostPause), ("retry", retryAfter));
        // A manual run's slot is its queue time, so the clock moves on (inside every pause) for the next run to be new.
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        Fixtures(host, count: 2);
        var next = EngineHost.Data(await runs.StartAsync(registration.PipelineId));

        next.Id.Should().NotBe(refused.Id);
        (await host.ProcessAsync()).Should().BeFalse("the refused lane and the host are paused");

        var before = EngineHost.Data(await scope.ServiceProvider.GetRequiredService<ScfdEngine>().UnpauseHostAsync("mstar.uz"));

        (before.HostKey, before.Lane, before.WasPaused, before.AtUtc).Should().Be(("mstar.uz", (string?)null, true, host.Clock.GetUtcNow()));
        before.Lanes.Should().Contain(lane => lane.PausedUntilUtc == lanePause && lane.ConsecutiveFailures == 1
            && lane.LastChallengeType == nameof(ChallengeType.CaptchaTurnstile));
        (before.HostPausedUntilUtc, before.RetryAfterUntilUtc, before.PauseReasonType).Should().Be((hostPause, retryAfter, "Challenge"));
        (await host.ScalarAsync<long>(
            "SELECT count(*) FROM scfd.host_lane WHERE host_key='mstar.uz' AND (paused_until IS NOT NULL OR consecutive_failures<>0)"))
            .Should().Be(0, "every lane's pause and failure streak is cleared");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.host_lane WHERE host_key='mstar.uz' AND last_challenge_type IS NOT NULL"))
            .Should().Be(1, "the last challenge stays as the record of the refusal");
        (await host.ScalarAsync<long>(
            "SELECT count(*) FROM scfd.host_state WHERE host_key='mstar.uz' AND paused_until IS NULL AND retry_after_until IS NULL AND pause_reason IS NULL"))
            .Should().Be(1, "the host's pause, Retry-After and reason are cleared");

        (await host.ProcessAsync()).Should().BeTrue("the next claim proceeds without waiting out the pause");
        await host.DrainAsync();
        EngineHost.Data(await runs.GetAsync(next.Id)).Status.Should().Be(RunStatus.Completed);
    }

    [Fact]
    public async Task UnpauseHost_WithALane_ShouldClearOnlyThatLaneAndTheHost_AndSayWhenNothingWasPaused()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync();
        Fixtures(host, count: 2);
        using var scope = host.Services.CreateScope();
        EngineHost.Data(await scope.ServiceProvider.GetRequiredService<IRunBroker>().StartAsync(registration.PipelineId));
        var lane = await host.ScalarAsync<string>("SELECT min(lane) FROM scfd.host_lane WHERE host_key='mstar.uz'");
        var until = host.Clock.GetUtcNow().AddHours(2);
        await host.ExecuteAsync("INSERT INTO scfd.host_lane(host_key,lane) VALUES('mstar.uz','other-lane')");
        await host.ExecuteAsync("UPDATE scfd.host_lane SET paused_until=@until,consecutive_failures=2 WHERE host_key='mstar.uz'", ("until", until));
        await host.ExecuteAsync("UPDATE scfd.host_state SET paused_until=@until WHERE host_key='mstar.uz'", ("until", until));
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();

        var before = EngineHost.Data(await engine.UnpauseHostAsync("mstar.uz", lane));

        before.WasPaused.Should().BeTrue();
        before.Lanes.Should().Equal(new HostLaneUnpause(lane, until, 2, null));
        before.HostPausedUntilUtc.Should().Be(until);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.host_lane WHERE host_key='mstar.uz' AND paused_until IS NOT NULL AND lane<>@lane",
            ("lane", lane))).Should().BeGreaterThan(0, "the other lanes keep their pause");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.host_lane WHERE host_key='mstar.uz' AND lane=@lane AND paused_until IS NULL "
            + "AND consecutive_failures=0", ("lane", lane))).Should().Be(1);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.host_state WHERE host_key='mstar.uz' AND paused_until IS NULL")).Should().Be(1);

        var again = EngineHost.Data(await engine.UnpauseHostAsync("mstar.uz", lane));

        again.WasPaused.Should().BeFalse("nothing on the lane or the host is paused any more");
        again.Lanes.Should().Equal(new HostLaneUnpause(lane, null, 0, null));
        (again.HostPausedUntilUtc, again.RetryAfterUntilUtc, again.PauseReasonType).Should().Be(((DateTimeOffset?)null, (DateTimeOffset?)null, (string?)null));

        Message(await engine.UnpauseHostAsync("nowhere.example")).Should().Contain("No host 'nowhere.example'");
        Message(await engine.UnpauseHostAsync("nowhere.example", lane)).Should().Contain("No host 'nowhere.example'");
        Message(await engine.UnpauseHostAsync("mstar.uz", "missing")).Should().Contain("Host 'mstar.uz' has no lane 'missing'");
    }

    [Fact]
    public async Task UnpauseHost_ShouldWaitPastACommandsTimeout_WhileAFetchHoldsTheHost()
    {
        await using var host = await EngineHost.StartAsync();
        var until = host.Clock.GetUtcNow().AddHours(2);
        await host.ExecuteAsync("INSERT INTO scfd.host_state(host_key,next_allowed_at,paused_until,updated_at) VALUES('mstar.uz',@now,@until,@now)",
            ("now", host.Clock.GetUtcNow()), ("until", until));
        await using var impatient = NpgsqlDataSource.Create(new NpgsqlConnectionStringBuilder(host.ConnectionString) { CommandTimeout = 1 });
        var hosts = new PostgresFetchHostRepository(
            host.Services.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey), new UtcClock(host.Clock));
        var fetching = await hosts.AcquireAsync("mstar.uz", CancellationToken.None);
        var lifting = new HostUnpauser(impatient, new UtcClock(host.Clock), NullLogger<HostUnpauser>.Instance).UnpauseHostAsync("mstar.uz");

        var ended = await Task.WhenAny(lifting, Task.Delay(TimeSpan.FromSeconds(2.5)));
        await fetching.DisposeAsync();

        ended.Should().NotBe(lifting, "a fetch may hold its host for longer than a command's timeout");
        EngineHost.Data(await lifting.WaitAsync(TimeSpan.FromSeconds(20))).HostPausedUntilUtc.Should().Be(until);
    }

    [Fact]
    public async Task UnpauseHost_ShouldLeaveNoKindForTheNextRead_WhenItLiftsAKindedPause()
    {
        const string Kinds = "SELECT count(*) FROM scfd.host_state WHERE pause_challenge_type IS NOT NULL";
        await using var host = await EngineHost.StartAsync();
        var database = host.Services.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey);
        var until = host.Clock.GetUtcNow().AddHours(2);
        await host.ExecuteAsync("""
            INSERT INTO scfd.host_state(host_key,next_allowed_at,paused_until,pause_reason,pause_challenge_type,updated_at)
            VALUES('mstar.uz',@now,@until,'Blocked','GeoBlock',@now)
            """, ("now", host.Clock.GetUtcNow()), ("until", until));
        var hosts = new PostgresFetchHostRepository(database, new UtcClock(host.Clock));

        EngineHost.Data(await new HostUnpauser(database, new UtcClock(host.Clock), NullLogger<HostUnpauser>.Instance).UnpauseHostAsync("mstar.uz"));

        (await host.ScalarAsync<long>(Kinds)).Should().Be(0, "the lift clears the kind with the pause it named");
        await using var lease = await hosts.AcquireAsync("mstar.uz", CancellationToken.None);
        lease.State.PauseChallengeType.Should().BeNull();
    }

    private static string Message(Result<HostUnpause> result)
    {
        return result.Should().BeOfType<Result<HostUnpause>.Failure>().Subject.Error.Message;
    }

    private static void Fixtures(EngineHost host, int count)
    {
        host.Fetcher.Set("https://mstar.uz/sitemap.xml", "<urlset>" + string.Concat(Enumerable.Range(1, count)
            .Select(index => $"<url><loc>https://mstar.uz/events/{index}</loc></url>")) + "</urlset>", "application/xml");
        for (var index = 1; index <= count; index++)
            host.Fetcher.Set($"https://mstar.uz/events/{index}", $$"""
                <html lang="en"><script type="application/ld+json">{"@type":"Event","@id":"#event",
                "name":"The fixture {{index}}","description":"An event with music.","startDate":"2026-11-0{{index}}T19:00:00+05:00"}</script></html>
                """);
    }
}
