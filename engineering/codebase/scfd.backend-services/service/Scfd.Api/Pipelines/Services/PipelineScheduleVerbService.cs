using Scfd.Api.Configurations;
using Scfd.Api.Pipelines.Formatters;
using Scfd.Api.Pipelines.Models;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;

namespace Scfd.Api.Pipelines.Services;

/// <summary>Answers the <c>pipelines</c> commands on schedules: schedule and auto-off.</summary>
internal static class PipelineScheduleVerbService
{
    internal static async Task<object> ScheduleAsync(
        IRegistrationBroker registry,
        PipelineStages stages,
        IPipelineScheduleService schedules,
        PipelinesRequest request,
        TextWriter error,
        CancellationToken ct)
    {
        var pipelineId = request.Pipeline!.Value;
        var kind = request.Type!.Value;

        if (request.Every is { } every && every < PipelineConstants.MinIntervalFor(kind))
            throw new VerbRefusal(kind == WorkType.PostFollowUpCapture
                ? $"--every must be at least {PipelineConstants.MinPostFollowUpCaptureInterval.TotalSeconds:0} seconds."
                : $"--every must be at least {PipelineConstants.MinInterval.TotalMinutes:0} minutes.");

        var pipeline = (await registry.GetPipelineAsync(pipelineId, ct)).ValueOrRefuse();

        if (request.Every is null && request.Cron is null && pipeline.Schedules.All(schedule => schedule.Type != kind))
            throw new VerbRefusal($"Pipeline {pipelineId:D} has no {SnakeCaseEnum<WorkType>.ToText(kind)} schedule "
                + $"to turn {(request.IsOff ? "off" : "on")}; give --every or --cron.");

        if (kind is WorkType.PostPreviewCapture or WorkType.PostFollowUpCapture)
            await SaveStageAsync(registry, stages, pipeline, kind, request, ct);
        else if (await schedules.ChangeAsync(pipelineId, kind, row => Apply(row, request), ct) is Result.Failure { Error: var refused })
            throw new VerbRefusal(refused.Message);

        var saved = (await registry.GetPipelineAsync(pipelineId, ct)).ValueOrRefuse();
        string cleared = pipeline.AutoOff is not null && saved.AutoOff is null
            ? "; the automatic turn-off is cleared and its failed-run count starts again" : "";
        var row = saved.Schedules.FirstOrDefault(schedule => schedule.Type == kind);
        string tuning = row is { Stage: { } stage } && kind is WorkType.PostPreviewCapture or WorkType.PostFollowUpCapture
            ? ", " + Settings(kind, stage) : "";
        string cadence = row is null ? "is saved" : Cadence(row) + (row.IsEnabled ? "" : ", off");
        await error.WriteLineAsync($"{SnakeCaseEnum<WorkType>.ToText(kind)} of pipeline {pipelineId:D} {cadence}{tuning}{cleared}");

        return new { pipelineId, schedules = saved.Schedules.OrderBy(schedule => schedule.Type).Select(Describe).ToArray() };
    }

    /// <summary>Spells a row's cadence for the report line, such as <c>runs every 1h</c>.</summary>
    private static string Cadence(ScheduleModel schedule)
    {
        return schedule switch
        {
            { ModeType: ScheduleModeType.Cron } => $"runs on cron '{schedule.Cron}' in {schedule.TimeZone}",
            { ModeType: ScheduleModeType.Adaptive, Every: { } least, MaxEvery: { } most } =>
                $"runs every {PipelineDurationFormatter.Format(least)} to {PipelineDurationFormatter.Format(most)}",
            { ModeType: not ScheduleModeType.Manual, Every: { } every } => $"runs every {PipelineDurationFormatter.Format(every)}",
            _ => "runs only when queued",
        };
    }

    /// <summary>Applies the request's cadence and switch to a schedule row.</summary>
    private static ScheduleDeclaration Apply(ScheduleDeclaration row, PipelinesRequest request)
    {
        var cadence = request switch
        {
            { Every: { } every } => row with { ModeType = ScheduleModeType.Interval, Every = every, MaxEvery = null, Cron = null },
            { Cron: { } cron } => row with { ModeType = ScheduleModeType.Cron, Every = null, MaxEvery = null, Cron = cron, TimeZone = request.TimeZone ?? row.TimeZone },
            _ => row,
        };

        return cadence with { IsEnabled = !request.IsOff };
    }

    /// <summary>Sets a stage row as <c>PUT api/pipelines/{id}/stages</c> does, touching no other row.</summary>
    private static async Task SaveStageAsync(
        IRegistrationBroker registry,
        PipelineStages stages,
        PipelineModel pipeline,
        WorkType kind,
        PipelinesRequest request,
        CancellationToken ct)
    {
        bool isOff = request.IsOff;

        if (!isOff && pipeline.Schedules.FirstOrDefault(schedule => schedule.Type == WorkType.Capture) is { IsEnabled: true, ModeType: not ScheduleModeType.Manual })
            throw new VerbRefusal($"Pipeline {pipeline.Id:D} has an enabled capture schedule, and a section runs either capture or the Post Preview Capture and "
                + $"Post FollowUp Capture stages; run `pipelines schedule --pipeline {pipeline.Id:D} --kind capture --off` first.");

        var source = (await registry.GetContentSourceAsync(pipeline.ContentSourceId, ct)).ValueOrRefuse();
        var stored = pipeline.Schedules.FirstOrDefault(schedule => schedule.Type == kind);
        var current = stored?.Stage ?? DefaultStage(pipeline, kind);
        // An omitted flag keeps the stored value; the stage is saved whole, as PUT api/pipelines/{id}/stages saves it.
        var tuned = current with
        {
            BatchSize = request.Batch ?? current.BatchSize,
            WalkType = request.WalkType ?? current.WalkType,
            GapMs = request.HasHostGap ? null : request.GapMs ?? current.GapMs,
            Parallel = request.Parallel ?? current.Parallel,
        };
        var stage = Apply(stored?.ToDeclaration() ?? new ScheduleDeclaration { Type = kind, ModeType = ScheduleModeType.Interval }, request)
            with { Stage = tuned };
        (await stages.SaveAsync(pipeline, source, stage, seedOnly: false, ct)).ValueOrRefuse();
    }

    /// <summary>Gives a stage with no stored row the batch a run of it would use.</summary>
    private static PipelineStageOptions DefaultStage(PipelineModel pipeline, WorkType kind)
    {
        return new()
        {
            BatchSize = kind == WorkType.PostFollowUpCapture
                ? Math.Min(pipeline.Limits.MaxItems ?? 50, PipelineConstants.MaxPostFollowUpCaptureBatch) : pipeline.Limits.MaxPages ?? 10,
        };
    }

    /// <summary>Spells a stage's tuning for the report line.</summary>
    private static string Settings(WorkType kind, PipelineStageOptions stage)
    {
        string gap = stage.GapMs is { } ms ? $"{ms} ms" : "host pace";
        return kind == WorkType.PostPreviewCapture
            ? $"walk {SnakeCaseEnum<DiscoveryWalkType>.ToText(stage.WalkType ?? DiscoveryWalkType.Resume)}, gap {gap}"
            : $"batch {stage.BatchSize}, gap {gap}, parallel {stage.Parallel ?? 1}";
    }

    internal static async Task<object> AutoOffAsync(
        PipelineAutoOff autoOff,
        PipelinesRequest request,
        TextWriter error,
        CancellationToken ct)
    {
        var pipelineId = request.Pipeline!.Value;
        var state = (await autoOff.SetAfterAsync(pipelineId, request.After, ct)).ValueOrRefuse();
        string origin = state.IsFromDefault ? " (host default)" : "";
        await error.WriteLineAsync(state.After == 0
            ? $"pipeline {pipelineId:D} never turns its collecting schedules off{origin}; {state.Failures} so far"
            : $"pipeline {pipelineId:D} turns its collecting schedules off after {state.After} failed runs in a row{origin}; {state.Failures} so far");

        return new { pipelineId, autoOff = DescribeAutoOff(state) };
    }

    internal static object DescribeAutoOff(PipelineAutoOffState state)
    {
        return new
        {
            after = state.After, isFromDefault = state.IsFromDefault, failures = state.Failures,
            off = state.Off is { } off
                ? new
                {
                    atUtc = off.AtUtc, runId = off.RunId, failures = off.Failures,
                    reasonType = off.ReasonType is { } outcome ? EnumNameMapper<FetchOutcomeType>.ToLabel(outcome, CaseStyle.Camel) : null,
                }
                : null,
        };
    }

    internal static object Describe(ScheduleModel schedule)
    {
        return new
        {
            type = SnakeCaseEnum<WorkType>.ToText(schedule.Type), modeType = SnakeCaseEnum<ScheduleModeType>.ToText(schedule.ModeType),
            every = schedule.Every is { } every ? PipelineDurationFormatter.Format(every) : null,
            cron = schedule.Cron, timeZone = schedule.TimeZone, isEnabled = schedule.IsEnabled, nextDueAtUtc = schedule.NextDueAtUtc,
            stage = schedule.Type is WorkType.PostPreviewCapture or WorkType.PostFollowUpCapture or WorkType.PostContentProcessing ? DescribeStage(schedule.Stage) : null,
        };
    }

    /// <summary>Reads a stage row's tuning for the report.</summary>
    private static object DescribeStage(PipelineStageOptions? stage)
    {
        return new
        {
            batch = stage?.BatchSize, walkType = SnakeCaseEnum<DiscoveryWalkType>.ToText(stage?.WalkType ?? DiscoveryWalkType.Resume),
            gapMs = stage?.GapMs is { } gap ? (object)gap : "host", parallel = stage?.Parallel ?? 1, isDisabled = stage?.IsDisabled is true,
        };
    }
}
