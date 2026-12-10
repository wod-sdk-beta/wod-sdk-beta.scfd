namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.Pipelines;

/// <summary>Remembers which ads a pipeline handled, by pipeline, external key and summary hash.</summary>
/// <remarks>Register your own before <c>AddPipeline</c> when the checkpoints must survive restarts.</remarks>
public interface ISourceCollectionCheckpointRepository
{
    /// <summary>Reads whether the pipeline handled the ad with this summary.</summary>
    /// <param name="checkpoint">The pipeline, the ad's external key and its summary hash.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns><see langword="true"/> when the same ad was handled with the same summary hash.</returns>
    Task<bool> HasAsync(SourceCollectionCheckpoint checkpoint, CancellationToken cancellationToken = default);

    /// <summary>Records that the pipeline handled the ad with this summary, replacing the ad's previous hash.</summary>
    /// <param name="checkpoint">The pipeline, the ad's external key and its summary hash.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>A task that completes when the checkpoint is stored.</returns>
    Task SaveAsync(SourceCollectionCheckpoint checkpoint, CancellationToken cancellationToken = default);
}
