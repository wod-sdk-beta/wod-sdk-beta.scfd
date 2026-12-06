using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Collection;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Readers;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.Pipelines;

/// <summary>Represents one new or changed ad a pipeline hands its handler.</summary>
/// <param name="Pipeline">The pipeline's name.</param>
/// <param name="Source">The registry's key.</param>
/// <param name="Summary">The ad as the catalog page listed it.</param>
/// <param name="Detail">The ad read in full; <see langword="null"/> when the pipeline reads no details.</param>
public sealed record SourceCollectionPipelineItem(string Pipeline, string Source, DiscoveredUrl Summary, SourceCollectionItem? Detail);
