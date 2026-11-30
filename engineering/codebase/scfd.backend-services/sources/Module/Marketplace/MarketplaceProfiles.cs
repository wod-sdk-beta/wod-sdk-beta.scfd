using WoW.Two.Sdk.Beta.Be.ScfdAdapters.BirBir;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Etagi;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Hata;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Immo;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Joymee;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Olx;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Realt24;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Realting;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.SalomUy;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Marketplace;

/// <summary>The reviewed marketplace profiles setup can apply.</summary>
public static class MarketplaceProfiles
{
    /// <summary>Haven's Tashkent residential rent (<c>rent-res</c>): long-term apartments and houses, and daily rent.</summary>
    /// <remarks>Category slugs as OLX's own category tree names them (read 2026-11-14). Haven v1.0 read every Tashkent
    /// apartment and ListingShelf the same category; rent-only categories leave sales out before classification.</remarks>
    public static MarketplaceProfile Haven { get; } = new()
    {
        Key = "haven",
        TenantSlug = "haven",
        TenantName = "Haven listings",
        ContainerRef = "haven-listings",
        Consumer = "haven-supply",
        Catalog = "haven-rent-res",
        Searches =
        [
            new("apartments-rent", "OLX · Tashkent apartments, long-term rent · Haven",
                OlxSourceAdapter.ApartmentRentCatalog, MarketplaceSite.Olx),
            new("houses-rent", "OLX · Tashkent houses, long-term rent · Haven",
                OlxSourceAdapter.HouseRentCatalog, MarketplaceSite.Olx),
            new("daily-rent", "OLX · Tashkent daily rent · Haven",
                OlxSourceAdapter.DailyRentCatalog, MarketplaceSite.Olx),
            new("joymee-apartments-rent", "Joymee · Tashkent apartments, long-term rent · Haven",
                JoymeeSourceAdapter.RentCatalog, MarketplaceSite.Joymee),
            new("birbir-apartments-rent", "BirBir · Tashkent apartment imports · Haven",
                BirBirSourceAdapter.RentalCatalog, MarketplaceSite.BirBir),
            new("birbir-collection", "BirBir · Tashkent apartment rentals · Haven",
                BirBirSourceAdapter.RentalCatalog, MarketplaceSite.BirBirCollection),
            new("domtut-apartments-rent", "Domtut · Tashkent rental imports · Haven",
                "https://domtut.uz/filter/search?format=rent", MarketplaceSite.Domtut),
        ],
    };

    /// <summary>A local listing sample (<c>listings</c>) for a schema analysis of the posts' own fields: every catalog of OLX,
    /// Joymee, HATA, Realting, Realt24, SalomUy, Etagi and Immo, rent and sale where the site has both, with no AI.</summary>
    /// <remarks>Uybor is left out while its route changes. Registration caps a run's pages at 100, and a capture run counts
    /// every ad it reads as a page, so a capture run never reaches 500 ads. The sample is collected in two stages per search:
    /// a Post Preview Capture run (catalog pages only, bounded by <c>MaxRequests</c>; 80 pages hold at least 500 ads on every catalog,
    /// Joymee's eight a page included), then a Post FollowUp Capture run that reads <c>MaxItems</c> (500, the Post FollowUp Capture batch cap) pending
    /// ads. Immo's apartment catalog yields its ads on the catalog pages, so its Post Preview Capture run saves them directly. Etagi's
    /// rent catalog holds 74 ads, so its sale search carries the source. Budgets allow a 500-ad run at a five-second pace
    /// on a host two searches share.</remarks>
    public static MarketplaceProfile Listings { get; } = new()
    {
        Key = "listings",
        TenantSlug = "listings",
        TenantName = "Listing sample",
        ContainerRef = "listings-sample",
        Consumer = "listings-schema",
        Catalog = "listings-sample",
        Limits = new()
        {
            MaxPages = 100, MaxItems = 500, MaxRequests = 80, MaxBytes = 1_500_000_000, MaxDuration = TimeSpan.FromHours(4),
            MaxProbes = 100,
        },
        Searches =
        [
            new("olx-apartments-rent", "OLX · Tashkent apartments, long-term rent · Listings",
                OlxSourceAdapter.ApartmentRentCatalog, MarketplaceSite.Olx),
            new("olx-apartments-sale", "OLX · Tashkent apartments for sale · Listings",
                OlxSourceAdapter.ApartmentSaleCatalog, MarketplaceSite.Olx),
            new("olx-houses-rent", "OLX · Tashkent houses, long-term rent · Listings",
                OlxSourceAdapter.HouseRentCatalog, MarketplaceSite.Olx),
            new("olx-houses-sale", "OLX · Tashkent houses for sale · Listings",
                OlxSourceAdapter.HouseSaleCatalog, MarketplaceSite.Olx),
            new("olx-daily-rent", "OLX · Tashkent daily rent · Listings",
                OlxSourceAdapter.DailyRentCatalog, MarketplaceSite.Olx),
            new("olx-commercial-rent", "OLX · Tashkent commercial rent · Listings",
                OlxSourceAdapter.CommercialRentCatalog, MarketplaceSite.Olx),
            new("olx-commercial-sale", "OLX · Tashkent commercial sales · Listings",
                OlxSourceAdapter.CommercialSaleCatalog, MarketplaceSite.Olx),
            new("joymee-apartments-rent", "Joymee · Tashkent apartments, long-term rent · Listings",
                JoymeeSourceAdapter.RentCatalog, MarketplaceSite.Joymee),
            new("hata-apartments-rent", "HATA · Tashkent apartments, long-term rent · Listings",
                HataSourceAdapter.RentCatalog, MarketplaceSite.Hata),
            new("realting-property-sale", "Realting · Tashkent property for sale · Listings",
                RealtingSourceAdapter.SaleCatalog, MarketplaceSite.Realting),
            new("realting-property-rent", "Realting · Tashkent long-term rentals · Listings",
                RealtingSourceAdapter.RentCatalog, MarketplaceSite.Realting),
            new("realt24-apartments-rent", "Realt24 · Tashkent apartments for rent · Listings",
                Realt24SourceAdapter.RentCatalog, MarketplaceSite.Realt24),
            new("realt24-apartments-sale", "Realt24 · Tashkent apartments for sale · Listings",
                Realt24SourceAdapter.SaleCatalog, MarketplaceSite.Realt24),
            new("salomuy-apartments-sale", "SalomUy · Tashkent resale apartments · Listings",
                SalomUySourceAdapter.SaleCatalog, MarketplaceSite.SalomUy),
            new("etagi-apartments-sale", "Etagi · Tashkent apartments for sale · Listings",
                EtagiSourceAdapter.SaleCatalog, MarketplaceSite.Etagi),
            new("etagi-apartments-rent", "Etagi · Tashkent apartments for rent · Listings",
                EtagiSourceAdapter.RentCatalog, MarketplaceSite.Etagi),
            new("immo-apartments-sale", "Immo · Tashkent apartments for sale · Listings",
                ImmoSourceAdapter.ApartmentCatalog, MarketplaceSite.Immo),
            new("immo-complexes", "Immo · Tashkent new-build complexes · Listings",
                ImmoSourceAdapter.ComplexCatalog, MarketplaceSite.Immo),
        ],
    };

    /// <summary>Gets every profile, in key order.</summary>
    public static IReadOnlyList<MarketplaceProfile> All { get; } = [Haven, Listings];

    /// <summary>Finds a profile by its key, or null.</summary>
    /// <param name="key">The profile's key.</param>
    /// <returns>The profile, or null when none has that key.</returns>
    public static MarketplaceProfile? Find(string key) => All.FirstOrDefault(profile => profile.Key == key);
}
