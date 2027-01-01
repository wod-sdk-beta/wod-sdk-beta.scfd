using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using ScfdAdapters.Tests.Integration.Setup;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;
using WoD.Sdk.Beta.Be.ScfdAdapters.Olx;

namespace ScfdAdapters.Tests.Integration.Marketplace;

/// <summary>Represents one of Haven's OLX sections, on a fresh host over a fake origin.</summary>
internal sealed class OlxSection : CollectedSection
{
    /// <summary>Holds the first search page of the apartments section.</summary>
    internal const string Catalog = OlxSourceAdapter.ApartmentRentCatalog;

    /// <summary>Holds the second search page of the apartments section.</summary>
    internal const string SecondPage = Catalog + "?page=2";

    private readonly MarketplaceSetup _setup;

    private OlxSection(
        SetupHost host,
        FakeOrigin origin,
        MarketplaceSetup setup,
        MarketplaceSearchRegistration search)
        : base(host, origin, search.PipelineId, search.SubscriptionId)
    {
        _setup = setup;
        Listing = search.Url;
    }

    /// <inheritdoc />
    internal override string Listing { get; }

    /// <inheritdoc />
    internal override CollectedSection Neighbour => new OlxSection(Host, Origin, _setup, Search(_setup, OlxSourceAdapter.HouseRentCatalog));

    /// <summary>Boots a host with the listing sources and returns the apartments section of Haven's setup.</summary>
    internal static async Task<OlxSection> StartAsync()
    {
        var clock = SetupHost.NewClock();
        var origin = new FakeOrigin(clock);
        var host = await SetupHost.StartAsync(clock, services =>
        {
            services.AddScfdListingContentSources();
            services.AddSingleton<IPageFetcher>(origin);
        });
        var setup = await host.ValueAsync<MarketplaceProvisioner, MarketplaceSetup>(
            provisioner => provisioner.EnsureAsync(MarketplaceProfiles.Haven));

        return new(host, origin, setup, Search(setup, Catalog));
    }

    /// <inheritdoc />
    internal override string ServeItem()
    {
        string id = Listing == Catalog ? "Aa001" : "Bb002";
        Origin.Serve(Listing, Grid(AdUrl(id)));
        Origin.Serve(AdUrl(id), Ad(id));

        return AdUrl(id);
    }

    /// <summary>Builds the link of an ad.</summary>
    /// <param name="id">The ad's OLX id.</param>
    internal static string AdUrl(string id)
    {
        return AdUrl(id, "flat");
    }

    /// <summary>Builds the link of an ad under a title; the id alone is the ad's identity.</summary>
    /// <param name="id">The ad's OLX id.</param>
    /// <param name="slug">The title part of the link.</param>
    internal static string AdUrl(string id, string slug)
    {
        return $"https://www.olx.uz/d/obyavlenie/{slug}-ID{id}.html";
    }

    /// <summary>Builds a search page that lists ads and is the last one.</summary>
    /// <param name="adUrls">The ads' links.</param>
    internal static string Grid(params string[] adUrls)
    {
        return "<div data-testid='listing-grid'>" + string.Concat(adUrls.Select(url => $"<a href='{url}'>Flat</a>")) + "</div>";
    }

    /// <summary>Builds a search page that lists ads and links a second page.</summary>
    /// <param name="adUrls">The ads' links.</param>
    internal static string GridWithNextPage(params string[] adUrls)
    {
        return Grid(adUrls) + "<a data-testid='pagination-forward' href='?page=2'>Next</a>";
    }

    /// <summary>Builds an ad page at the usual price and district.</summary>
    /// <param name="id">The ad's OLX id.</param>
    internal static string Ad(string id)
    {
        return Ad(id, "700 USD", "Chilanzar");
    }

    /// <summary>Builds an ad page with a title, a price, a photo and the address OLX embeds.</summary>
    /// <param name="id">The ad's OLX id.</param>
    /// <param name="price">The price as the page shows it.</param>
    /// <param name="district">The district the flat is in.</param>
    internal static string Ad(
        string id,
        string price,
        string district)
    {
        var location = new { cityName = "Tashkent", pathName = "Tashkent, " + district };

        return $"<div data-testid='offer_title'><h4>Flat {id}</h4></div><div data-testid='ad_description'><div>Two rooms in {district}</div></div>"
            + "<nav data-testid='breadcrumbs'><a href='/nedvizhimost/kvartiry/arenda-dolgosrochnaya/'>Rent</a></nav>"
            + $"<img data-testid='swiper-image' src='https://frankfurt.apollo.olxcdn.com/v1/files/{id}/image'>"
            + $"<div data-testid='ad-price-container'><h3>{price}</h3></div><script>window.__PRERENDERED_STATE__="
            + JsonSerializer.Serialize(new { ad = new { ad = new { url = AdUrl(id), location } } }) + ";</script>";
    }

    private static MarketplaceSearchRegistration Search(MarketplaceSetup setup, string url)
    {
        return setup.Searches.Single(search => search.Url == url);
    }
}
