using WoD.Sdk.Beta.Be.Scfd.Runs;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Reports that a run row was written, or, when <see cref="IsResync"/>, that changes may have been missed.</summary>
/// <param name="RunId">The run that was written.</param>
/// <param name="PipelineId">The pipeline the run executes.</param>
/// <param name="PostSourceId">The post source the pipeline reads.</param>
/// <param name="Status">The run's status after the write.</param>
/// <param name="IsResync">Whether this is the resync item, which carries no run.</param>
public sealed record RunChange(Guid RunId, Guid PipelineId, Guid PostSourceId, RunStatus Status, bool IsResync = false)
{
    /// <summary>Gets the item a feed emits after its listener reconnects, and to a subscriber whose buffer dropped a change: those changes are lost.</summary>
    public static RunChange Resync { get; } = new(Guid.Empty, Guid.Empty, Guid.Empty, RunStatus.Queued, IsResync: true);
}
