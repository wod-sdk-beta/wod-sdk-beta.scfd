using WoW.Two.Sdk.Beta.Be.Foundation.Results;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.Pipelines;

/// <summary>Runs the named collection pipelines a host registered with <c>AddPipeline</c>.</summary>
public interface ISourceCollectionPipelines
{
    /// <summary>Gets the registered pipeline names.</summary>
    IReadOnlyCollection<string> Names { get; }

    /// <summary>Runs one pipeline now: catalog pages up to its page limit, then each ad not seen with the same summary, each to
    /// the pipeline's handler.</summary>
    /// <param name="name">The pipeline's name.</param>
    /// <param name="cancellationToken">The token that cancels the run.</param>
    /// <returns>What the run did; <c>NotFound</c> for an unknown pipeline or broker, <c>Conflict</c> while the pipeline already
    /// runs, <c>Validation</c> for invalid settings, or the first catalog page's failure.</returns>
    Task<Result<SourceCollectionPipelineRun>> RunAsync(string name, CancellationToken cancellationToken = default);
}
