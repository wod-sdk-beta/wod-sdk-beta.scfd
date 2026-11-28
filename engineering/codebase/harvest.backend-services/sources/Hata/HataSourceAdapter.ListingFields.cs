using System.Text.Json;
using WoW.Two.Sdk.Beta.Be.Harvest.Extraction;

namespace WoW.Two.Sdk.Beta.Be.HarvestAdapters.Hata;

/// <summary>Declares a HATA ad's native fields (<c>hata.ad.v1</c>) for listing work: the listing prompt receives its
/// attribute lines; it has no deterministic projection and no seller.</summary>
public sealed partial class HataSourceAdapter : IListingFieldMap
{
    /// <inheritdoc />
    public string FieldSchema => "hata.ad.v1";

    /// <inheritdoc />
    public bool PromptsAttributes => true;

    /// <inheritdoc />
    public string Seller(JsonElement fields) => "";

    /// <inheritdoc />
    public ListingProjection? Project(ListingFieldInput input) => null;
}
