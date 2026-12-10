using System.Text.Json;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Hata;

/// <summary>Declares a HATA ad's <c>hata.ad.v1</c> fields: attribute lines only, no projection or seller.</summary>
public sealed partial class HataSourceAdapter : IListingFieldMap
{
    /// <inheritdoc />
    public string FieldSchema => "hata.ad.v1";

    /// <inheritdoc />
    public bool ShouldPromptAttributes => true;

    /// <inheritdoc />
    public string Seller(JsonElement fields) => "";

    /// <inheritdoc />
    public ListingProjection? Project(ListingFieldInput input) => null;
}
