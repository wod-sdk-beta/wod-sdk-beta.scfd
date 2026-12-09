using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Represents a section's newest run of any work kind.</summary>
public sealed record PostSourceSectionRunModel
{
    /// <summary>Gets the run's identifier.</summary>
    public required Guid RunId { get; init; }

    /// <summary>Gets the work the run did.</summary>
    public required WorkType Type { get; init; }

    /// <summary>Gets what queued the run, so a run started by hand can be told from a scheduled one.</summary>
    public RunTriggerType TriggerType { get; init; } = RunTriggerType.Manual;

    /// <summary>Gets when the run finished, else when it was queued (UTC).</summary>
    public required DateTimeOffset At { get; init; }

    /// <summary>Gets where the run stands.</summary>
    public required RunStatus Status { get; init; }

    /// <summary>Gets why the run stopped.</summary>
    public RunReasonType? ReasonType { get; init; }

    /// <summary>Gets the captures the run changed or created.</summary>
    public required int NewPosts { get; init; }

    /// <summary>Gets the addresses the run discovered.</summary>
    public required int Found { get; init; }
}
