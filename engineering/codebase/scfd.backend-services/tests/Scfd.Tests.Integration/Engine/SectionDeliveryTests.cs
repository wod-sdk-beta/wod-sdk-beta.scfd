using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Runs;

namespace Scfd.Tests.Integration.Engine;

/// <summary>Each section's channel receives what its own catalog lists, whatever another section also lists.</summary>
public sealed class SectionDeliveryTests
{
    private const string Music = "https://mstar.uz/music.xml";
    private const string Art = "https://mstar.uz/art.xml";
    private const string Elsewhere = "https://other.example/sitemap.xml";

    [Fact]
    public async Task Channels_ShouldReceiveOnlyTheirOwnCatalogsPosts_WhenCatalogsOverlapAndAreReadAgain()
    {
        await using var host = await EngineHost.StartAsync();
        Catalog(host, Music, "https://mstar.uz/events/concert", "https://mstar.uz/events/fair");
        Catalog(host, Art, "https://mstar.uz/events/gallery", "https://mstar.uz/events/fair");
        Catalog(host, Elsewhere, "https://other.example/events/match");
        var music = await host.RegisterAsync(pipelineScope: new() { Url = Music });
        var art = await host.RegisterAsync(pipelineScope: new() { Url = Art });
        var other = await host.RegisterAsync("other.example");
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();

        foreach (var pipeline in new[] { music, art, other, music, art, other })
        {
            EngineHost.Data(await runs.StartAsync(pipeline.PipelineId));
            await host.DrainAsync();
        }

        var delivery = scope.ServiceProvider.GetRequiredService<IDeliveryBroker>();
        (await TitlesAsync(delivery, music.SubscriptionId, 2)).Should().BeEquivalentTo("concert", "fair");
        (await TitlesAsync(delivery, art.SubscriptionId, 2)).Should().BeEquivalentTo("gallery", "fair");
        (await TitlesAsync(delivery, other.SubscriptionId, 1)).Should().BeEquivalentTo("match");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subscription_event")).Should().Be(5, "a second read adds no event");
    }

    private static void Catalog(
        EngineHost host,
        string catalog,
        params string[] events)
    {
        host.Fetcher.Set(catalog, "<urlset>" + string.Concat(events.Select(url => $"<url><loc>{url}</loc></url>")) + "</urlset>", "application/xml");
        foreach (string url in events)
            host.Fetcher.Set(url, $$"""
                <html lang="en"><script type="application/ld+json">{"@type":"Event","@id":"#event","name":"{{url.Split('/')[^1]}}",
                "description":"An event.","startDate":"2026-11-01T19:00:00+05:00"}</script></html>
                """);
    }

    private static async Task<string[]> TitlesAsync(
        IDeliveryBroker delivery,
        Guid subscriptionId,
        int count)
    {
        var page = await delivery.PullUntilAsync(subscriptionId, ready => ready.Data.Count >= count, cursor: null, limit: 10);

        return [.. page.Data.Select(item => item.Data!.Value.GetProperty("title").GetString()!)];
    }
}
