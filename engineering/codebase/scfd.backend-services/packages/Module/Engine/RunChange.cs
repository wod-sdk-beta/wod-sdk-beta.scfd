using WoD.Sdk.Beta.Be.Scfd.Runs;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Represents a run write, or, when <see cref="IsResync"/>, a mark that changes may have been missed.</summary>
/// <param name="RunId">The run that was written.</param>
/// <param name="PipelineId">The pipeline the run executes.</param>
/// <param name="ContentSourceId">The content source the pipeline reads.</param>
/// <param name="Status">The run's status after the write.</param>
/// <param name="IsResync">Whether this is the resync item, which carries no run.</param>
public sealed record RunChange(
    Guid RunId,
    Guid PipelineId,
    Guid ContentSourceId,
    RunStatus Status,
    bool IsResync = false)
{
    /// <summary>Gets the item that marks changes a subscriber may have missed.</summary>
    public static RunChange Resync { get; } = new(Guid.Empty, Guid.Empty, Guid.Empty, RunStatus.Queued, IsResync: true);
}
