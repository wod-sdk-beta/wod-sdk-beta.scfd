using System.Text.Json;
using WoW.Two.Sdk.Beta.Be.Sources.Readers;

namespace WoW.Two.Sdk.Beta.Be.Sources.Olx;

public sealed partial class OlxCaptureReader
{
    // Only categories whose captured ads all carried both: long-term apartment rental. Job, giveaway and unmeasured
    // categories may publish an ad without a photo or a price.
    private static readonly HashSet<string> PhotosAndPriceCategories = new(StringComparer.Ordinal)
    {
        "/nedvizhimost/kvartiry/arenda-dolgosrochnaya",
        "/nedvizhimost/kvartiry/arenda-dolgosrochnaya/kvartiry_arenda",
    };

    /// <inheritdoc />
    /// <remarks>Names <c>images</c> and <c>price</c>, and only in the categories that always carry them.</remarks>
    public IReadOnlyList<string> MissingFields(Capture capture)
    {
        ArgumentNullException.ThrowIfNull(capture);
        string? category = capture.Structured
            .Where(item => item.ValueKind == JsonValueKind.Object && item.TryGetProperty("sourceFields", out _))
            .Select(item => OlxEmbeddedData.Text(item.GetProperty("sourceFields").GetProperty("fields"), "categoryPath"))
            .FirstOrDefault(path => path is not null);

        if (category is null || !PhotosAndPriceCategories.Contains(category.TrimEnd('/'))) return [];

        var missing = new List<string>();
        if (capture.Warnings.Contains("photos_not_extracted")) missing.Add("images");
        if (capture.Warnings.Contains("price_not_extracted")) missing.Add("price");

        return missing;
    }
}
