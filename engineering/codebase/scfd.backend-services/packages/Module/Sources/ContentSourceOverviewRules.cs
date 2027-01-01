using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Runs.Enums;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Posts.Constants;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources;

/// <summary>Holds the overview's pure rules: a source's state, daily series, section cadence and host health.</summary>
internal static class ContentSourceOverviewRules
{
    /// <summary>Holds the failures in a row from which a source needs attention.</summary>
    internal const int AttentionFailures = 3;

    /// <summary>Gets the fetch outcomes that count as a refusal or a challenge.</summary>
    internal static IReadOnlySet<FetchOutcomeType> Refusals { get; } = new HashSet<FetchOutcomeType>
    {
        FetchOutcomeType.Challenge, FetchOutcomeType.WaitingRoom, FetchOutcomeType.Blocked, FetchOutcomeType.RateLimited,
        FetchOutcomeType.RobotsDisallowed, FetchOutcomeType.Restricted, FetchOutcomeType.LoginRequired,
    };

    /// <summary>Decides a source's state: needing attention, collecting, healthy or idle.</summary>
    /// <param name="runActive">Whether any of the source's runs is queued or running.</param>
    /// <param name="health">The source's host health; a pause in it is current.</param>
    /// <param name="lastPostFollowUpCapture">The source's newest collection or processing run.</param>
    /// <param name="sections">The source's sections.</param>
    /// <param name="stages">The source's available section stages (<see cref="ContentSourceSummaryRules.Stage"/>).</param>
    internal static ContentSourceCollectionStatus State(
        bool runActive,
        ContentSourceHealthModel health,
        ContentSourcePostFollowUpCaptureModel? lastPostFollowUpCapture,
        IEnumerable<ContentSourceSectionModel> sections,
        IEnumerable<ContentSourceStageSummaryModel> stages)
    {
        if (health.PausedUntil is not null)
            return ContentSourceCollectionStatus.NeedsAttention;
        if (runActive)
            return ContentSourceCollectionStatus.Collecting;
        if (health.ConsecutiveFailures >= AttentionFailures || lastPostFollowUpCapture?.Status == RunStatus.Failed
            || stages.Any(ContentSourceSummaryRules.IsAttentionNeeded))
            return ContentSourceCollectionStatus.NeedsAttention;

        return sections.Any(section => section.IsCollecting) ? ContentSourceCollectionStatus.Healthy : ContentSourceCollectionStatus.Idle;
    }

    /// <summary>Returns the first moment of the daily series, as UTC midnight.</summary>
    /// <param name="now">The clock's time.</param>
    internal static DateTimeOffset SeriesStart(DateTimeOffset now)
    {
        return new DateTimeOffset(DateOnly.FromDateTime(now.UtcDateTime).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero)
            .AddDays(-(PostQueryConstants.OverviewDays - 1));
    }

    /// <summary>Spreads counts by UTC day over the last <see cref="PostQueryConstants.OverviewDays"/> days.</summary>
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
    internal static bool IsCollecting(PipelineModel pipeline)
    {
        return pipeline.Status == PipelineStatus.Active && ContentSourceCollectionSelection.Automatic(pipeline).Any();
    }

    /// <summary>Returns the enabled schedule row of a work kind, or null when that work is off.</summary>
    /// <param name="pipeline">The pipeline.</param>
    /// <param name="kind">The work kind.</param>
    internal static ScheduleModel? Enabled(PipelineModel pipeline, WorkType kind)
    {
        return pipeline.Schedules.FirstOrDefault(schedule => schedule.Type == kind && schedule.IsEnabled);
    }

    /// <summary>Builds a host's health from its state and the source's last refusal; an ended pause is none.</summary>
    /// <param name="hostKey">The host key.</param>
    /// <param name="host">The host's stored state, or null when it has none yet.</param>
    /// <param name="refusal">The source's newest refused run.</param>
    /// <param name="now">The clock's time.</param>
    internal static ContentSourceHealthModel Health(
        string hostKey,
        HostState? host,
        ContentSourceRefusalModel? refusal,
        DateTimeOffset now)
    {
        var (pausedUntil, reason, _) = Pause(host?.PausedUntil, host?.PauseReason, host?.LanePausedUntil, host?.LaneReason, now);

        return new ContentSourceHealthModel
        {
            HostKey = hostKey,
            MinDelayMs = host?.MinDelayMs ?? ReadingPaceConstants.DefaultDelayMs,
            PausedUntil = pausedUntil,
            PauseReasonType = reason,
            ConsecutiveFailures = Math.Max(host?.Failures ?? 0, host?.LaneFailures ?? 0),
            LastRefusal = refusal,
        };
    }

    /// <summary>Picks the pause in force that lasts longest of a host's and a lane's; a tie is the host's.</summary>
    /// <param name="hostUntil">When the host's pause ends, or null without one.</param>
    /// <param name="hostReason">The host's stored pause reason.</param>
    /// <param name="laneUntil">When the lane's pause ends, or null without one.</param>
    /// <param name="laneChallenge">The challenge the lane stored.</param>
    /// <param name="now">The time a pause is judged against.</param>
    internal static (DateTimeOffset? Until, FetchOutcomeType? ReasonType, HostPauseScopeType? ScopeType) Pause(
        DateTimeOffset? hostUntil,
        string? hostReason,
        DateTimeOffset? laneUntil,
        string? laneChallenge,
        DateTimeOffset now)
    {
        if (hostUntil > now && !(laneUntil > hostUntil))
            return (hostUntil, HostOutcome(hostReason) ?? LaneOutcome(laneChallenge), HostPauseScopeType.Host);

        return laneUntil > now ? (laneUntil, LaneOutcome(laneChallenge) ?? HostOutcome(hostReason), HostPauseScopeType.Lane) : (null, null, null);
    }

    /// <summary>Reads the fetch outcome a host stored as its pause reason, in snake_case or the member name.</summary>
    private static FetchOutcomeType? HostOutcome(string? reason)
    {
        return SnakeCaseEnum<FetchOutcomeType>.ReadStored(reason);
    }

    /// <summary>Reads the outcome behind the kind a lane stored; a captcha or an interstitial is a challenge.</summary>
    private static FetchOutcomeType? LaneOutcome(string? challenge)
    {
        return challenge is null ? null
            : SnakeCaseEnum<ChallengeType>.ReadStored(challenge) switch
            {
                ChallengeType.WaitingRoom => FetchOutcomeType.WaitingRoom,
                ChallengeType.LoginWall => FetchOutcomeType.LoginRequired,
                ChallengeType.GeoBlock => FetchOutcomeType.Blocked,
                ChallengeType.LegalRestriction => FetchOutcomeType.Restricted,
                _ => FetchOutcomeType.Challenge,
            };
    }

    /// <summary>Represents a host's stored pace, pause and failures, with the worst of its lanes.</summary>
    /// <param name="MinDelayMs">The least gap between requests.</param>
    /// <param name="PausedUntil">The later of the host's pause and its Retry-After.</param>
    /// <param name="PauseReason">Why the host paused itself.</param>
    /// <param name="Failures">The host's failures in a row.</param>
    /// <param name="LanePausedUntil">The latest lane pause.</param>
    /// <param name="LaneReason">The challenge that paused that lane.</param>
    /// <param name="LaneFailures">The most failures in a row of any lane.</param>
    internal sealed record HostState(
        int MinDelayMs,
        DateTimeOffset? PausedUntil,
        string? PauseReason,
        int Failures,
        DateTimeOffset? LanePausedUntil,
        string? LaneReason,
        int LaneFailures);
}
