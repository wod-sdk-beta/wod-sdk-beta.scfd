namespace WoD.Sdk.Beta.Be.Scfd.Collection.Pipelines;

/// <summary>Represents a source pipeline checkpoint for one ad.</summary>
/// <param name="Pipeline">The pipeline's name.</param>
/// <param name="ExternalKey">The ad's registry key, or its URL when the reader gave none.</param>
/// <param name="SummaryHash">The hash of the ad's catalog summary.</param>
public sealed record SourceCollectionCheckpoint(
    string Pipeline,
    string ExternalKey,
    string SummaryHash);
