using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Naming;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Olx;

/// <summary>Declares the OLX searches SCFD collects, with their limits and cadence.</summary>
public static class OlxPipelinePlan
{
    /// <summary>Holds the target key of Tashkent's long-term apartment rentals.</summary>
    public const string ApartmentsRent = "apartments_rent";

    /// <summary>Holds the target key of Tashkent's long-term house rentals.</summary>
    public const string HousesRent = "houses_rent";

    /// <summary>Holds the target key of Tashkent's daily rentals.</summary>
    public const string DailyRent = "daily_rent";

    /// <summary>Holds the target key of Tashkent's apartments for sale.</summary>
    public const string ApartmentsSale = "apartments_sale";

    /// <summary>Holds the target key of Tashkent's houses for sale.</summary>
    public const string HousesSale = "houses_sale";

    /// <summary>Holds the target key of Tashkent's commercial rentals.</summary>
    public const string CommercialRent = "commercial_rent";

    /// <summary>Holds the target key of Tashkent's commercial premises for sale.</summary>
    public const string CommercialSale = "commercial_sale";

    /// <summary>Gets the plan.</summary>
    public static PipelinePlanDeclaration Declaration { get; } = new()
    {
        ContentSourceKey = new ContentSourceKey(OlxConstants.SourceKey),
        Targets =
        [
            Target(ApartmentsRent, "OLX · Tashkent apartments, long-term rent",
                OlxExternalCategoryType.RealEstateApartmentsLongTermRent, OlxSourceAdapter.ApartmentRentCatalog),
            Target(HousesRent, "OLX · Tashkent houses, long-term rent",
                OlxExternalCategoryType.RealEstateHousesLongTermRent, OlxSourceAdapter.HouseRentCatalog),
            Target(DailyRent, "OLX · Tashkent daily rent",
                OlxExternalCategoryType.RealEstateDailyRent, OlxSourceAdapter.DailyRentCatalog),
            Target(ApartmentsSale, "OLX · Tashkent apartments for sale",
                OlxExternalCategoryType.RealEstateApartmentsSale, OlxSourceAdapter.ApartmentSaleCatalog),
            Target(HousesSale, "OLX · Tashkent houses for sale",
                OlxExternalCategoryType.RealEstateHousesSale, OlxSourceAdapter.HouseSaleCatalog),
            Target(CommercialRent, "OLX · Tashkent commercial rent",
                OlxExternalCategoryType.RealEstateCommercialPremisesRent, OlxSourceAdapter.CommercialRentCatalog),
            Target(CommercialSale, "OLX · Tashkent commercial sales",
                OlxExternalCategoryType.RealEstateCommercialPremisesSale, OlxSourceAdapter.CommercialSaleCatalog),
        ],
    };

    private static PipelineTargetSpec Target(
        string key,
        string name,
        OlxExternalCategoryType category,
        string url)
    {
        return new()
        {
            Key = key,
            Name = name,
            Selection = new() { ExternalCategoryKey = EnumSnakeCaseNames<OlxExternalCategoryType>.Names[category], Region = "tashkent" },
            Url = url,
            Limits = new()
            {
                MaxPages = 50, MaxItems = 60, MaxRequests = 70, MaxBytes = 160_000_000, MaxDuration = TimeSpan.FromMinutes(20), MaxProbes = 100,
            },
            Operations =
            [
                new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(2) },
                new() { Type = WorkType.Check, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(24) },
            ],
        };
    }
}
