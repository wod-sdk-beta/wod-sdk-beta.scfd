using WoD.Sdk.Beta.Be.ScfdAdapters.BirBir;
using WoD.Sdk.Beta.Be.ScfdAdapters.Etagi;
using WoD.Sdk.Beta.Be.ScfdAdapters.Hata;
using WoD.Sdk.Beta.Be.ScfdAdapters.Immo;
using WoD.Sdk.Beta.Be.ScfdAdapters.Joymee;
using WoD.Sdk.Beta.Be.ScfdAdapters.Olx;
using WoD.Sdk.Beta.Be.ScfdAdapters.Realt24;
using WoD.Sdk.Beta.Be.ScfdAdapters.Realting;
using WoD.Sdk.Beta.Be.ScfdAdapters.SalomUy;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

/// <summary>The reviewed marketplace profiles setup can apply.</summary>
public static class MarketplaceProfiles
{
    /// <summary>Haven's Tashkent residential rent (<c>rent-res</c>): long-term and daily rent.</summary>
    /// <remarks>Category slugs as OLX's own category tree names them (read 2026-11-14).</remarks>
    public static MarketplaceProfile Haven { get; } = new()
    {
        Key = "haven",
        TenantSlug = "haven",
        TenantName = "Haven listings",
        Consumer = "haven-supply",
        Catalog = "haven-rent-res",
        Searches =
        [
            new("apartments-rent", "OLX · Tashkent apartments, long-term rent · Haven",
                OlxSourceAdapter.ApartmentRentCatalog, MarketplaceSite.Olx) { TargetKey = OlxPipelinePlan.ApartmentsRent },
            new("houses-rent", "OLX · Tashkent houses, long-term rent · Haven",
                OlxSourceAdapter.HouseRentCatalog, MarketplaceSite.Olx) { TargetKey = OlxPipelinePlan.HousesRent },
            new("daily-rent", "OLX · Tashkent daily rent · Haven",
                OlxSourceAdapter.DailyRentCatalog, MarketplaceSite.Olx) { TargetKey = OlxPipelinePlan.DailyRent },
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

    /// <summary>A local listing sample (<c>listings</c>) for a schema analysis of post fields, no AI.</summary>
    /// <remarks>Uybor is left out while its route changes.</remarks>
    public static MarketplaceProfile Listings { get; } = new()
    {
        Key = "listings",
        TenantSlug = "listings",
        TenantName = "Listing sample",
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
                OlxSourceAdapter.ApartmentRentCatalog, MarketplaceSite.Olx) { TargetKey = OlxPipelinePlan.ApartmentsRent },
            new("olx-apartments-sale", "OLX · Tashkent apartments for sale · Listings",
                OlxSourceAdapter.ApartmentSaleCatalog, MarketplaceSite.Olx) { TargetKey = OlxPipelinePlan.ApartmentsSale },
            new("olx-houses-rent", "OLX · Tashkent houses, long-term rent · Listings",
                OlxSourceAdapter.HouseRentCatalog, MarketplaceSite.Olx) { TargetKey = OlxPipelinePlan.HousesRent },
            new("olx-houses-sale", "OLX · Tashkent houses for sale · Listings",
                OlxSourceAdapter.HouseSaleCatalog, MarketplaceSite.Olx) { TargetKey = OlxPipelinePlan.HousesSale },
            new("olx-daily-rent", "OLX · Tashkent daily rent · Listings",
                OlxSourceAdapter.DailyRentCatalog, MarketplaceSite.Olx) { TargetKey = OlxPipelinePlan.DailyRent },
            new("olx-commercial-rent", "OLX · Tashkent commercial rent · Listings",
                OlxSourceAdapter.CommercialRentCatalog, MarketplaceSite.Olx) { TargetKey = OlxPipelinePlan.CommercialRent },
            new("olx-commercial-sale", "OLX · Tashkent commercial sales · Listings",
                OlxSourceAdapter.CommercialSaleCatalog, MarketplaceSite.Olx) { TargetKey = OlxPipelinePlan.CommercialSale },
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
    public static MarketplaceProfile? Find(string key)
    {
        return All.FirstOrDefault(profile => profile.Key == key);
    }
}
