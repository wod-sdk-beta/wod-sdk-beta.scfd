using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Models;

/// <summary>Represents the declaration specification of a post source's internal tree and its map onto the source's own
/// tree.</summary>
/// <remarks>The spec carries the external tree it maps, because a merge, a deal, an exclusion and the coverage of the
/// external leaves are checked against it. Only a spec its validator passed may build a
/// <see cref="CategoryMap"/>.</remarks>
public sealed record CategoryMapSpec
{
    /// <summary>Gets the post source's own tree, which the internal categories merge.</summary>
    public required ExternalCategoryTreeSpec External { get; init; }

    /// <summary>Gets the curated internal categories, with the external categories each merges, in any order; a parent
    /// may follow its children.</summary>
    public required IReadOnlyList<InternalCategorySpec> InternalCategories { get; init; }

    /// <summary>Gets the deal per external key; each holds for the node's whole subtree.</summary>
    public IReadOnlyDictionary<string, CategoryDealType> Deals { get; init; } = new Dictionary<string, CategoryDealType>();

    /// <summary>Gets the external keys left out of every internal category, each with its whole subtree.</summary>
    public IReadOnlyList<string> Excluded { get; init; } = [];
}
