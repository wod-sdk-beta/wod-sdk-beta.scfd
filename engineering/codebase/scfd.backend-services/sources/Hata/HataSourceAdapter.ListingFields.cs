using System.Text.Json;
using WoD.Sdk.Beta.Be.Scfd.Extraction;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Hata;

/// <summary>Declares a HATA ad's <c>hata.ad.v1</c> fields: attribute lines only, no projection or seller.</summary>
public sealed partial class HataSourceAdapter : IListingFieldMap
{
    /// <inheritdoc />
    public string FieldSchema => "hata.ad.v1";

    /// <inheritdoc />
    public bool ShouldPromptAttributes => true;

    /// <inheritdoc />
    public string Seller(JsonElement fields)
    {
        return "";
    }

    /// <inheritdoc />
    public ListingProjection? Project(ListingFieldInput input)
    {
        return null;
    }
}
