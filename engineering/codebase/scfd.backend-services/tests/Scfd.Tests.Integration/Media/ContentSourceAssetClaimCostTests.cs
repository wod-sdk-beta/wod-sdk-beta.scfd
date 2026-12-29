using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Scfd.Tests.Integration.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Media;

namespace Scfd.Tests.Integration.Media;

/// <summary>How much of the image queue a claim reads while the hosts of its sources are paused.</summary>
public sealed class ContentSourceAssetClaimCostTests
{
    private const int DueImages = 5000;

    // The planner looks up the ends of an index, so a few rows are read whatever the statement asks for.
    private const long AFewRows = 20;

    private const string QueueReads = """
        SELECT (t.seq_tup_read+(SELECT sum(i.idx_tup_read) FROM pg_stat_user_indexes i WHERE i.relid=t.relid))::bigint
        FROM pg_stat_user_tables t WHERE t.relname='source_assets'
        """;

    [Fact]
    public async Task Claim_ShouldNotReadTheQueue_WhenEveryHostIsPaused()
    {
        await using var host = await StartAsync("mstar.uz", "elsewhere.uz");

        (await ClaimAsync(host)).Should().BeNull();

        (await ReadsAsync(host)).Should().BeLessThan(AFewRows);
    }

    [Fact]
    public async Task Claim_ShouldPassTheOlderImagesOfAPausedHostUnread_WhenAnotherSourceHasAJob()
    {
        await using var host = await StartAsync("mstar.uz");

        (await ClaimAsync(host))!.Host.Should().Be("elsewhere.uz");

        (await ReadsAsync(host)).Should().BeLessThan(AFewRows);
    }

    /// <summary>Queues many images of one source, all due, and one icon of another, and pauses hosts.</summary>
    private static async Task<EngineHost> StartAsync(params string[] pausedHosts)
    {
        var host = await EngineHost.StartAsync(services => services.AddScfdContentSourceAssetWorker());
        await host.RegisterAsync();
        await host.RegisterAsync(host: "elsewhere.uz");
        await host.ExecuteAsync("""
            INSERT INTO scfd.source_assets(id,content_source_id,kind,origin_url,retry_at)
            SELECT uuidv7(),s.id,'image',s.url || n || '.png',@now-interval '1 day' FROM scfd.content_sources s,generate_series(1,@images) n
            WHERE s.url LIKE '%mstar.uz%'
            UNION ALL
            SELECT uuidv7(),s.id,'favicon',s.url,@now-interval '1 hour' FROM scfd.content_sources s WHERE s.url LIKE '%elsewhere.uz%'
            """, ("now", host.Clock.GetUtcNow()), ("images", DueImages));
        await host.ExecuteAsync("""
            INSERT INTO scfd.host_state(host_key,next_allowed_at) VALUES ('mstar.uz',@now),('elsewhere.uz',@now)
            """, ("now", host.Clock.GetUtcNow()));
        // The planner's statistics are older than the pause, as autovacuum leaves them.
        await host.ExecuteAsync("ANALYZE");
        await host.ExecuteAsync("UPDATE scfd.host_state SET paused_until=@until WHERE host_key=ANY(@paused)",
            ("until", host.Clock.GetUtcNow().AddHours(1)), ("paused", pausedHosts));

        return host;
    }

    private static async Task<ContentSourceAsset?> ClaimAsync(EngineHost host)
    {
        var sources = await host.ScalarAsync<Guid[]>("SELECT array_agg(id) FROM scfd.content_sources");

        return await host.Services.GetRequiredService<IContentSourceAssetRepository>().ClaimAsync([], sources, CancellationToken.None);
    }

    /// <summary>Counts the queue's rows read so far, once the host's server processes have ended and reported.</summary>
    private static async Task<long> ReadsAsync(EngineHost host)
    {
        await host.Services.DisposeAsync();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (await host.ScalarAsync<long>("SELECT count(*) FROM pg_stat_activity WHERE datname=current_database() AND pid<>pg_backend_pid()") > 0)
            await Task.Delay(20, deadline.Token);

        return await host.ScalarAsync<long>(QueueReads);
    }
}
