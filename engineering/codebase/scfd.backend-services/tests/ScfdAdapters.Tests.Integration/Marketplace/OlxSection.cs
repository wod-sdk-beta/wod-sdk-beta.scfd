using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using ScfdAdapters.Tests.Integration.Setup;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;
using WoD.Sdk.Beta.Be.ScfdAdapters.Olx;

namespace ScfdAdapters.Tests.Integration.Marketplace;

/// <summary>Haven's OLX apartments section as setup leaves it, on a fresh host over a fake origin.</summary>
internal sealed class OlxSection : IAsyncDisposable
{
    /// <summary>Holds the section's first search page.</summary>
    internal const string Catalog = OlxSourceAdapter.ApartmentRentCatalog;

    /// <summary>Holds the section's second search page.</summary>
    internal const string SecondPage = Catalog + "&page=2";

    /// <summary>Holds the interval of the preview stage, which lists the ads.</summary>
    internal static readonly TimeSpan PreviewEvery = TimeSpan.FromMinutes(10);

    private static readonly TimeSpan FollowUpEvery = TimeSpan.FromMinutes(1);

    private OlxSection(SetupHost host, FakeOrigin origin, MarketplaceSearchRegistration search)
    {
        Host = host;
        Origin = origin;
        PipelineId = search.PipelineId;
        SubscriptionId = search.SubscriptionId;
    }

    /// <summary>Gets the host.</summary>
    internal SetupHost Host { get; }

    /// <summary>Gets the origin the host fetches from.</summary>
    internal FakeOrigin Origin { get; }

    /// <summary>Gets the section's pipeline, its schedules off.</summary>
    internal Guid PipelineId { get; }

    /// <summary>Gets Haven's subscription to the section.</summary>
    internal Guid SubscriptionId { get; }

    /// <summary>Boots a host with the listing sources and applies Haven's profile.</summary>
    internal static async Task<OlxSection> StartAsync()
    {
        var clock = SetupHost.NewClock();
        var origin = new FakeOrigin(clock);
        var host = await SetupHost.StartAsync(await SetupHost.NewDatabaseAsync(), clock, services =>
        {
            services.AddScfdListingContentSources();
            services.AddSingleton<IPageFetcher>(origin);
        });
        var setup = await host.ValueAsync<MarketplaceProvisioner, MarketplaceSetup>(
            provisioner => provisioner.EnsureAsync(MarketplaceProfiles.Haven));

        return new(host, origin, setup.Searches.Single(search => search.Url == Catalog));
    }

    /// <summary>Turns the preview and follow-up schedules on and runs the preview that is then due.</summary>
    internal async Task RunPreviewAsync()
    {
        await Host.EnableStageAsync(PipelineId, WorkType.PostPreviewCapture, PreviewEvery);
        await Host.EnableStageAsync(PipelineId, WorkType.PostFollowUpCapture, FollowUpEvery);
        (await Host.TickAsync()).Should().Be(1, "the preview is due and the follow-up has nothing to read");
        await Host.DrainAsync();
    }

    /// <summary>Moves to the follow-up's next slot and queues it, without working it.</summary>
    internal async Task QueueFollowUpAsync()
    {
        Host.Clock.Advance(FollowUpEvery);
        (await Host.TickAsync()).Should().Be(1, "the listed ads are due");
    }

    /// <summary>Builds the link of an ad.</summary>
    /// <param name="id">The ad's OLX id.</param>
    internal static string AdUrl(string id) => AdUrl(id, "flat");

    /// <summary>Builds the link of an ad under a title; the id alone is the ad's identity.</summary>
    /// <param name="id">The ad's OLX id.</param>
    /// <param name="slug">The title part of the link.</param>
    internal static string AdUrl(string id, string slug) => $"https://www.olx.uz/d/obyavlenie/{slug}-ID{id}.html";

    /// <summary>Builds a search page that lists ads and is the last one.</summary>
    /// <param name="adUrls">The ads' links.</param>
    internal static string Grid(params string[] adUrls) =>
        "<div data-testid='listing-grid'>" + string.Concat(adUrls.Select(url => $"<a href='{url}'>Flat</a>")) + "</div>";

    /// <summary>Builds a search page that lists ads and links a second page.</summary>
    /// <param name="adUrls">The ads' links.</param>
    internal static string GridWithNextPage(params string[] adUrls) =>
        Grid(adUrls) + "<a data-testid='pagination-forward' href='?page=2'>Next</a>";

    /// <summary>Builds an ad page at the usual price and district.</summary>
    /// <param name="id">The ad's OLX id.</param>
    internal static string Ad(string id) => Ad(id, "700 USD", "Chilanzar");

    /// <summary>Builds an ad page with a title, a price, a photo and the address OLX embeds.</summary>
    /// <param name="id">The ad's OLX id.</param>
    /// <param name="price">The price as the page shows it.</param>
    /// <param name="district">The district the flat is in.</param>
    internal static string Ad(string id, string price, string district)
    {
        var location = new { cityName = "Tashkent", pathName = "Tashkent, " + district };

        return $"<div data-testid='offer_title'><h4>Flat {id}</h4></div><div data-testid='ad_description'><div>Two rooms in {district}</div></div>"
            + "<nav data-testid='breadcrumbs'><a href='/nedvizhimost/kvartiry/arenda-dolgosrochnaya/'>Rent</a></nav>"
            + $"<img data-testid='swiper-image' src='https://frankfurt.apollo.olxcdn.com/v1/files/{id}/image'>"
            + $"<div data-testid='ad-price-container'><h3>{price}</h3></div><script>window.__PRERENDERED_STATE__="
            + JsonSerializer.Serialize(new { ad = new { ad = new { url = AdUrl(id), location } } }) + ";</script>";
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync() => Host.DisposeAsync();
}
