using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Represents one available stage of a section: what drives it, its last and current run, and when it runs next.</summary>
public sealed record PostSourceStageSummaryModel
{
    /// <summary>Gets the stage: <see cref="WorkType.PostPreviewCapture"/>, <see cref="WorkType.PostFollowUpCapture"/> or
    /// <see cref="WorkType.PostContentProcessing"/>.</summary>
    public required WorkType Type { get; init; }

    /// <summary>Gets whether an enabled, automatic schedule drives the stage or only a person starts it.</summary>
    public required PostSourceStageModeType ModeType { get; init; }

    /// <summary>Gets the driving schedule's interval; null on demand or on a cron.</summary>
    public TimeSpan? Every { get; init; }

    /// <summary>Gets the stage's newest finished run: completed, partial, failed, cancelled or interrupted.</summary>
    public PostSourcePostFollowUpCaptureModel? LastRun { get; init; }

    /// <summary>Gets the stage's queued, running or paused run.</summary>
    public PostSourcePostFollowUpCaptureModel? ActiveRun { get; init; }

    /// <summary>Gets when the driving schedule's next run is due (UTC); null on demand or before the scheduler computes it.</summary>
    public DateTimeOffset? NextDueAt { get; init; }

    /// <summary>Gets whether <see cref="NextDueAt"/> lies more than one <see cref="Every"/> in the past.</summary>
    public required bool IsOverdue { get; init; }

    /// <summary>Gets, for the Post FollowUp Capture stage, the discovered items queued for a details capture
    /// (<c>detail_state</c> <c>pending</c>); null for the other stages.</summary>
    public long? Pending { get; init; }

    /// <summary>Gets, for the Post FollowUp Capture stage, the discovered items whose details capture failed
    /// (<c>detail_state</c> <c>failed</c>), the parked ones included; null for the other stages.</summary>
    public long? Failed { get; init; }
}
