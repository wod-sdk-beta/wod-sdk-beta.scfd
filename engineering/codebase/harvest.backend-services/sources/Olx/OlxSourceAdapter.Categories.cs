using WoW.Two.Sdk.Beta.Be.Harvest.Sources;

namespace WoW.Two.Sdk.Beta.Be.HarvestAdapters.Olx;

public sealed partial class OlxSourceAdapter : ISourceCategoryCatalog
{
    private const string CategoryResource = "olx-uz.categories.json";

    /// <summary>Holds OLX.uz's category tree, parsed from the embedded data file on first read.</summary>
    private static readonly Lazy<SourceCategoryTree> CategoryTree = new(ReadCategoryTree);

    /// <inheritdoc />
    /// <remarks>Every OLX Uzbekistan source shares the one tree the image embeds,
    /// <c>olx-uz.categories.json</c>.</remarks>
    public SourceCategoryTree Categories(SourceModel source)
    {
        return CategoryTree.Value;
    }

    private static SourceCategoryTree ReadCategoryTree()
    {
        using var stream = typeof(OlxSourceAdapter).Assembly.GetManifestResourceStream(CategoryResource)
            ?? throw new InvalidOperationException("The OLX category data file is missing.");

        return new OlxCategoryParser().Parse(stream);
    }
}
