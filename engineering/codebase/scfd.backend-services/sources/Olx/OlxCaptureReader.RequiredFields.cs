using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Readers;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx;

public sealed partial class OlxCaptureReader
{
    /// <summary>Holds the keys of the categories whose ads always carry photos and a price: long-term apartment rental
    /// (<c>/nedvizhimost/kvartiry/arenda-dolgosrochnaya</c>).</summary>
    /// <remarks>Measured 2026-12-05: 10 of 10 captured rentals had both, and 931 of 931 archived housing rows had a price.
    /// A category is listed only where a captured ad proves the fields, so the child categories stay out, as does every
    /// other category: a job or giveaway ad may publish neither.</remarks>
    private static readonly HashSet<string> PhotosAndPriceCategories = new(StringComparer.Ordinal)
    {
        OlxExternalCategories.RealEstate.Apartments.LongTermRent.Key,
    };

    /// <inheritdoc />
    /// <remarks>Names <c>images</c> and <c>price</c>, and only in the categories that always carry them: the deepest tree
    /// category of the ad's path decides, so a city, region or language segment changes nothing.</remarks>
    public IReadOnlyList<string> MissingFields(Capture capture)
    {
        ArgumentNullException.ThrowIfNull(capture);

        if (CategoryNode(capture) is not { } category || !PhotosAndPriceCategories.Contains(category.Key)) return [];

        var missing = new List<string>();
        if (capture.Warnings.Contains("photos_not_extracted")) missing.Add("images");
        if (capture.Warnings.Contains("price_not_extracted")) missing.Add("price");

        return missing;
    }
}
