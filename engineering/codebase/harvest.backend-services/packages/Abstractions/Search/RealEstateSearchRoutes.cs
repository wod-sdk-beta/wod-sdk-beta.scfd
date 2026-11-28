using WoW.Two.Sdk.Beta.Be.Harvest.Domain.Search.Enums;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Search;

/// <summary>Holds the routes exposed by the real-estate API.</summary>
public static class RealEstateSearchRoutes
{
    /// <summary>Searches apartments.</summary>
    public const string Apartment = "api/apartments/search";

    /// <summary>Searches houses.</summary>
    public const string House = "api/houses/search";

    /// <summary>Searches rooms.</summary>
    public const string Room = "api/rooms/search";

    /// <summary>Searches townhouses.</summary>
    public const string Townhouse = "api/townhouses/search";

    /// <summary>Searches cottages.</summary>
    public const string Cottage = "api/cottages/search";

    /// <summary>Searches villas.</summary>
    public const string Villa = "api/villas/search";

    /// <summary>Searches land.</summary>
    public const string Land = "api/land/search";

    /// <summary>Searches commercial.</summary>
    public const string Commercial = "api/commercial/search";

    /// <summary>Searches offices.</summary>
    public const string Office = "api/offices/search";

    /// <summary>Searches retail.</summary>
    public const string Retail = "api/retail/search";

    /// <summary>Searches warehouses.</summary>
    public const string Warehouse = "api/warehouses/search";

    /// <summary>Searches industrial.</summary>
    public const string Industrial = "api/industrial/search";

    /// <summary>Searches food service.</summary>
    public const string FoodService = "api/food-service/search";

    /// <summary>Searches parking.</summary>
    public const string Parking = "api/parking/search";

    /// <summary>Searches basements.</summary>
    public const string Basement = "api/basements/search";

    /// <summary>Searches bed spaces.</summary>
    public const string BedSpace = "api/bed-spaces/search";

    /// <summary>Indexes one batch of eligible listing documents.</summary>
    public const string Index = "api/listings/index";

    /// <summary>Gets the route for an evidenced listing type.</summary>
    public static string ForType(RealEstateListingType type) => type switch
    {
        RealEstateListingType.Apartment => Apartment,
        RealEstateListingType.House => House,
        RealEstateListingType.Room => Room,
        RealEstateListingType.Townhouse => Townhouse,
        RealEstateListingType.Cottage => Cottage,
        RealEstateListingType.Villa => Villa,
        RealEstateListingType.Land => Land,
        RealEstateListingType.Commercial => Commercial,
        RealEstateListingType.Office => Office,
        RealEstateListingType.Retail => Retail,
        RealEstateListingType.Warehouse => Warehouse,
        RealEstateListingType.Industrial => Industrial,
        RealEstateListingType.FoodService => FoodService,
        RealEstateListingType.Parking => Parking,
        RealEstateListingType.Basement => Basement,
        RealEstateListingType.BedSpace => BedSpace,
        _ => throw new ArgumentOutOfRangeException(nameof(type)),
    };
}
