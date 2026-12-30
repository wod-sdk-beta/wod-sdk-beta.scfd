using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Runs.Enums;

namespace Scfd.Tests.Integration.Engine;

/// <summary>The host lanes the engine reports, with the work open on each.</summary>
public sealed class HostHealthTests
{
    [Fact]
    public async Task Hosts_ShouldCountTheOpenWorkOfEachLane_AndListALaneOnlyOnceItHadWork()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync();
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var run = EngineHost.Data(await runs.StartAsync(registration.PipelineId));
        await host.ExecuteAsync("DELETE FROM scfd.work_item WHERE run_id<>@run; DELETE FROM scfd.host_lane; INSERT INTO scfd.host_lane(host_key,lane,consecutive_failures) VALUES('mstar.uz','busy',2),('mstar.uz','finished',0),('mstar.uz','unused',0)", ("run", run.Id));
        await host.ExecuteAsync("""
            INSERT INTO scfd.work_item(id,run_id,pipeline_id,host_key,step,lane,target,state,due_at,not_before,created_at)
            SELECT gen_random_uuid(),w.run_id,w.pipeline_id,'mstar.uz',w.step,s.lane,s.lane || s.state || n,s.state,now(),now(),now()
            FROM scfd.work_item w,(VALUES('busy','queued',3),('busy','running',2),('busy','done',4),('finished','done',5),('finished','failed',1)) s(lane,state,items),
                generate_series(1,s.items) n
            """);

        var lanes = EngineHost.Data(await runs.HostsAsync());

        lanes.Select(lane => (lane.HostKey, lane.Lane, lane.ConsecutiveFailures, lane.Queued, lane.Running)).Should().Equal(
            ("mstar.uz", "busy", 2, 3, 2), ("mstar.uz", "finished", 0, 0, 0));
    }

    [Fact]
    public async Task Hosts_ShouldShowThePauseInForceThatLastsLongest_AndWhoseItIs()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync();
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        EngineHost.Data(await runs.StartAsync(registration.PipelineId));
        var now = host.Clock.GetUtcNow();
        DateTimeOffset past = now.AddMinutes(-1), soon = now.AddMinutes(15), later = now.AddHours(1);

        async Task<(DateTimeOffset?, HostPauseScopeType?, FetchOutcomeType?, ChallengeType?)> PauseAsync(
            DateTimeOffset lane,
            DateTimeOffset paused,
            DateTimeOffset retryAfter)
        {
            await host.ExecuteAsync("""
                UPDATE scfd.host_lane SET paused_until=@lane,last_challenge_type='CaptchaTurnstile';
                UPDATE scfd.host_state SET paused_until=@paused,retry_after_until=@retry,pause_reason='Blocked',pause_challenge_type='GeoBlock'
                """, ("lane", lane), ("paused", paused), ("retry", retryAfter));
            var read = EngineHost.Data(await runs.HostsAsync()).Should().ContainSingle().Subject;

            return (read.PausedUntilUtc, read.PauseScopeType, read.PauseReasonType, read.PauseChallengeType);
        }

        var lanes = (FetchOutcomeType.Challenge, ChallengeType.CaptchaTurnstile);
        (await PauseAsync(soon, past, past)).Should().Be((soon, HostPauseScopeType.Lane, lanes.Item1, lanes.Item2));
        (await PauseAsync(soon, later, past)).Should().Be((later, HostPauseScopeType.Host, FetchOutcomeType.Blocked, ChallengeType.GeoBlock));
        (await PauseAsync(soon, past, later)).Should().Be((later, HostPauseScopeType.Host, FetchOutcomeType.Blocked, ChallengeType.GeoBlock),
            "a Retry-After holds the claim as the host's pause does");
        (await PauseAsync(later, soon, past)).Should().Be((later, HostPauseScopeType.Lane, lanes.Item1, lanes.Item2));
        (await PauseAsync(past, past, past)).Should().Be(((DateTimeOffset?)null, (HostPauseScopeType?)null,
            (FetchOutcomeType?)null, (ChallengeType?)null));

        // The claim skips the host's pause for Post Content Processing, so a lane with that work alone is not held by it.
        await host.ExecuteAsync("UPDATE scfd.runs SET type='post_content_processing'");

        (await PauseAsync(soon, later, later)).Should().Be((soon, HostPauseScopeType.Lane, lanes.Item1, lanes.Item2));
        (await PauseAsync(past, later, later)).Should().Be(((DateTimeOffset?)null, (HostPauseScopeType?)null,
            (FetchOutcomeType?)null, (ChallengeType?)null));
    }

    [Fact]
    public async Task Hosts_ShouldReadOnlyTheOpenWork()
    {
        await using var host = await EngineHost.StartAsync();
        await host.ExecuteAsync("""
            SET session_replication_role = replica;
            INSERT INTO scfd.host_lane(host_key,lane) SELECT 'host-' || n,'default' FROM generate_series(0,4) n;
            INSERT INTO scfd.work_item(id,run_id,pipeline_id,host_key,step,target,state,due_at,not_before,created_at)
            SELECT gen_random_uuid(),gen_random_uuid(),gen_random_uuid(),'host-' || n%5,'detail','t' || n,
                CASE WHEN n>1980 THEN 'running' WHEN n>1960 THEN 'queued' ELSE 'done' END,now(),now(),now() FROM generate_series(1,2000) n;
            ANALYZE scfd.host_lane, scfd.work_item
            """);

        string plan = await QueryPlan.ReadAsync(host.ConnectionString, PostgresHostRepository.LanesSql);

        plan.Should().Contain("ix_work_item_claim").And.Contain("ix_work_item_lease", "each index holds one open state")
            .And.Contain("ix_work_item_host_lane").And.NotContain("Seq Scan on work_item");
    }
}
