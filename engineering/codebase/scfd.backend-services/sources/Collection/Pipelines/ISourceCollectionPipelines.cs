using WoW.Two.Sdk.Beta.Be.Foundation.Results;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.Pipelines;

/// <summary>Defines execution of registered source collection pipelines.</summary>
public interface ISourceCollectionPipelines
{
    /// <summary>Gets the registered pipeline names.</summary>
    IReadOnlyCollection<string> Names { get; }

    /// <summary>Runs a source collection pipeline on demand.</summary>
    /// <remarks>Each run walks from the first catalog page; failed detail reads stay eligible next run.</remarks>
    /// <param name="name">The pipeline's name.</param>
    /// <param name="cancellationToken">The token that cancels the run.</param>
    /// <returns>What the run did; NotFound, Conflict, Validation or the first page's failure.</returns>
    Task<Result<SourceCollectionPipelineRun>> RunAsync(string name, CancellationToken cancellationToken = default);
}
