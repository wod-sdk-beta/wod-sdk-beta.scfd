using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Runs;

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
