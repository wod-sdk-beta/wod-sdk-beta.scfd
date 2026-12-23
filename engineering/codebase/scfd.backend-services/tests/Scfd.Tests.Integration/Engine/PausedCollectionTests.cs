using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Foundation.Paging.Models;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Domain.Search.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Search.Queries;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Search;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Search;

namespace Scfd.Tests.Integration.Engine;

/// <summary>A paused pipeline collects nothing; what it stored is still searched and delivered.</summary>
public sealed class PausedCollectionTests
{
    [Fact]
    public async Task Posts_ShouldStaySearchableAndDeliverable_WhenTheirPipelineIsPaused()
    {
        await using var host = await EngineHost.StartAsync(services => services.AddScfdPostSearch());
        host.Fetcher.Set("https://mstar.uz/sitemap.xml", "<urlset><url><loc>https://mstar.uz/events/1</loc></url></urlset>", "application/xml");
        host.Fetcher.Set("https://mstar.uz/events/1", """
            <html lang="en"><script type="application/ld+json">{"@type":"Event","@id":"#event",
            "name":"The stored exhibition","description":"An exhibition kept while collection is paused.",
            "startDate":"2026-11-01T19:00:00+05:00"}</script></html>
            """);
        var registration = await host.RegisterAsync(
            schedules: [new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(6) }]);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var delivery = scope.ServiceProvider.GetRequiredService<IDeliveryBroker>();
        var search = scope.ServiceProvider.GetRequiredService<IPostSearchService>();
        EngineHost.Data(await runs.StartAsync(registration.PipelineId));
        await host.DrainAsync();
        var post = await host.ScalarAsync<Guid>("SELECT id FROM scfd.posts");

        EngineHost.Data(await runs.SetPausedAsync(registration.PipelineId, true));
        host.Clock.Advance(TimeSpan.FromDays(1));
        (await scope.ServiceProvider.GetRequiredService<ScfdEngine>().QueueDueAsync()).Should().Be(0, "a paused pipeline is not due");

        var found = EngineHost.Data(await search.StartSearchAsync(new PostSearchStartQuery
        {
            SearchText = "exhibition", ModeType = PostSearchModeType.Text, Pagination = new IndexedPaginationModel { PageIndex = 0, PageSize = 10 },
            ShouldIncludeAnswer = false, ContentSourceFilter = new PostSearchSourceFilter(), HasRepeatedDateFields = false,
        }, tenantId: null, CancellationToken.None));
        var late = EngineHost.Data(await delivery.SubscribeAsync(new()
        {
            TenantId = registration.TenantId, PipelineId = registration.PipelineId, Schema = "wod.event.v1",
            BackfillModeType = BackfillModeType.Live, Context = new Dictionary<string, string> { ["reader"] = "late" },
        }));

        found.Hits.Should().ContainSingle().Which.PostId.Should().Be(post);
        foreach (var subscription in new[] { registration.SubscriptionId, late.Id })
        {
            var page = await delivery.PullUntilAsync(subscription, ready => ready.Data.Count > 0, cursor: null, limit: 10);
            page.Data.Should().ContainSingle().Which.PostId.Should().Be(post);
        }
    }
}
