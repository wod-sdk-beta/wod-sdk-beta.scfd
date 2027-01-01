using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Scfd.Tests.Integration.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using ClaimPoolType = WoD.Sdk.Beta.Be.Scfd.Module.Engine.ScfdEngine.ClaimPoolType;

namespace Scfd.Tests.Integration.Claims;

/// <summary>Two claimers at once take no more than a lane, or a run's parallel fetches, allows.</summary>
public sealed class LaneClaimTests
{
    [Fact]
    public async Task Claim_ShouldTakeNothing_WhileAnotherClaimerHoldsTheLane()
    {
        await using var host = await StartAsync();
        await using var rival = new NpgsqlConnection(host.ConnectionString);
        await rival.OpenAsync();
        await using var holding = await rival.BeginTransactionAsync();
        await using (var hold = new NpgsqlCommand("SELECT 1 FROM scfd.host_lane FOR NO KEY UPDATE", rival, holding))
            await hold.ExecuteNonQueryAsync();

        (await ClaimAsync(host, ClaimPoolType.Shared)).Should().BeNull();

        await holding.RollbackAsync();
        (await ClaimAsync(host, ClaimPoolType.Shared)).Should().NotBeNull();
    }

    [Fact]
    public async Task Claim_ShouldGiveTheLaneToOneClaimer_WhenTwoAskAtOnce()
    {
        await using var host = await StartAsync();

        for (var round = 0; round < 300; round++)
        {
            var claims = await Task.WhenAll(Task.Run(() => ClaimAsync(host, ClaimPoolType.Shared)), Task.Run(() => ClaimAsync(host, ClaimPoolType.Shared)));

            claims.Count(claim => claim is not null).Should().Be(1, $"round {round} has one lane");
            await ReturnToQueueAsync(host);
        }
    }

    [Fact]
    public async Task Claim_ShouldHoldARunToItsParallelFetches_WhenTwoAskForItsLastOne()
    {
        await using var host = await StartAsync();
        await host.ExecuteAsync("""UPDATE scfd.runs SET frozen=jsonb_set(frozen,'{stage}','{"parallel":2}')""");

        for (var round = 0; round < 300; round++)
        {
            (await ClaimAsync(host, ClaimPoolType.Parallel)).Should().NotBeNull();

            var claims = await Task.WhenAll(
                Task.Run(() => ClaimAsync(host, ClaimPoolType.Parallel)), Task.Run(() => ClaimAsync(host, ClaimPoolType.Parallel)));

            claims.Count(claim => claim is not null).Should().Be(1, $"round {round} has one fetch left");
            await ReturnToQueueAsync(host);
        }
    }

    [Fact]
    public async Task Claim_ShouldGiveASerialRunOneFetch_WhenItsItemsWaitInTwoLanes()
    {
        await using var host = await StartAsync();
        await host.ExecuteAsync("""
            INSERT INTO scfd.host_lane(host_key,lane) SELECT host_key,'contact' FROM scfd.host_lane;
            UPDATE scfd.work_item SET lane='contact' WHERE target LIKE '%/item/%'
            """);
        // One request is left of the budget, so a second item under way would spend one more.
        await host.ExecuteAsync("UPDATE scfd.runs SET requests=@most-1", ("most", new ScfdEngineOptions().MaxRequests));
        await using var other = host.NewProcess("other worker");

        (await ClaimAsync(host, ClaimPoolType.Shared)).Should().NotBeNull();
        using var scope = other.CreateScope();
        (await scope.ServiceProvider.GetRequiredService<ScfdEngine>().ClaimAsync(ClaimPoolType.Shared, CancellationToken.None))
            .Should().BeNull("a run without parallel fetches has one item under way, whatever its lanes");

        await ReturnToQueueAsync(host);
        for (var round = 0; round < 50; round++)
        {
            var claims = await Task.WhenAll(Task.Run(() => ClaimAsync(host, ClaimPoolType.Shared)), Task.Run(() => ClaimAsync(host, ClaimPoolType.Shared)));

            claims.Count(claim => claim is not null).Should().Be(1, $"round {round} has one fetch");
            await ReturnToQueueAsync(host);
        }
    }

    private static Task ReturnToQueueAsync(EngineHost host)
    {
        return host.ExecuteAsync("""
            UPDATE scfd.work_item SET state='queued',attempts=0,lease_owner=NULL,lease_until=NULL;
            DELETE FROM scfd.step_attempts
            """);
    }

    /// <summary>Starts a run with several queued items on its one lane.</summary>
    private static async Task<EngineHost> StartAsync()
    {
        var host = await EngineHost.StartAsync();
        var pipeline = (await host.RegisterAsync()).PipelineId;
        using (var scope = host.Services.CreateScope())
            EngineHost.Data(await scope.ServiceProvider.GetRequiredService<IRunBroker>().StartAsync(pipeline, WorkType.Capture));
        await host.ExecuteAsync("""
            INSERT INTO scfd.work_item(id,run_id,pipeline_id,host_key,step,lane,plan_ref,route,target,priority,due_at,not_before,created_at)
            SELECT gen_random_uuid(),run_id,pipeline_id,host_key,step,lane,plan_ref,route,'https://mstar.uz/item/'||n,priority,due_at,not_before,created_at
            FROM scfd.work_item,generate_series(1,8) n
            """);

        return host;
    }

    private static async Task<ScfdEngine.WorkClaim?> ClaimAsync(EngineHost host, ClaimPoolType pool)
    {
        using var scope = host.Services.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<ScfdEngine>().ClaimAsync(pool, CancellationToken.None);
    }
}
