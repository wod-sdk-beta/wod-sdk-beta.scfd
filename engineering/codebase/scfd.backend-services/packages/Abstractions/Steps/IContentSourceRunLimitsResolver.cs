using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace WoD.Sdk.Beta.Be.Scfd.Steps;

/// <summary>Resolves saved collection bounds into the provider policy frozen for a new run.</summary>
public interface IContentSourceRunLimitsResolver
{
    /// <summary>Resolves provider pagination and saved bounds without changing the stored pipeline.</summary>
    /// <param name="source">The source selected for the run.</param>
    /// <param name="limits">The pipeline's saved bounds after work-kind defaults are applied.</param>
    /// <param name="kind">The work being queued.</param>
    /// <returns>The limits frozen for every work item in this run.</returns>
    PipelineLimits ResolveRunLimits(
        ContentSourceModel source,
        PipelineLimits limits,
        WorkType kind);
}
