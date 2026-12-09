using System.Text.Json;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Holds the source summary's rules, so the module and its consumer fakes build a stage, its attention and the
/// activity window the same way.</summary>
/// <remarks><c>PostSourceOverviewBrokerConformance</c> ties the forms to these rules.</remarks>
public static class PostSourceSummaryRules
{
    /// <summary>Holds the UTC days the activity grid covers, today included: 53 weeks.</summary>
    public const int Days = 371;

    /// <summary>Holds the days back the runs needing attention are counted over.</summary>
    public const int AttentionDays = 7;

    /// <summary>Holds the host failures in a row from which they are danger rather than a warning.</summary>
    public const int DangerFailures = 3;

    /// <summary>Gets the statuses of a finished run: completed, partial, failed, cancelled and interrupted.</summary>
    public static IReadOnlySet<RunStatus> Finished { get; } = new HashSet<RunStatus>
    {
        RunStatus.Completed, RunStatus.Partial, RunStatus.Failed, RunStatus.Cancelled, RunStatus.Interrupted,
    };

    /// <summary>Gets the statuses of an active run: queued, running and paused.</summary>
    public static IReadOnlySet<RunStatus> Active { get; } = new HashSet<RunStatus> { RunStatus.Queued, RunStatus.Running, RunStatus.Paused };

    /// <summary>Returns the first UTC day the activity grid covers: <see cref="Days"/> − 1 days before today.</summary>
    /// <param name="now">The clock's time.</param>
    public static DateOnly FirstDay(DateTimeOffset now) => DateOnly.FromDateTime(now.UtcDateTime).AddDays(-(Days - 1));

    /// <summary>Tells whether a stage is turned off on its section; a disabled stage runs neither by schedule nor by hand, so
    /// the summary leaves it out.</summary>
    /// <param name="pipeline">The section's pipeline.</param>
    /// <param name="stage">The stage.</param>
    public static bool IsDisabled(PipelineModel pipeline, WorkType stage) =>
        pipeline.Schedules.Any(schedule => schedule.Type == stage && schedule.Stage?.IsDisabled == true);

    /// <summary>Returns the schedule row that drives a stage: enabled, not manual and not disabled; null when only a person
    /// starts it.</summary>
    /// <param name="pipeline">The section's pipeline.</param>
    /// <param name="stage">The stage.</param>
    public static ScheduleModel? Driving(PipelineModel pipeline, WorkType stage) => pipeline.Schedules.FirstOrDefault(schedule =>
        schedule.Type == stage && schedule.IsEnabled && schedule.ModeType != ScheduleModeType.Manual && schedule.Stage?.IsDisabled != true);

    /// <summary>Builds an available stage from its schedule, its runs and its waiting items.</summary>
    /// <param name="pipeline">The section's pipeline.</param>
    /// <param name="stage">The stage.</param>
    /// <param name="lastRun">The stage's newest finished run.</param>
    /// <param name="activeRun">The stage's queued, running or paused run.</param>
    /// <param name="pending">The section's discovered items queued for a details capture; kept for the Post FollowUp Capture stage only.</param>
    /// <param name="failed">The section's discovered items whose details capture failed, the parked ones included; kept for
    /// the Post FollowUp Capture stage only.</param>
    /// <param name="now">The clock's time.</param>
    public static PostSourceStageSummaryModel Stage(PipelineModel pipeline, WorkType stage, PostSourcePostFollowUpCaptureModel? lastRun,
        PostSourcePostFollowUpCaptureModel? activeRun, long? pending, long? failed, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(pipeline);

        var schedule = Driving(pipeline, stage);
        var every = schedule?.Every;
        var due = schedule?.NextDueAtUtc;
        return new PostSourceStageSummaryModel
        {
            Type = stage,
            ModeType = schedule is null ? PostSourceStageModeType.OnDemand : PostSourceStageModeType.Scheduled,
            Every = every,
            LastRun = lastRun,
            ActiveRun = activeRun,
            NextDueAt = due,
            IsOverdue = every is { } interval && due is { } next && now - next > interval,
            Pending = stage == WorkType.PostFollowUpCapture ? pending ?? 0 : null,
            Failed = stage == WorkType.PostFollowUpCapture ? failed ?? 0 : null,
        };
    }

    /// <summary>Returns a stage's discovered items waiting for a details capture, queued and failed together: the
    /// <see cref="PostSourceAttentionType.Backlog"/> item's count; 0 on a stage that counts none.</summary>
    /// <param name="stage">The stage, as <see cref="Stage"/> built it.</param>
    public static long Backlog(PostSourceStageSummaryModel stage)
    {
        ArgumentNullException.ThrowIfNull(stage);

        return (stage.Pending ?? 0) + (stage.Failed ?? 0);
    }

    /// <summary>Tells whether a stage's newest finished run failed, the danger <see cref="PostSourceAttentionType.StageFailed"/>
    /// item; a cancelled or interrupted run resolves itself and does not count.</summary>
    /// <param name="stage">The stage, as <see cref="Stage"/> built it.</param>
    public static bool HasFailed(PostSourceStageSummaryModel stage)
    {
        ArgumentNullException.ThrowIfNull(stage);

        return stage.LastRun?.Status == RunStatus.Failed;
    }

    /// <summary>Tells whether a stage makes its source need attention: its newest finished run failed
    /// (<see cref="HasFailed"/>), the <see cref="PostSourceAttentionType.StageFailed"/> item. A late schedule does not count;
    /// the console's header shows it. The overview's <see cref="PostSourceOverviewModel.Status"/> weighs it, so the two reads
    /// agree.</summary>
    /// <param name="stage">The stage, as <see cref="Stage"/> built it.</param>
    public static bool IsAttentionNeeded(PostSourceStageSummaryModel stage) => HasFailed(stage);

    /// <summary>Finds what on a source needs the operator, most severe first, then newest <c>at</c> first (an item without
    /// one last); items that tie keep the order found: each section's stages, then the source's host and runs.</summary>
    /// <param name="sections">The summary's sections.</param>
    /// <param name="health">The source's host health.</param>
    /// <param name="lastSuccessfulPostFollowUpCapture">The source's newest completed or partial details run
    /// (<see cref="PostSourceOverviewModel.LastSuccessfulPostFollowUpCapture"/>).</param>
    /// <param name="runsNeedingAttention">The source's runs that finished in the last <see cref="AttentionDays"/> days and
    /// need attention (<see cref="RunAttention.IsMatch"/>).</param>
    /// <param name="lastNeedingAttentionAt">When the newest of those runs finished.</param>
    /// <param name="now">The clock's time.</param>
    /// <returns>The items: <list type="bullet">
    /// <item><see cref="PostSourceAttentionType.StageFailed"/> — a stage's last run failed (danger); <c>at</c> is when it
    /// finished. A cancelled or interrupted run raises none, nor does a late schedule.</item>
    /// <item><see cref="PostSourceAttentionType.Backlog"/> — a Post FollowUp Capture stage has items waiting, queued or failed
    /// (<see cref="Backlog"/>), and its last run is not completed or partial (warning); <c>count</c> is those items,
    /// <c>at</c> the last run's.</item>
    /// <item><see cref="PostSourceAttentionType.ConsecutiveFailures"/> — the host failed in a row: a warning from 1, danger from
    /// <see cref="DangerFailures"/>; <c>count</c> is the failures.</item>
    /// <item><see cref="PostSourceAttentionType.HostPaused"/> — the host is paused (warning); <c>reason</c> is its pause reason.</item>
    /// <item><see cref="PostSourceAttentionType.Refusal"/> — the last refusal is newer than the last successful Post FollowUp Capture, or there
    /// is none (danger); <c>at</c> is the refusal's, <c>reason</c> its fetch outcome.</item>
    /// <item><see cref="PostSourceAttentionType.RunsNeedAttention"/> — runs needing attention in the last
    /// <see cref="AttentionDays"/> days (warning); <c>count</c> and the newest one's <c>at</c>.</item>
    /// </list></returns>
    public static IReadOnlyList<PostSourceAttentionModel> Attention(IEnumerable<PostSourceSummarySectionModel> sections, PostSourceHealthModel health,
        PostSourcePostFollowUpCaptureModel? lastSuccessfulPostFollowUpCapture, int runsNeedingAttention, DateTimeOffset? lastNeedingAttentionAt, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(sections);
        ArgumentNullException.ThrowIfNull(health);

        var found = new List<PostSourceAttentionModel>();
        foreach (var section in sections)
        {
            foreach (var stage in section.Stages)
            {
                if (HasFailed(stage))
                    found.Add(new PostSourceAttentionModel
                    {
                        Type = PostSourceAttentionType.StageFailed, SeverityLevel = PostSourceAttentionSeverityLevel.Danger,
                        PipelineId = section.PipelineId, StageType = stage.Type, At = stage.LastRun!.At,
                    });
                if (stage.Type == WorkType.PostFollowUpCapture && Backlog(stage) is > 0 and var waiting
                    && stage.LastRun?.Status is not (RunStatus.Completed or RunStatus.Partial))
                    found.Add(new PostSourceAttentionModel
                    {
                        Type = PostSourceAttentionType.Backlog, SeverityLevel = PostSourceAttentionSeverityLevel.Warning,
                        PipelineId = section.PipelineId, StageType = stage.Type, At = stage.LastRun?.At,
                        Count = (int)Math.Min(waiting, int.MaxValue),
                    });
            }
        }

        if (health.ConsecutiveFailures > 0)
            found.Add(new PostSourceAttentionModel
            {
                Type = PostSourceAttentionType.ConsecutiveFailures,
                SeverityLevel = health.ConsecutiveFailures >= DangerFailures ? PostSourceAttentionSeverityLevel.Danger : PostSourceAttentionSeverityLevel.Warning,
                Count = health.ConsecutiveFailures,
            });
        if (health.PausedUntil is { } until && until > now)
            found.Add(new PostSourceAttentionModel
            {
                Type = PostSourceAttentionType.HostPaused, SeverityLevel = PostSourceAttentionSeverityLevel.Warning, ReasonType = health.PauseReasonType,
            });
        if (health.LastRefusal is { } refusal && (lastSuccessfulPostFollowUpCapture is null || refusal.At > lastSuccessfulPostFollowUpCapture.At))
            found.Add(new PostSourceAttentionModel
            {
                Type = PostSourceAttentionType.Refusal, SeverityLevel = PostSourceAttentionSeverityLevel.Danger, At = refusal.At,
                ReasonType = refusal.OutcomeType,
            });
        if (runsNeedingAttention > 0)
            found.Add(new PostSourceAttentionModel
            {
                Type = PostSourceAttentionType.RunsNeedAttention, SeverityLevel = PostSourceAttentionSeverityLevel.Warning,
                At = lastNeedingAttentionAt, Count = runsNeedingAttention,
            });

        return [.. found.OrderByDescending(item => item.SeverityLevel).ThenBy(item => item.At is null).ThenByDescending(item => item.At)];
    }
}
