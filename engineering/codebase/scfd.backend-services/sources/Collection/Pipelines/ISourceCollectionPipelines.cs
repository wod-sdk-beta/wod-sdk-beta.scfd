using WoW.Two.Sdk.Beta.Be.Foundation.Results;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.Pipelines;

/// <summary>Defines execution of registered source collection pipelines.</summary>
public interface ISourceCollectionPipelines
{
    /// <summary>Gets the registered pipeline names.</summary>
    IReadOnlyCollection<string> Names { get; }

    /// <summary>Runs a source collection pipeline on demand.</summary>
    /// <remarks>
    /// - Each run starts at the first catalog page and walks up to its page limit.
    /// - The handler receives new or changed ads. Failed detail reads remain eligible on the next run.
    /// </remarks>
    /// <param name="name">The pipeline's name.</param>
    /// <param name="cancellationToken">The token that cancels the run.</param>
    /// <returns>What the run did; <c>NotFound</c> for an unknown pipeline or broker, <c>Conflict</c> while the pipeline already
    /// runs, <c>Validation</c> for invalid settings, or the first catalog page's failure.</returns>
    Task<Result<SourceCollectionPipelineRun>> RunAsync(string name, CancellationToken cancellationToken = default);
}
