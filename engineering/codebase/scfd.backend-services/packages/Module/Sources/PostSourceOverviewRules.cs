using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery.Posts.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Sources;

/// <summary>Holds the overview's pure rules: a source's state, its daily series, a section's cadence and a host's health.</summary>
internal static class PostSourceOverviewRules
{
    /// <summary>Holds the failures in a row from which a source needs attention.</summary>
    internal const int AttentionFailures = 3;

    /// <summary>Gets the fetch outcomes that count as a refusal or a challenge.</summary>
    internal static IReadOnlySet<FetchOutcomeType> Refusals { get; } = new HashSet<FetchOutcomeType>
    {
        FetchOutcomeType.Challenge, FetchOutcomeType.WaitingRoom, FetchOutcomeType.Blocked, FetchOutcomeType.RateLimited,
        FetchOutcomeType.RobotsDisallowed, FetchOutcomeType.Restricted, FetchOutcomeType.LoginRequired,
    };

    /// <summary>Decides a source's state: needing attention while its host is paused, even with a run queued, since that
    /// run waits for the pause to end; else collecting while a run is queued or running; else needing attention when its
    /// host has failed <see cref="AttentionFailures"/> or more times in a row, its last Post FollowUp Capture failed, or a section stage
    /// needs attention (<see cref="PostSourceSummaryRules.IsAttentionNeeded"/>: the stage's newest finished run failed — the
    /// summary's <c>stageFailed</c> item; a late schedule does not count); else healthy when a section is collecting; else
    /// idle.</summary>
    /// <param name="runActive">Whether any of the source's runs is queued or running.</param>
    /// <param name="health">The source's host health; a pause in it is current.</param>
    /// <param name="lastPostFollowUpCapture">The source's newest collection or processing run.</param>
    /// <param name="sections">The source's sections.</param>
    /// <param name="stages">The source's available section stages, as the summary builds them
    /// (<see cref="PostSourceSummaryRules.Stage"/>).</param>
    internal static PostSourceCollectionStatus State(bool runActive, PostSourceHealthModel health, PostSourcePostFollowUpCaptureModel? lastPostFollowUpCapture,
        IEnumerable<PostSourceSectionModel> sections, IEnumerable<PostSourceStageSummaryModel> stages)
    {
        if (health.PausedUntil is not null)
            return PostSourceCollectionStatus.NeedsAttention;
        if (runActive)
            return PostSourceCollectionStatus.Collecting;
        if (health.ConsecutiveFailures >= AttentionFailures || lastPostFollowUpCapture?.Status == RunStatus.Failed
            || stages.Any(PostSourceSummaryRules.IsAttentionNeeded))
            return PostSourceCollectionStatus.NeedsAttention;

        return sections.Any(section => section.IsCollecting) ? PostSourceCollectionStatus.Healthy : PostSourceCollectionStatus.Idle;
    }

    /// <summary>Returns the first moment the daily series counts: midnight UTC <see cref="PostQueryConstants.OverviewDays"/>
    /// − 1 days before today.</summary>
    /// <param name="now">The clock's time.</param>
    internal static DateTimeOffset SeriesStart(DateTimeOffset now) =>
        new DateTimeOffset(DateOnly.FromDateTime(now.UtcDateTime).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero)
            .AddDays(-(PostQueryConstants.OverviewDays - 1));

    /// <summary>Spreads counts by UTC day over the last <see cref="PostQueryConstants.OverviewDays"/> days, oldest first,
    /// today last; days outside the window are dropped and missing days count zero.</summary>
    /// <param name="counts">The counts by UTC day.</param>
    /// <param name="now">The clock's time.</param>
    internal static IReadOnlyList<int> DailySeries(IReadOnlyDictionary<DateOnly, int> counts, DateTimeOffset now)
    {
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var series = new int[PostQueryConstants.OverviewDays];
        for (var index = 0; index < series.Length; index++)
            series[index] = counts.GetValueOrDefault(today.AddDays(index - (series.Length - 1)));

        return series;
    }

    /// <summary>Tells whether an active section has automatic collection or processing work.</summary>
    /// <param name="pipeline">The section's pipeline.</param>
    internal static bool IsCollecting(PipelineModel pipeline) =>
        pipeline.Status == PipelineStatus.Active && PostSourceCollectionSelection.Automatic(pipeline).Any();

    /// <summary>Returns the enabled schedule row of a work kind, or null when that work is off.</summary>
    /// <param name="pipeline">The pipeline.</param>
    /// <param name="kind">The work kind.</param>
    internal static ScheduleModel? Enabled(PipelineModel pipeline, WorkType kind) =>
        pipeline.Schedules.FirstOrDefault(schedule => schedule.Type == kind && schedule.IsEnabled);

    /// <summary>Builds a host's health from its stored state and the source's last refusal; a pause that has ended
    /// reads as none.</summary>
    /// <param name="hostKey">The host key.</param>
    /// <param name="host">The host's stored state, or null when it has none yet.</param>
    /// <param name="refusal">The source's newest refused run.</param>
    /// <param name="now">The clock's time.</param>
    internal static PostSourceHealthModel Health(string hostKey, HostState? host, PostSourceRefusalModel? refusal, DateTimeOffset now)
    {
        DateTimeOffset? pausedUntil = null;
        FetchOutcomeType? reason = null;
        if (host?.PausedUntil is { } hostUntil && hostUntil > now)
            (pausedUntil, reason) = (hostUntil, HostOutcome(host) ?? LaneOutcome(host));
        if (host?.LanePausedUntil is { } laneUntil && laneUntil > now && (pausedUntil is null || laneUntil > pausedUntil))
            (pausedUntil, reason) = (laneUntil, LaneOutcome(host) ?? HostOutcome(host));

        return new PostSourceHealthModel
        {
            HostKey = hostKey,
            MinDelayMs = host?.MinDelayMs ?? PostSourceConstants.DefaultReadingDelayMs,
            PausedUntil = pausedUntil,
            PauseReasonType = pausedUntil is null ? null : reason,
            ConsecutiveFailures = Math.Max(host?.Failures ?? 0, host?.LaneFailures ?? 0),
            LastRefusal = refusal,
        };
    }

    /// <summary>Reads the fetch outcome a host stored as its pause reason, in the snake_case form or in the member name an older
    /// writer left; null when none is stored or the text names no outcome.</summary>
    private static FetchOutcomeType? HostOutcome(HostState host) => SnakeCaseEnum<FetchOutcomeType>.ReadStored(host.PauseReason);

    /// <summary>Reads a lane's pause as the outcome that caused it: a lane backs off only for a challenge it recorded.</summary>
    private static FetchOutcomeType? LaneOutcome(HostState host) => host.LaneReason is null ? null : FetchOutcomeType.Challenge;

    /// <summary>Represents a host's stored pace, pause and failures, with the worst of its lanes.</summary>
    /// <param name="MinDelayMs">The least gap between requests.</param>
    /// <param name="PausedUntil">The host's own pause.</param>
    /// <param name="PauseReason">Why the host paused itself.</param>
    /// <param name="Failures">The host's failures in a row.</param>
    /// <param name="LanePausedUntil">The latest lane pause.</param>
    /// <param name="LaneReason">The challenge that paused that lane.</param>
    /// <param name="LaneFailures">The most failures in a row of any lane.</param>
    internal sealed record HostState(int MinDelayMs, DateTimeOffset? PausedUntil, string? PauseReason, int Failures,
        DateTimeOffset? LanePausedUntil, string? LaneReason, int LaneFailures);
}
