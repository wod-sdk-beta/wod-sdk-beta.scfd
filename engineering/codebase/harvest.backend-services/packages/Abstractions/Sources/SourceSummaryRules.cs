using System.Text.Json;
using WoW.Two.Sdk.Beta.Be.Harvest.Pipelines;
using WoW.Two.Sdk.Beta.Be.Harvest.Runs;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Sources;

/// <summary>Holds the source summary's rules, so the module and its consumer fakes build a stage, its attention and the
/// activity window the same way.</summary>
/// <remarks><c>SourceOverviewBrokerConformance</c> ties the forms to these rules.</remarks>
public static class SourceSummaryRules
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
    public static bool IsDisabled(PipelineModel pipeline, WorkKind stage) =>
        pipeline.Schedules.Any(schedule => schedule.Kind == stage && schedule.Stage?.Disabled == true);

    /// <summary>Returns the schedule row that drives a stage: enabled, not manual and not disabled; null when only a person
    /// starts it.</summary>
    /// <param name="pipeline">The section's pipeline.</param>
    /// <param name="stage">The stage.</param>
    public static ScheduleModel? Driving(PipelineModel pipeline, WorkKind stage) => pipeline.Schedules.FirstOrDefault(schedule =>
        schedule.Kind == stage && schedule.Enabled && schedule.Mode != ScheduleMode.Manual && schedule.Stage?.Disabled != true);

    /// <summary>Builds an available stage from its schedule, its runs and its waiting items.</summary>
    /// <param name="pipeline">The section's pipeline.</param>
    /// <param name="stage">The stage.</param>
    /// <param name="lastRun">The stage's newest finished run.</param>
    /// <param name="activeRun">The stage's queued, running or paused run.</param>
    /// <param name="pending">The section's discovered items waiting for a details capture; kept for the harvest stage only.</param>
    /// <param name="now">The clock's time.</param>
    public static SourceStageSummaryModel Stage(PipelineModel pipeline, WorkKind stage, SourceHarvestModel? lastRun,
        SourceHarvestModel? activeRun, long? pending, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(pipeline);

        var schedule = Driving(pipeline, stage);
        var every = schedule?.Every;
        var due = schedule?.NextDueAtUtc;
        return new SourceStageSummaryModel
        {
            Kind = stage,
            Mode = schedule is null ? SourceStageMode.OnDemand : SourceStageMode.Scheduled,
            Every = every,
            LastRun = lastRun,
            ActiveRun = activeRun,
            NextDueAt = due,
            Overdue = every is { } interval && due is { } next && now - next > interval,
            Pending = stage == WorkKind.Harvest ? pending ?? 0 : null,
        };
    }

    /// <summary>Tells whether a stage's newest finished run failed, the danger <see cref="SourceAttentionKind.StageFailed"/>
    /// item; a cancelled or interrupted run is a warning only and does not count.</summary>
    /// <param name="stage">The stage, as <see cref="Stage"/> built it.</param>
    public static bool HasFailed(SourceStageSummaryModel stage)
    {
        ArgumentNullException.ThrowIfNull(stage);

        return stage.LastRun?.Status == RunStatus.Failed;
    }

    /// <summary>Tells whether a stage makes its source need attention: its newest finished run failed
    /// (<see cref="HasFailed"/>) or it is <see cref="SourceStageSummaryModel.Overdue"/> — the danger
    /// <see cref="SourceAttentionKind.StageFailed"/> and the <see cref="SourceAttentionKind.StageOverdue"/> items. The
    /// overview's <see cref="SourceOverviewModel.State"/> weighs it, so the two reads agree.</summary>
    /// <param name="stage">The stage, as <see cref="Stage"/> built it.</param>
    public static bool NeedsAttention(SourceStageSummaryModel stage) => HasFailed(stage) || stage.Overdue;

    /// <summary>Finds what on a source needs the operator, most severe first, then newest <c>at</c> first (an item without
    /// one last); items that tie keep the order found: each section's stages, then the source's host and runs.</summary>
    /// <param name="sections">The summary's sections.</param>
    /// <param name="health">The source's host health.</param>
    /// <param name="lastSuccessfulHarvest">The source's newest completed or partial details run
    /// (<see cref="SourceOverviewModel.LastSuccessfulHarvest"/>).</param>
    /// <param name="runsNeedingAttention">The source's runs that finished in the last <see cref="AttentionDays"/> days and
    /// need attention (<see cref="RunAttention.Matches"/>).</param>
    /// <param name="lastNeedingAttentionAt">When the newest of those runs finished.</param>
    /// <param name="now">The clock's time.</param>
    /// <returns>The items: <list type="bullet">
    /// <item><see cref="SourceAttentionKind.StageFailed"/> — a stage's last run failed (danger) or was cancelled or
    /// interrupted (warning); <c>at</c> is when it finished.</item>
    /// <item><see cref="SourceAttentionKind.StageOverdue"/> — a scheduled stage is overdue (warning); <c>at</c> is its due time.</item>
    /// <item><see cref="SourceAttentionKind.Backlog"/> — a harvest stage has pending items and its last run is not completed
    /// or partial (warning); <c>count</c> is the pending items, <c>at</c> the last run's.</item>
    /// <item><see cref="SourceAttentionKind.ConsecutiveFailures"/> — the host failed in a row: a warning from 1, danger from
    /// <see cref="DangerFailures"/>; <c>count</c> is the failures.</item>
    /// <item><see cref="SourceAttentionKind.HostPaused"/> — the host is paused (warning); <c>reason</c> is its pause reason.</item>
    /// <item><see cref="SourceAttentionKind.Refusal"/> — the last refusal is newer than the last successful harvest, or there
    /// is none (danger); <c>at</c> is the refusal's, <c>reason</c> its fetch outcome.</item>
    /// <item><see cref="SourceAttentionKind.RunsNeedAttention"/> — runs needing attention in the last
    /// <see cref="AttentionDays"/> days (warning); <c>count</c> and the newest one's <c>at</c>.</item>
    /// </list></returns>
    public static IReadOnlyList<SourceAttentionModel> Attention(IEnumerable<SourceSummarySectionModel> sections, SourceHealthModel health,
        SourceHarvestModel? lastSuccessfulHarvest, int runsNeedingAttention, DateTimeOffset? lastNeedingAttentionAt, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(sections);
        ArgumentNullException.ThrowIfNull(health);

        var found = new List<SourceAttentionModel>();
        foreach (var section in sections)
        {
            foreach (var stage in section.Stages)
            {
                if (stage.LastRun is { Status: RunStatus.Failed or RunStatus.Cancelled or RunStatus.Interrupted } last)
                    found.Add(new SourceAttentionModel
                    {
                        Kind = SourceAttentionKind.StageFailed,
                        Severity = HasFailed(stage) ? SourceAttentionSeverity.Danger : SourceAttentionSeverity.Warning,
                        PipelineId = section.PipelineId, StageKind = stage.Kind, At = last.At,
                    });
                if (stage.Overdue)
                    found.Add(new SourceAttentionModel
                    {
                        Kind = SourceAttentionKind.StageOverdue, Severity = SourceAttentionSeverity.Warning,
                        PipelineId = section.PipelineId, StageKind = stage.Kind, At = stage.NextDueAt,
                    });
                if (stage.Kind == WorkKind.Harvest && stage.Pending is > 0 and var pending
                    && stage.LastRun?.Status is not (RunStatus.Completed or RunStatus.Partial))
                    found.Add(new SourceAttentionModel
                    {
                        Kind = SourceAttentionKind.Backlog, Severity = SourceAttentionSeverity.Warning,
                        PipelineId = section.PipelineId, StageKind = stage.Kind, At = stage.LastRun?.At,
                        Count = (int)Math.Min(pending, int.MaxValue),
                    });
            }
        }

        if (health.ConsecutiveFailures > 0)
            found.Add(new SourceAttentionModel
            {
                Kind = SourceAttentionKind.ConsecutiveFailures,
                Severity = health.ConsecutiveFailures >= DangerFailures ? SourceAttentionSeverity.Danger : SourceAttentionSeverity.Warning,
                Count = health.ConsecutiveFailures,
            });
        if (health.PausedUntil is { } until && until > now)
            found.Add(new SourceAttentionModel
            {
                Kind = SourceAttentionKind.HostPaused, Severity = SourceAttentionSeverity.Warning, Reason = health.PauseReason,
            });
        if (health.LastRefusal is { } refusal && (lastSuccessfulHarvest is null || refusal.At > lastSuccessfulHarvest.At))
            found.Add(new SourceAttentionModel
            {
                Kind = SourceAttentionKind.Refusal, Severity = SourceAttentionSeverity.Danger, At = refusal.At,
                Reason = JsonNamingPolicy.CamelCase.ConvertName(refusal.Outcome.ToString()),
            });
        if (runsNeedingAttention > 0)
            found.Add(new SourceAttentionModel
            {
                Kind = SourceAttentionKind.RunsNeedAttention, Severity = SourceAttentionSeverity.Warning,
                At = lastNeedingAttentionAt, Count = runsNeedingAttention,
            });

        return [.. found.OrderByDescending(item => item.Severity).ThenBy(item => item.At is null).ThenByDescending(item => item.At)];
    }
}
