using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Categories;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx;

/// <summary>Holds OLX Uzbekistan's category trees.</summary>
public static class OlxCategoryTrees
{
    private const string CategoryResource = "olx-uz.categories.json";

    /// <summary>Holds OLX.uz's category tree, parsed from the embedded data file on first read.</summary>
    private static readonly Lazy<SourceCategoryTree> ExternalTree = new(ReadCategoryTree);

    /// <summary>Gets OLX.uz's own category tree, parsed once from the embedded <c>olx-uz.categories.json</c>.</summary>
    public static SourceCategoryTree External => ExternalTree.Value;

    private static SourceCategoryTree ReadCategoryTree()
    {
        using var stream = typeof(OlxCategoryTrees).Assembly.GetManifestResourceStream(CategoryResource)
            ?? throw new InvalidOperationException("The OLX category data file is missing.");

        return new OlxCategoryParser().Parse(stream);
    }
}
