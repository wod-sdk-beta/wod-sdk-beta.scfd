using WoW.Two.Sdk.Beta.Be.Harvest.Domain.Search.Enums;
using WoW.Two.Sdk.Beta.Be.Harvest.Extraction;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Search;

/// <summary>Returns the property facts used to select a listing.</summary>
/// <param name="Type">The most precise evidenced listing type.</param>
/// <param name="PropertyUse">Advertised use, when known.</param>
/// <param name="Transactions">The evidenced transactions.</param>
/// <param name="NativeFacts">The source's normalized listing facts, when available.</param>
public sealed record ListingSearchFacts(
    RealEstateListingType Type,
    ListingUse? PropertyUse,
    IReadOnlyList<ListingTransaction> Transactions,
    ListingProjection? NativeFacts);
