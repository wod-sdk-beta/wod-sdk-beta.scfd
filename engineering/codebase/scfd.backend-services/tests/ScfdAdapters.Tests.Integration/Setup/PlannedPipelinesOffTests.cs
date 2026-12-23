using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;
using WoD.Sdk.Beta.Be.ScfdAdapters.Olx;

namespace ScfdAdapters.Tests.Integration.Setup;

/// <summary>The startup sync stores a planned source's sections; none is collected until an operator turns it on.</summary>
[Collection(ContentSourceDeliveryCollection.Name)]
public sealed class PlannedPipelinesOffTests
{
    [Fact]
    public async Task Engine_ShouldQueueAndFetchNothing_UntilAnOperatorTurnsASyncedSectionOn()
    {
        var clock = SetupHost.NewClock();
        var origin = new FakeOrigin(clock);
        await using var host = await SetupHost.StartAsync(await SetupHost.NewDatabaseAsync(), clock, services =>
        {
            services.AddScfdListingContentSources().AddOcharoEventContentSources();
            services.AddSingleton<IPageFetcher>(origin);
        });
        int planned = OlxPipelinePlan.Declaration.Targets.Count + AfishaPipelinePlan.Declaration.Targets.Count;

        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.pipelines WHERE status = 'active'")).Should().Be(planned);
        (await host.ScalarAsync<long>("SELECT count(DISTINCT pipeline_id) FROM scfd.schedules")).Should().Be(planned);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.schedules WHERE is_enabled")).Should().Be(0);
        clock.Advance(TimeSpan.FromDays(3));

        (await host.TickAsync()).Should().Be(0, "every schedule is off");
        (await host.WorkAsync()).Should().BeFalse("nothing was queued");
        origin.Requests.Should().BeEmpty();
        (await host.ScalarAsync<long>("SELECT (SELECT count(*) FROM scfd.runs) + (SELECT count(*) FROM scfd.work_item)")).Should().Be(0);

        var section = await host.ScalarAsync<Guid>("SELECT id FROM scfd.pipelines WHERE target_key = 'apartments_rent'");
        await host.EnableStageAsync(section, WorkType.PostPreviewCapture, TimeSpan.FromMinutes(10));

        (await host.TickAsync()).Should().Be(1, "the one section an operator turned on is due");
    }
}
