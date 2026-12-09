using System.Text.Json.Serialization;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Tagging;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.PostExtraction;

/// <summary>Represents the extracted facts of a listing.</summary>
/// <remarks>
/// - nullable choices use <c>null</c> when unstated. Where available, <c>unsure</c> marks an unclear claim.
/// - the price, rental-term claims and landmarks carry quoted evidence
/// - a rental term is <c>absent</c> for a stated absence and <c>unknown</c> for silence
/// </remarks>
/// <param name="Title">A short title in the post's own words.</param>
/// <param name="CategoryPath">The source's own category path.</param>
/// <param name="PropertyType">What kind of property the listing offers, or <c>null</c> for a post that is no offer.</param>
/// <param name="InvalidReasonType">Why the post is no usable offer, or <c>null</c> when it is one.</param>
/// <param name="OfferType">What the listing offers.</param>
/// <param name="Price">The asking price, or <c>null</c> when the post states no amount.</param>
/// <param name="Item">The offered thing: the building and the unit.</param>
/// <param name="FurnishedType">Whether the unit is furnished.</param>
/// <param name="ApartmentAmenities">What the unit has.</param>
/// <param name="NearbyAmenities">What is near the building.</param>
/// <param name="Location">Where the offer is.</param>
/// <param name="Landmarks">Named places the post points to.</param>
/// <param name="Author">Who offers it, by kind only.</param>
/// <param name="NoAgents">Whether the post refuses agents; <c>false</c> when it says nothing.</param>
/// <param name="Relation">The post-to-subject relation.</param>
/// <param name="RentalTerms">The rental terms with their quotes, or <c>null</c> outside a real-estate rent.</param>
/// <param name="AcceptedTenants">The tenants the post welcomes.</param>
/// <param name="ExcludedTenants">The tenants the post refuses.</param>
/// <param name="Urgent">Whether the post calls itself urgent; <c>false</c> when it says nothing.</param>
/// <param name="Flags">The model's own flags and the check's.</param>
internal sealed record ExtractListingAnswer(
    string Title,
    IReadOnlyList<string> CategoryPath,
    ListingType? PropertyType,
    ListingInvalidReasonType? InvalidReasonType,
    ListingOfferType OfferType,
    ListingAsk? Price,
    ListingItem Item,
    ListingFurnishedType FurnishedType,
    IReadOnlyList<ListingApartmentAmenityType> ApartmentAmenities,
    IReadOnlyList<ListingNearbyAmenityType> NearbyAmenities,
    ListingLocation Location,
    IReadOnlyList<ListingLandmark> Landmarks,
    ListingAuthor Author,
    bool NoAgents,
    SubjectRelation Relation,
    ListingRentalTerms? RentalTerms,
    IReadOnlyList<ListingTenantType> AcceptedTenants,
    IReadOnlyList<ListingTenantType> ExcludedTenants,
    bool Urgent,
    IReadOnlyList<PostTagsFlag> Flags)
{
    /// <summary>Gets the offered space's advertised use, level and commercial subtype where supported.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ListingSpace? Space { get; init; }
}

/// <summary>Refers to the kind of property a listing offers.</summary>
internal enum ListingType
{
    Apartment,
    House,
    Room,
    [JsonStringEnumMemberName("bed-space")] BedSpace,
    Commercial,
    Land,
    Basement,
    Unsure,
}

/// <summary>Represents the advertised use and physical level of the space.</summary>
internal sealed record ListingSpace(ListingSpaceUseType? UseType, ListingSpaceLevel? Level, ListingCommercialType? CommercialType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? LevelEvidence = null);

/// <summary>Refers to the use of the offered space as the ad describes it.</summary>
internal enum ListingSpaceUseType { Residential, Commercial, Mixed }

/// <summary>Refers to a described level of the offered space.</summary>
internal enum ListingSpaceLevel
{
    Basement,
    [JsonStringEnumMemberName("semi-basement")] SemiBasement,
}

/// <summary>Refers to the commercial space's advertised subtype.</summary>
internal enum ListingCommercialType
{
    Office,
    Retail,
    Warehouse,
    Industrial,
    [JsonStringEnumMemberName("food-service")] FoodService,
}

/// <summary>Refers to why a post is no usable offer; a usable one has none.</summary>
internal enum ListingInvalidReasonType
{
    [JsonStringEnumMemberName("not-a-property")] NotAProperty,
    [JsonStringEnumMemberName("multi-listing")] MultiListing,
}

/// <summary>Refers to what the listing offers.</summary>
internal enum ListingOfferType
{
    Rent,
    Sale,
    [JsonStringEnumMemberName("rent-or-sale")] RentOrSale,
    Exchange,
    [JsonStringEnumMemberName("rent-to-own")] RentToOwn,
    Unsure,
}

/// <summary>Represents the asking price as written, its period for a rent, whether it is negotiable, and the quote it comes from.</summary>
internal sealed record ListingAsk(decimal Amount, ListingCurrencyType CurrencyType, ListingAskPeriodType? PeriodType, bool Negotiable, string Evidence)
{
    /// <summary>Gets the area basis of an explicitly quoted rate per square metre.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ListingPriceBasisType? BasisType { get; init; }
}

/// <summary>Names a basis for an asking price quoted as a rate.</summary>
internal enum ListingPriceBasisType
{
    [JsonStringEnumMemberName("per-square-meter")] PerSquareMeter,
}

/// <summary>Refers to the currency a price or a payment is written in, as written.</summary>
internal enum ListingCurrencyType { Usd, Uzs, Unsure }

/// <summary>Refers to the period a rent price covers.</summary>
internal enum ListingAskPeriodType { Hour, Night, Day, Week, Month, Year, Unsure }

/// <summary>Represents the offered thing: the building (market, material, year, name) and the unit (rooms, layout, areas, floors,
/// ceiling, bathrooms, renovation).</summary>
internal sealed record ListingItem(
    ListingMarketType? PropertyType,
    ListingBuildingType? BuildingType,
    int? YearBuilt,
    int? Rooms,
    ListingRoomLayoutType? LayoutType,
    ListingAreas AreaM2,
    int? Floor,
    int? Floors,
    decimal? CeilingM,
    ListingBathrooms Bathrooms,
    ListingRenovationLevel? RenovationLevel,
    string? Building);

/// <summary>Represents the unit's areas in square metres.</summary>
internal sealed record ListingAreas(decimal? Total, decimal? Living, decimal? Kitchen);

/// <summary>Represents the unit's bathrooms: how many and how they are arranged.</summary>
internal sealed record ListingBathrooms(int? Count, ListingBathroomType? Type);

/// <summary>Refers to the market a property is on.</summary>
internal enum ListingMarketType
{
    [JsonStringEnumMemberName("new-build")] NewBuild,
    Secondary,
    Unsure,
}

/// <summary>Refers to what a building is made of.</summary>
internal enum ListingBuildingType { Brick, Panel, Monolithic, Block, Wooden, Unsure }

/// <summary>Refers to how a unit's bathrooms are arranged.</summary>
internal enum ListingBathroomType { Separate, Combined, Mixed, Unsure }

/// <summary>Refers to how a unit's rooms are laid out.</summary>
internal enum ListingRoomLayoutType
{
    Separate,
    [JsonStringEnumMemberName("adjacent-separate")] AdjacentSeparate,
    Adjacent,
    Studio,
    [JsonStringEnumMemberName("multi-level")] MultiLevel,
    Penthouse,
    [JsonStringEnumMemberName("small-family")] SmallFamily,
    Unsure,
}

/// <summary>Refers to a unit's renovation level.</summary>
internal enum ListingRenovationLevel
{
    Shell,
    [JsonStringEnumMemberName("rough-finish")] RoughFinish,
    [JsonStringEnumMemberName("needs-renovation")] NeedsRenovation,
    [JsonStringEnumMemberName("with-renovation")] WithRenovation,
    Euro,
    Designer,
    Unsure,
}

/// <summary>Refers to whether a unit comes furnished.</summary>
internal enum ListingFurnishedType { Yes, Partly, No, Unknown, Unsure }

/// <summary>Refers to what a unit has.</summary>
internal enum ListingApartmentAmenityType
{
    Internet,
    Phone,
    Refrigerator,
    Tv,
    [JsonStringEnumMemberName("air-conditioner")] AirConditioner,
    [JsonStringEnumMemberName("cable-tv")] CableTv,
    [JsonStringEnumMemberName("washing-machine")] WashingMachine,
    Kitchen,
    Balcony,
    Dishwasher,
    [JsonStringEnumMemberName("smart-home")] SmartHome,
    [JsonStringEnumMemberName("water-heater")] WaterHeater,
    Oven,
    Microwave,
    Iron,
    [JsonStringEnumMemberName("vacuum-cleaner")] VacuumCleaner,
    Wardrobe,
    [JsonStringEnumMemberName("bed-linen")] BedLinen,
    Elevator,
    [JsonStringEnumMemberName("parking-spot")] ParkingSpot,
    Security,
    Generator,
    Gas,
    [JsonStringEnumMemberName("central-heating")] CentralHeating,
    Unsure,
}

/// <summary>Refers to what is near a building.</summary>
internal enum ListingNearbyAmenityType
{
    Hospital,
    School,
    Playground,
    Kindergarten,
    [JsonStringEnumMemberName("bus-stops")] BusStops,
    Park,
    Entertainment,
    Restaurants,
    Parking,
    Supermarket,
    University,
    Mosque,
    Metro,
    Market,
    Unsure,
}

/// <summary>Represents where the offer is.</summary>
internal sealed record ListingLocation(string? District, string? City, string? Address);

/// <summary>Represents one named place the post points to: its type, its name as written and the quote it comes from.</summary>
internal sealed record ListingLandmark(ListingLandmarkType Type, string Name, string Evidence);

/// <summary>Refers to a kind of place, a subset of the usual housing landmark types plus <c>street</c>.</summary>
internal enum ListingLandmarkType
{
    [JsonStringEnumMemberName("residential-complex")] ResidentialComplex,
    Massiv,
    Street,
    [JsonStringEnumMemberName("metro-station")] MetroStation,
    Bazaar,
    Supermarket,
    [JsonStringEnumMemberName("shopping-mall")] ShoppingMall,
    School,
    Kindergarten,
    University,
    Hospital,
    Park,
    Mosque,
    Intersection,
    Other,
    Unsure,
}

/// <summary>Represents the kind of party offering the listing.</summary>
internal sealed record ListingAuthor(ListingAuthorType Type);

/// <summary>Refers to who offers the listing.</summary>
internal enum ListingAuthorType
{
    Owner,
    Agent,
    Agency,
    Developer,
    [JsonStringEnumMemberName("management-company")] ManagementCompany,
    Unknown,
    Unsure,
}

/// <summary>Refers to a kind of tenant a post welcomes or refuses.</summary>
internal enum ListingTenantType
{
    Family,
    Expats,
    Girls,
    Boys,
    Women,
    Men,
    Students,
    Singles,
    Workers,
    Military,
    Responsible,
    Children,
    Animals,
    Smoking,
    Drinking,
    Unsure,
}

/// <summary>Refers to the unit of a stay or a prepaid period.</summary>
internal enum ListingDurationUnitType { Hour, Night, Day, Week, Month, Year, Unsure }

/// <summary>Refers to how utilities are billed.</summary>
internal enum ListingUtilitiesBillingType { Included, Separate, Partial, Unsure }

/// <summary>Represents a duration such as a minimum stay.</summary>
internal sealed record ListingDuration(decimal Count, ListingDurationUnitType UnitType);

/// <summary>Represents a deposit: an amount in a currency, or a multiple of the rent.</summary>
internal sealed record ListingDeposit(decimal? Amount, ListingCurrencyType? CurrencyType, decimal? RentMultiple);

/// <summary>Represents advance rent: an amount, a multiple of the rent, or a duration.</summary>
internal sealed record ListingAdvance(decimal? Amount, ListingCurrencyType? CurrencyType, decimal? RentMultiple, ListingDuration? Duration);

/// <summary>Represents how utilities are billed.</summary>
internal sealed record ListingUtilities(ListingUtilitiesBillingType BillingType);

/// <summary>Represents a commission: an amount, a percent or a multiple of the rent; none of them for a commission with no
/// stated size.</summary>
internal sealed record ListingCommission(decimal? Amount, ListingCurrencyType? CurrencyType, decimal? Percent, decimal? RentMultiple);

/// <summary>Represents a listing's rental terms and their evidence.</summary>
internal sealed record ListingRentalTerms(
    RentalTerm<ListingDeposit> Deposit,
    RentalTerm<ListingAdvance> AdvanceRent,
    RentalTerm<ListingUtilities> Utilities,
    RentalTerm<ListingDuration> MinimumStay,
    RentalTerm<ListingCommission> Commission)
{
    /// <summary>Gets the terms with every one unknown.</summary>
    internal static ListingRentalTerms Empty { get; } = new(RentalTerm<ListingDeposit>.Unknown, RentalTerm<ListingAdvance>.Unknown,
        RentalTerm<ListingUtilities>.Unknown, RentalTerm<ListingDuration>.Unknown, RentalTerm<ListingCommission>.Unknown);
}
