using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Pipelines;

/// <summary>Represents the outcome of a source pipeline run.</summary>
/// <param name="Pipeline">The pipeline's name.</param>
/// <param name="Pages">The catalog pages read.</param>
/// <param name="Items">The ads the pages listed.</param>
/// <param name="Handled">The new or changed ads the handler got.</param>
/// <param name="Skipped">The ads already handled with the same summary.</param>
/// <param name="Failed">The number of ads whose detail read failed.</param>
/// <param name="IsComplete">Whether the walk reached its end before the page limit.</param>
/// <param name="ResourceUsage">What the run spent.</param>
public sealed record SourceCollectionPipelineRun(
    string Pipeline,
    int Pages,
    int Items,
    int Handled,
    int Skipped,
    int Failed,
    bool IsComplete,
    FetchResourceUsage ResourceUsage);
