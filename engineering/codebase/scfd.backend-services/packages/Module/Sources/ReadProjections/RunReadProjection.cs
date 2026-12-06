using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Sources.ReadProjections;

/// <summary>Represents one run as the overview reads it: <paramref name="At"/> is when it finished, else when it was queued, and
/// <paramref name="Captured"/> is its new posts, else its captures.</summary>
internal sealed record RunReadProjection(Guid Id, Guid PipelineId, WorkKind Kind, RunStatus Status, DateTimeOffset At, RunReason? Reason, int Captured, int Discovered,
    RunTrigger Trigger);
