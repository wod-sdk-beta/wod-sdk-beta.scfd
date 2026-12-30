using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Runs;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources.ReadProjections;

/// <summary>Represents a run's outcome and activity counts.</summary>
/// <remarks><c>At</c> prefers the finish time; <c>Captured</c> prefers the new-post count.</remarks>
internal sealed record RunReadProjection(
    Guid Id,
    Guid PipelineId,
    WorkType Type,
    RunStatus Status,
    DateTimeOffset At,
    RunReasonType? ReasonType,
    int Captured,
    int Discovered,
    RunTriggerType TriggerType);
