using WoW.Two.Sdk.Beta.Be.Scfd.Domain.Search.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Hosting.Search.Models;

namespace Scfd.RealEstate.Api.RealEstate.Models;

/// <summary>Binds listing filters supported by each real-estate search route.</summary>
public sealed class RealEstateSearchParameters : PostSearchParameters
{
    /// <summary>Gets or sets the requested transaction.</summary>
    public ListingTransactionType? TransactionType { get; set; }

    /// <summary>Gets or sets the requested advertised use.</summary>
    public ListingUseType? PropertyUseType { get; set; }
}
