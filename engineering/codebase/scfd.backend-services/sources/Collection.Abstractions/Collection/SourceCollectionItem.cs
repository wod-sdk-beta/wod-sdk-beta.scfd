using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Models;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Collection;

/// <summary>Represents one ad: the neutral capture and the categories the registry placed it in.</summary>
/// <param name="Capture">The ad as the registry's reader captured it.</param>
/// <param name="ExternalCategory">The registry's own category, when the registry has a category tree.</param>
/// <param name="InternalCategory">The curated internal category, when the registry maps one.</param>
/// <param name="ResourceUsage">What the read spent.</param>
public sealed record SourceCollectionItem(Capture Capture, ContentSourceCategoryRefModel? ExternalCategory,
    ContentSourceCategoryRefModel? InternalCategory, FetchResourceUsage ResourceUsage);
