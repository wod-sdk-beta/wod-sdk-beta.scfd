using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using ClaimPoolType = WoD.Sdk.Beta.Be.Scfd.Module.Engine.ScfdEngine.ClaimPoolType;

namespace Scfd.Tests.Integration.Engine;

/// <summary>Which queued item a claim takes, and how much of the queue it reads to find it.</summary>
public sealed class WorkClaimTests
{
    private const string QueueIndexReads = "SELECT idx_tup_read FROM pg_stat_user_indexes WHERE indexrelname='ix_work_item_open'";

    [Fact]
    public async Task Claim_ShouldTakeTheQueueByPriorityThenDueTime()
    {
        await using var host = await StartAsync(items: 40);
        var expected = await host.ScalarAsync<string[]>("SELECT array_agg(target ORDER BY priority DESC,due_at,id) FROM scfd.work_item WHERE state='queued'");

        var claimed = new List<string>();
        while (await ClaimAsync(host, ClaimPoolType.Shared) is { } claim)
        {
            claimed.Add(claim.Item.Target);
            await host.ExecuteAsync("UPDATE scfd.work_item SET state='done',lease_until=NULL WHERE id=@id", ("id", claim.Item.WorkItemId));
        }

        claimed.Should().Equal(expected);
    }

    [Fact]
    public async Task Claim_ShouldStopAtTheFirstItemThatFits_WhenTheQueueIsLong()
    {
        await using var host = await StartAsync(items: 2000);

        (await ClaimAsync(host, ClaimPoolType.Shared)).Should().NotBeNull();

        await CloseAsync(host);
        (await host.ScalarAsync<long>(QueueIndexReads)).Should().BeInRange(1, 20);
    }

    [Theory]
    [InlineData("UPDATE scfd.host_lane SET paused_until=now()+interval '10 years'", "Shared")]
    [InlineData("UPDATE scfd.host_state SET retry_after_until=now()+interval '10 years'", "Shared")]
    [InlineData("SELECT 1", "Parallel")]
    public async Task Claim_ShouldNotReadTheQueue_WhenNoLaneOrRunOfThePoolIsOpen(string close, string pool)
    {
        await using var host = await StartAsync(items: 2000);
        await host.ExecuteAsync(close);

        (await ClaimAsync(host, Enum.Parse<ClaimPoolType>(pool))).Should().BeNull();

        await CloseAsync(host);
        (await host.ScalarAsync<long>(QueueIndexReads)).Should().Be(0);
    }

    [Fact]
    public async Task Claim_ShouldFailOnlyItsOwnItem_WhenARunsParallelCannotBeRead()
    {
        await using var host = await EngineHost.StartAsync();
        var broken = (await host.RegisterAsync()).PipelineId;
        var healthy = (await host.RegisterAsync(host: "elsewhere.uz")).PipelineId;
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        EngineHost.Data(await runs.StartAsync(broken, WorkType.PostPreviewCapture));
        await host.ExecuteAsync("UPDATE scfd.runs SET frozen=jsonb_set(frozen,'{stage,parallel}','\"many\"')");
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        EngineHost.Data(await runs.StartAsync(healthy, WorkType.Capture));

        var claim = await ClaimAsync(host, ClaimPoolType.Shared);

        claim!.Item.PipelineId.Should().Be(healthy);
        (await host.ScalarAsync<string>("SELECT state||' '||last_error FROM scfd.work_item WHERE pipeline_id=@id", ("id", broken)))
            .Should().Be("failed The run's frozen settings could not be read (JsonException at $.stage.parallel).");
    }

    /// <summary>Closes the host's connections and waits until their server processes have reported what they read.</summary>
    private static async Task CloseAsync(EngineHost host)
    {
        await host.Services.DisposeAsync();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (await host.ScalarAsync<long>("SELECT count(*) FROM pg_stat_activity WHERE datname=current_database() AND pid<>pg_backend_pid()") > 0)
            await Task.Delay(20, deadline.Token);
    }

    /// <summary>Starts a run and gives it queued items of every priority, several of them due at the same time.</summary>
    private static async Task<EngineHost> StartAsync(int items)
    {
        var host = await EngineHost.StartAsync();
        var pipeline = (await host.RegisterAsync()).PipelineId;
        using (var scope = host.Services.CreateScope())
            EngineHost.Data(await scope.ServiceProvider.GetRequiredService<IRunBroker>().StartAsync(pipeline, WorkType.Capture));
        await host.ExecuteAsync("""
            INSERT INTO scfd.work_item(id,run_id,pipeline_id,host_key,step,lane,plan_ref,route,target,priority,due_at,not_before,created_at)
            SELECT gen_random_uuid(),run_id,pipeline_id,host_key,step,lane,plan_ref,route,'https://mstar.uz/item/'||n,n%5,due_at-n%7*interval '1 minute',not_before,created_at
            FROM scfd.work_item,generate_series(1,@items) n
            """, ("items", items));
        await host.ExecuteAsync("ANALYZE scfd.work_item");

        return host;
    }

    private static async Task<ScfdEngine.WorkClaim?> ClaimAsync(EngineHost host, ClaimPoolType pool)
    {
        using var scope = host.Services.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<ScfdEngine>().ClaimAsync(pool, CancellationToken.None);
    }
}
