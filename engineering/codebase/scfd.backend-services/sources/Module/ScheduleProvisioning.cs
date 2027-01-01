using WoD.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module;

internal static class ScheduleProvisioning
{
    /// <summary>Lists the capture and check rows of a planned pipeline that its plan declares, as if turned on.</summary>
    /// <remarks>A row the plan dropped is left out, whatever cadence an operator gave it, so setup never turns it on.</remarks>
    /// <param name="pipeline">The planned pipeline.</param>
    /// <param name="contentSourceKey">The key of the pipeline's source.</param>
    /// <param name="plans">The host's pipeline plans.</param>
    internal static List<ScheduleDeclaration> Planned(
        PipelineModel pipeline,
        string contentSourceKey,
        IEnumerable<PipelinePlanDeclaration> plans)
    {
        var declared = plans.Where(plan => plan.ContentSourceKey.Value == contentSourceKey).SelectMany(plan => plan.Targets)
            .Where(target => target.Key == pipeline.TargetKey).SelectMany(target => target.Operations)
            .Select(operation => operation.Type).ToHashSet();

        return
        [
            .. pipeline.Schedules.Where(row => row.Type is WorkType.Capture or WorkType.Check && row.ModeType != ScheduleModeType.Manual
                    && declared.Contains(row.Type))
                .Select(row => new ScheduleDeclaration
                {
                    Type = row.Type, ModeType = row.ModeType, Every = row.Every, MaxEvery = row.MaxEvery, Cron = row.Cron,
                    TimeZone = row.TimeZone, Window = row.Window, IsEnabled = true, Stage = row.Stage,
                }),
        ];
    }

    /// <summary>Lists the requested schedules an operator turned off, which setup leaves off.</summary>
    /// <param name="pipeline">The pipeline.</param>
    /// <param name="requested">The schedules setup was asked to turn on.</param>
    internal static IReadOnlyList<WorkType> LeftOff(PipelineModel pipeline, IReadOnlyList<ScheduleDeclaration> requested)
    {
        return
        [
            .. pipeline.Schedules.Where(row => row.TurnedOffAtUtc is not null && requested.Any(item => item.IsEnabled && item.Type == row.Type))
                .Select(row => row.Type),
        ];
    }
}
