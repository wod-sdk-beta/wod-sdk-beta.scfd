using WoW.Two.Sdk.Beta.Be.Harvest.Pipelines;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Sources;

/// <summary>Represents one available stage of a section: what drives it, its last and current run, and when it runs next.</summary>
public sealed record SourceStageSummaryModel
{
    /// <summary>Gets the stage: <see cref="WorkKind.Discover"/>, <see cref="WorkKind.Harvest"/> or
    /// <see cref="WorkKind.Process"/>.</summary>
    public required WorkKind Kind { get; init; }

    /// <summary>Gets whether an enabled, automatic schedule drives the stage or only a person starts it.</summary>
    public required SourceStageMode Mode { get; init; }

    /// <summary>Gets the driving schedule's interval; null on demand or on a cron.</summary>
    public TimeSpan? Every { get; init; }

    /// <summary>Gets the stage's newest finished run: completed, partial, failed, cancelled or interrupted.</summary>
    public SourceHarvestModel? LastRun { get; init; }

    /// <summary>Gets the stage's queued, running or paused run.</summary>
    public SourceHarvestModel? ActiveRun { get; init; }

    /// <summary>Gets when the driving schedule's next run is due (UTC); null on demand or before the scheduler computes it.</summary>
    public DateTimeOffset? NextDueAt { get; init; }

    /// <summary>Gets whether <see cref="NextDueAt"/> lies more than one <see cref="Every"/> in the past.</summary>
    public required bool Overdue { get; init; }

    /// <summary>Gets, for the harvest stage, the discovered items waiting for a details capture; null for the other stages.</summary>
    public long? Pending { get; init; }
}
