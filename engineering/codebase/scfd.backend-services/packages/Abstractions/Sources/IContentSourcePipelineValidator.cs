using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoD.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Validates an adapter's saved pipeline configuration before the registry writes it, with no I/O.</summary>
public interface IContentSourcePipelineValidator
{
    /// <summary>Checks a pipeline's scope and effective limits against the selected source adapter.</summary>
    /// <param name="source">The registered source owning the pipeline.</param>
    /// <param name="scope">The complete scope to save.</param>
    /// <param name="limits">The complete effective limits, including saved values preserved by an update.</param>
    /// <returns>Success when the configuration is supported; otherwise the validation error.</returns>
    Result ValidatePipeline(
        ContentSourceModel source,
        PipelineScope scope,
        PipelineLimits limits);
}
