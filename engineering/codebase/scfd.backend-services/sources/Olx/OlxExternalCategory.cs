using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Categories;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx;

/// <summary>Points at one category of OLX.uz's own tree; every value is a constant of
/// <see cref="OlxExternalCategories"/>.</summary>
/// <remarks>It equals the <see cref="SourceCategoryRef"/> of source <c>olx-uz</c>, layer external and the same key
/// read from the wire.</remarks>
public class OlxExternalCategory : SourceCategoryRef
{
    private const string SourceKey = "olx-uz";

    /// <summary>Initializes a constant of OLX.uz's tree.</summary>
    /// <param name="key">The category's key in the tree, such as <c>real-estate/apartments</c>.</param>
    internal OlxExternalCategory(string key)
        : base(SourceKey, CategoryLayer.External, key)
    {
    }
}
