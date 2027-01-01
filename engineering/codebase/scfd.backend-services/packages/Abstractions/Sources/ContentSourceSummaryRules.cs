using System.Text.Json;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Runs;

namespace WoD.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Holds the source summary's rules, shared by the module and its consumer fakes.</summary>
/// <remarks><c>ContentSourceOverviewBrokerConformance</c> ties the forms to these rules.</remarks>
public static class ContentSourceSummaryRules
{
    /// <summary>Holds the UTC days the activity grid covers, today included: 53 weeks.</summary>
    public const int Days = 371;

    /// <summary>Holds the days back the runs needing attention are counted over.</summary>
    public const int AttentionDays = 7;

    /// <summary>Holds the host failures in a row from which they are danger rather than a warning.</summary>
    public const int DangerFailures = 3;

    /// <summary>Gets the statuses of a finished run.</summary>
    public static IReadOnlySet<RunStatus> Finished { get; } = new HashSet<RunStatus>
    {
        RunStatus.Completed, RunStatus.Partial, RunStatus.Failed, RunStatus.Cancelled, RunStatus.Interrupted,
    };

    /// <summary>Gets the statuses of an active run.</summary>
    public static IReadOnlySet<RunStatus> Active { get; } = new HashSet<RunStatus> { RunStatus.Queued, RunStatus.Running, RunStatus.Paused };

    /// <summary>Returns the first UTC day the activity grid covers: <see cref="Days"/> − 1 days before today.</summary>
    /// <param name="now">The clock's time.</param>
    public static DateOnly FirstDay(DateTimeOffset now)
    {
        return DateOnly.FromDateTime(now.UtcDateTime).AddDays(-(Days - 1));
    }

    /// <summary>Tells whether a stage is turned off on its section.</summary>
    /// <param name="pipeline">The section's pipeline.</param>
    /// <param name="stage">The stage.</param>
    public static bool IsDisabled(PipelineModel pipeline, WorkType stage)
    {
        return pipeline.Schedules.Any(schedule => schedule.Type == stage && schedule.Stage?.IsDisabled == true);
    }

    /// <summary>Returns the schedule row that drives a stage; null when only a person starts it.</summary>
    /// <param name="pipeline">The section's pipeline.</param>
    /// <param name="stage">The stage.</param>
    public static ScheduleModel? Driving(PipelineModel pipeline, WorkType stage)
    {
        return pipeline.Schedules.FirstOrDefault(schedule =>
            schedule.Type == stage && schedule.IsEnabled && schedule.ModeType != ScheduleModeType.Manual && schedule.Stage?.IsDisabled != true);
    }

    /// <summary>Builds an available stage from its schedule, its runs and its waiting items.</summary>
    /// <param name="pipeline">The section's pipeline.</param>
    /// <param name="stage">The stage.</param>
    /// <param name="lastRun">The stage's newest finished run.</param>
    /// <param name="activeRun">The stage's queued, running or paused run.</param>
    /// <param name="pending">The section's discovered items queued for a details capture.</param>
    /// <param name="failed">The section's discovered items whose details capture failed, parked ones included.</param>
    /// <param name="now">The clock's time.</param>
    public static ContentSourceStageSummaryModel Stage(
        PipelineModel pipeline,
        WorkType stage,
        ContentSourcePostFollowUpCaptureModel? lastRun,
        ContentSourcePostFollowUpCaptureModel? activeRun,
        long? pending,
        long? failed,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(pipeline);

        var schedule = Driving(pipeline, stage);
        var every = schedule?.Every;
        var due = schedule?.NextDueAtUtc;
        return new ContentSourceStageSummaryModel
        {
            Type = stage,
            ModeType = schedule is null ? ContentSourceStageModeType.OnDemand : ContentSourceStageModeType.Scheduled,
            Every = every,
            LastRun = lastRun,
            ActiveRun = activeRun,
            NextDueAt = due,
            IsOverdue = every is { } interval && due is { } next && now - next > interval,
            Pending = stage == WorkType.PostFollowUpCapture ? pending ?? 0 : null,
            Failed = stage == WorkType.PostFollowUpCapture ? failed ?? 0 : null,
        };
    }

    /// <summary>Returns a stage's items awaiting a details capture, queued or failed; 0 if it counts none.</summary>
    /// <param name="stage">The stage, as <see cref="Stage"/> built it.</param>
    public static long Backlog(ContentSourceStageSummaryModel stage)
    {
        ArgumentNullException.ThrowIfNull(stage);

        return (stage.Pending ?? 0) + (stage.Failed ?? 0);
    }

    /// <summary>Tells whether a stage's newest finished run failed.</summary>
    /// <param name="stage">The stage, as <see cref="Stage"/> built it.</param>
    public static bool HasFailed(ContentSourceStageSummaryModel stage)
    {
        ArgumentNullException.ThrowIfNull(stage);

        return stage.LastRun?.Status == RunStatus.Failed;
    }

    /// <summary>Tells whether a stage makes its source need attention, as <see cref="HasFailed"/> decides.</summary>
    /// <param name="stage">The stage, as <see cref="Stage"/> built it.</param>
    public static bool IsAttentionNeeded(ContentSourceStageSummaryModel stage)
    {
        return HasFailed(stage);
    }

    /// <summary>Finds what on a source needs the operator, most severe first, then newest first.</summary>
    /// <param name="sections">The summary's sections.</param>
    /// <param name="health">The source's host health.</param>
    /// <param name="lastSuccessfulPostFollowUpCapture">The source's newest completed or partial details run.</param>
    /// <param name="runsNeedingAttention">Runs needing attention in the last <see cref="AttentionDays"/> days.</param>
    /// <param name="lastNeedingAttentionAt">When the newest of those runs finished.</param>
    /// <param name="now">The clock's time.</param>
    /// <returns>The items, one per problem found.</returns>
    public static IReadOnlyList<ContentSourceAttentionModel> Attention(
        IEnumerable<ContentSourceSummarySectionModel> sections,
        ContentSourceHealthModel health,
        ContentSourcePostFollowUpCaptureModel? lastSuccessfulPostFollowUpCapture,
        int runsNeedingAttention,
        DateTimeOffset? lastNeedingAttentionAt,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(sections);
        ArgumentNullException.ThrowIfNull(health);

        var found = new List<ContentSourceAttentionModel>();
        foreach (var section in sections)
        {
            foreach (var stage in section.Stages)
            {
                if (HasFailed(stage))
                    found.Add(new ContentSourceAttentionModel
                    {
                        Type = ContentSourceAttentionType.StageFailed, SeverityLevel = ContentSourceAttentionSeverityLevel.Danger,
                        PipelineId = section.PipelineId, StageType = stage.Type, At = stage.LastRun!.At,
                    });
                if (stage.Type == WorkType.PostFollowUpCapture && Backlog(stage) is > 0 and var waiting
                    && stage.LastRun?.Status is not (RunStatus.Completed or RunStatus.Partial))
                    found.Add(new ContentSourceAttentionModel
                    {
                        Type = ContentSourceAttentionType.Backlog, SeverityLevel = ContentSourceAttentionSeverityLevel.Warning,
                        PipelineId = section.PipelineId, StageType = stage.Type, At = stage.LastRun?.At,
                        Count = (int)Math.Min(waiting, int.MaxValue),
                    });
            }
        }

        if (health.ConsecutiveFailures > 0)
            found.Add(new ContentSourceAttentionModel
            {
                Type = ContentSourceAttentionType.ConsecutiveFailures,
                SeverityLevel = health.ConsecutiveFailures >= DangerFailures ? ContentSourceAttentionSeverityLevel.Danger : ContentSourceAttentionSeverityLevel.Warning,
                Count = health.ConsecutiveFailures,
            });
        if (health.PausedUntil is { } until && until > now)
            found.Add(new ContentSourceAttentionModel
            {
                Type = ContentSourceAttentionType.HostPaused, SeverityLevel = ContentSourceAttentionSeverityLevel.Warning, ReasonType = health.PauseReasonType,
            });
        if (health.LastRefusal is { } refusal && (lastSuccessfulPostFollowUpCapture is null || refusal.At > lastSuccessfulPostFollowUpCapture.At))
            found.Add(new ContentSourceAttentionModel
            {
                Type = ContentSourceAttentionType.Refusal, SeverityLevel = ContentSourceAttentionSeverityLevel.Danger, At = refusal.At,
                ReasonType = refusal.OutcomeType,
            });
        if (runsNeedingAttention > 0)
            found.Add(new ContentSourceAttentionModel
            {
                Type = ContentSourceAttentionType.RunsNeedAttention, SeverityLevel = ContentSourceAttentionSeverityLevel.Warning,
                At = lastNeedingAttentionAt, Count = runsNeedingAttention,
            });

        return [.. found.OrderByDescending(item => item.SeverityLevel).ThenBy(item => item.At is null).ThenByDescending(item => item.At)];
    }
}
