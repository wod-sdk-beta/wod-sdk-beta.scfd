using WoW.Two.Sdk.Beta.Be.Scfd.Collection.Readers;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx;

public sealed partial class OlxCaptureReader
{
    /// <summary>Holds the categories whose ads always carry photos and a price.</summary>
    /// <remarks>Described in <c>engineering/codebase/scfd.backend-services/sources/Olx/olx.md</c>.</remarks>
    private static readonly HashSet<OlxExternalCategoryType> PhotosAndPriceCategories =
    [
        OlxExternalCategoryType.RealEstateApartmentsLongTermRent,
    ];

    /// <inheritdoc />
    /// <remarks>Names <c>images</c> and <c>price</c>, and only for the categories that always carry them.</remarks>
    public IReadOnlyList<string> MissingFields(Capture capture)
    {
        ArgumentNullException.ThrowIfNull(capture);

        if (CategoryOf(capture) is not { } category || !PhotosAndPriceCategories.Contains(category)) return [];

        var missing = new List<string>();
        if (capture.Warnings.Contains("photos_not_extracted")) missing.Add("images");
        if (capture.Warnings.Contains("price_not_extracted")) missing.Add("price");

        return missing;
    }
}
