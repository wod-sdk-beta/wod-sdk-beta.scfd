using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoW.Two.Sdk.Beta.Be.Scfd.Collection.Readers;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.Collection;

/// <summary>Represents one ad: the neutral capture and the categories the registry placed it in.</summary>
/// <param name="Capture">The ad as the registry's reader captured it.</param>
/// <param name="ExternalCategory">The registry's own category, when the registry has a category tree.</param>
/// <param name="InternalCategory">The curated internal category, when the registry maps one.</param>
/// <param name="ResourceUsage">What the read spent.</param>
public sealed record SourceCollectionItem(Capture Capture, PostSourceCategoryRefModel? ExternalCategory,
    PostSourceCategoryRefModel? InternalCategory, FetchResourceUsage ResourceUsage);
