using WoW.Two.Sdk.Beta.Be.Scfd.Domain.Search.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Search;

/// <summary>Represents the category and advertised terms of a listing search.</summary>
/// <param name="Type">The category selected by the route.</param>
/// <param name="TransactionType">The requested transaction.</param>
/// <param name="PropertyUseType">The requested advertised use.</param>
public sealed record RealEstateSearchFilter(
    RealEstateListingType Type,
    ListingTransactionType? TransactionType = null,
    ListingUseType? PropertyUseType = null);
