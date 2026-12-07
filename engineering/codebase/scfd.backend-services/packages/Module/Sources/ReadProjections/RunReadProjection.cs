using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Sources.ReadProjections;

/// <summary>Represents a run's outcome and activity counts.</summary>
/// <remarks><c>At</c> prefers the finish time to the queue time.
/// <c>Captured</c> prefers the new-post count to the capture count.</remarks>
internal sealed record RunReadProjection(Guid Id, Guid PipelineId, WorkKind Kind, RunStatus Status, DateTimeOffset At, RunReason? Reason, int Captured, int Discovered,
    RunTrigger Trigger);
