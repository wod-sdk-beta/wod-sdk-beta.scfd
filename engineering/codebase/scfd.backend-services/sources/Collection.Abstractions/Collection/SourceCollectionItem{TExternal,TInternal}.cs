using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Collection;

/// <summary>Represents one ad of a registry with categories: its capture and the members it was placed in.</summary>
/// <typeparam name="TExternal">The registry's external enum, such as <c>OlxExternalCategoryType</c>.</typeparam>
/// <typeparam name="TInternal">The registry's internal enum, such as <c>OlxInternalCategoryType</c>.</typeparam>
/// <param name="Capture">The ad as the registry's reader captured it.</param>
/// <param name="ExternalCategory">The registry's own category, when the ad's page publishes one.</param>
/// <param name="InternalCategory">The curated internal category, when the registry maps one.</param>
/// <param name="ResourceUsage">What the read spent.</param>
public sealed record SourceCollectionItem<TExternal, TInternal>(
    Capture Capture,
    TExternal? ExternalCategory,
    TInternal? InternalCategory,
    FetchResourceUsage ResourceUsage) : SourceCollectionItem(Capture, ResourceUsage)
    where TExternal : struct, Enum
    where TInternal : struct, Enum;
