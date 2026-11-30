using WoW.Two.Sdk.Beta.Be.Harvest.Domain.Search.Enums;
using WoW.Two.Sdk.Beta.Be.Harvest.Extraction;
using WoW.Two.Sdk.Beta.Be.Harvest.Hosting.Search.Models;

namespace SCFD.RealEstate.Api.RealEstate.Models;

/// <summary>Binds listing filters supported by each real-estate search route.</summary>
public sealed class RealEstateSearchParameters : PostSearchParameters
{
    /// <summary>Gets or sets the requested transaction.</summary>
    public ListingTransaction? Transaction { get; set; }

    /// <summary>Gets or sets the requested advertised use.</summary>
    public ListingUse? PropertyUse { get; set; }
}
