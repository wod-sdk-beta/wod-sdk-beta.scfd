namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.Pipelines;

/// <summary>Represents one handled ad of one pipeline.</summary>
/// <param name="Pipeline">The pipeline's name.</param>
/// <param name="ExternalKey">The ad's registry key, or its URL when the reader gave none.</param>
/// <param name="SummaryHash">The hash of the ad's catalog summary; a changed summary is a new checkpoint.</param>
public sealed record SourceCollectionCheckpoint(string Pipeline, string ExternalKey, string SummaryHash);
