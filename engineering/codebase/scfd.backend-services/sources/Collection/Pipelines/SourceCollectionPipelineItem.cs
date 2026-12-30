using WoD.Sdk.Beta.Be.Scfd.Collection.Collection;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Pipelines;

/// <summary>Represents a collected ad in a source pipeline.</summary>
/// <param name="Pipeline">The pipeline's name.</param>
/// <param name="Source">The registry's key.</param>
/// <param name="Summary">The ad as the catalog page listed it.</param>
/// <param name="Detail">The ad read in full; <see langword="null"/> when the pipeline reads no details.</param>
public sealed record SourceCollectionPipelineItem(
    string Pipeline,
    string Source,
    DiscoveredUrl Summary,
    SourceCollectionItem? Detail);
