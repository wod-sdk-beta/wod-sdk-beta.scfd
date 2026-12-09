using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Models;

/// <summary>Represents the declaration specification of a post source's internal tree and its map onto the source's own
/// tree.</summary>
public sealed record CategoryMapSpec
{
    /// <summary>Gets the post source's own tree, which the internal categories merge.</summary>
    public required ExternalCategoryTreeSpec External { get; init; }

    /// <summary>Gets the curated internal categories.</summary>
    public required IReadOnlyList<InternalCategorySpec> InternalCategories { get; init; }

    /// <summary>Gets the deal type per external key.</summary>
    public IReadOnlyDictionary<string, CategoryDealType> Deals { get; init; } = new Dictionary<string, CategoryDealType>();

    /// <summary>Gets the external keys no internal category takes.</summary>
    public IReadOnlyList<string> Excluded { get; init; } = [];
}
