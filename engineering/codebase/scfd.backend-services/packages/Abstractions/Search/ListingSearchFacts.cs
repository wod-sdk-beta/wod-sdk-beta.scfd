using WoW.Two.Sdk.Beta.Be.Scfd.Domain.Search.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Search;

/// <summary>Represents the property facts of a listing search result.</summary>
/// <param name="Type">The most precise evidenced listing type.</param>
/// <param name="PropertyUse">Advertised use, when known.</param>
/// <param name="Transactions">The evidenced transactions.</param>
/// <param name="NativeFacts">The source's normalized listing facts, when available.</param>
public sealed record ListingSearchFacts(
    RealEstateListingType Type,
    ListingUse? PropertyUse,
    IReadOnlyList<ListingTransaction> Transactions,
    ListingProjection? NativeFacts);
