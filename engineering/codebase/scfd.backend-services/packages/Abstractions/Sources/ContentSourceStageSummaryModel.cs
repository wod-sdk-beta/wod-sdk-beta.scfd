using WoD.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoD.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Represents one available stage of a section: its driver, last and current run, and next run.</summary>
public sealed record ContentSourceStageSummaryModel
{
    /// <summary>Gets the stage's work type: preview capture, follow-up capture or content processing.</summary>
    public required WorkType Type { get; init; }

    /// <summary>Gets whether an enabled, automatic schedule drives the stage or only a person starts it.</summary>
    public required ContentSourceStageModeType ModeType { get; init; }

    /// <summary>Gets the driving schedule's interval; null on demand or on a cron.</summary>
    public TimeSpan? Every { get; init; }

    /// <summary>Gets the stage's newest finished run: completed, partial, failed, cancelled or interrupted.</summary>
    public ContentSourcePostFollowUpCaptureModel? LastRun { get; init; }

    /// <summary>Gets the stage's queued, running or paused run.</summary>
    public ContentSourcePostFollowUpCaptureModel? ActiveRun { get; init; }

    /// <summary>Gets when the driving schedule's next run is due (UTC); null on demand or not yet computed.</summary>
    public DateTimeOffset? NextDueAt { get; init; }

    /// <summary>Gets whether <see cref="NextDueAt"/> lies more than one <see cref="Every"/> in the past.</summary>
    public required bool IsOverdue { get; init; }

    /// <summary>Gets the items queued for a details capture; null off the Post FollowUp Capture stage.</summary>
    public long? Pending { get; init; }

    /// <summary>Gets the discovered items whose details capture failed, parked included; null off that stage.</summary>
    public long? Failed { get; init; }
}
