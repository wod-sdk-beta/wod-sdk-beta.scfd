using WoW.Two.Sdk.Beta.Be.Scfd.Domain.Search.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Search;

/// <summary>Restricts a ranking to the listing category and advertised terms.</summary>
/// <param name="Type">The category selected by the route.</param>
/// <param name="Transaction">The requested transaction.</param>
/// <param name="PropertyUse">The requested advertised use.</param>
public sealed record RealEstateSearchFilter(
    RealEstateListingType Type,
    ListingTransaction? Transaction = null,
    ListingUse? PropertyUse = null);
