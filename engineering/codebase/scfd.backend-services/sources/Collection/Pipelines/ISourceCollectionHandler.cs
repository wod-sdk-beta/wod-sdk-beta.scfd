namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.Pipelines;

/// <summary>Receives each new or changed ad a pipeline collects; the product's own code, resolved once per run.</summary>
public interface ISourceCollectionHandler
{
    /// <summary>Handles one ad; the ad is checkpointed only after this call returns.</summary>
    /// <param name="item">The ad's summary and, when the pipeline reads details, its capture.</param>
    /// <param name="cancellationToken">The token that cancels the run.</param>
    /// <returns>A task that completes when the ad is handled.</returns>
    Task HandleAsync(SourceCollectionPipelineItem item, CancellationToken cancellationToken = default);
}
