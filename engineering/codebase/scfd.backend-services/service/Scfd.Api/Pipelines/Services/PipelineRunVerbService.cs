using Npgsql;
using Scfd.Api.Configurations;
using Scfd.Api.Pipelines.Formatters;
using Scfd.Api.Pipelines.Models;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Runs;

namespace Scfd.Api.Pipelines.Services;

/// <summary>Answers the <c>pipelines</c> commands on runs: run, cancel, pause, resume and active.</summary>
internal static class PipelineRunVerbService
{
    private const int ActiveRunScan = 200;

    internal static async Task<object> QueueAsync(
        IRunBroker runs,
        PipelinesRequest request,
        bool isWorkerEnabled,
        TextWriter error,
        CancellationToken ct)
    {
        var pipelineId = request.Pipeline!.Value;
        var kind = request.Type ?? WorkType.Capture;
        var recent = (await runs.GetAllAsync([pipelineId], ActiveRunScan, ct)).ValueOrRefuse();

        if (recent.FirstOrDefault(run => run.Type == kind && run.Status is RunStatus.Queued or RunStatus.Running) is { } active)
            throw new VerbRefusal($"Pipeline {pipelineId:D} already has a {SnakeCaseEnum<WorkType>.ToText(kind)} run {active.Id:D} "
                + $"{SnakeCaseEnum<RunStatus>.ToText(active.Status)}.");

        var started = (await runs.StartAsync(pipelineId, kind, ct)).ValueOrRefuse();
        // A run the engine cannot serve is stored as failed, and the broker still answers success.
        if (started.Status == RunStatus.Failed)
            throw new VerbRefusal($"{SnakeCaseEnum<WorkType>.ToText(kind)} run {started.Id:D} failed as it was created: {started.Message}");

        await error.WriteLineAsync($"{SnakeCaseEnum<WorkType>.ToText(kind)} run {started.Id:D} "
            + $"{SnakeCaseEnum<RunStatus>.ToText(started.Status)} for pipeline {pipelineId:D}");
        // A run with nothing to do is finished as it is stored, and waits for nobody.
        if (!isWorkerEnabled && started.Status == RunStatus.Queued)
            await error.WriteLineAsync(PipelinesVerb.WorkerOffWarning);

        return new
        {
            pipelineId, runId = started.Id, type = SnakeCaseEnum<WorkType>.ToText(started.Type),
            status = SnakeCaseEnum<RunStatus>.ToText(started.Status), isWorkerEnabled,
        };
    }

    /// <summary>Cancels a queued, running or paused run; a finished one is refused.</summary>
    internal static async Task<object> CancelAsync(
        IRunBroker runs,
        PipelinesRequest request,
        TextWriter error,
        CancellationToken ct)
    {
        var runId = request.RunId!.Value;
        var before = (await runs.GetAsync(runId, ct)).ValueOrRefuse();

        if (before.Status is not (RunStatus.Queued or RunStatus.Running or RunStatus.Paused))
            throw new VerbRefusal($"Run {runId:D} is {SnakeCaseEnum<RunStatus>.ToText(before.Status)}; "
                + "only a queued, running or paused run can be cancelled.");

        var after = (await runs.CancelAsync(runId, ct)).ValueOrRefuse();

        if (after.Status != RunStatus.Cancelled)
            throw new VerbRefusal($"Run {runId:D} finished as {SnakeCaseEnum<RunStatus>.ToText(after.Status)} before the cancel.");

        await error.WriteLineAsync($"{SnakeCaseEnum<WorkType>.ToText(after.Type)} run {runId:D} of pipeline {after.PipelineId:D} cancelled "
            + $"(was {SnakeCaseEnum<RunStatus>.ToText(before.Status)}); its outstanding work is fenced");

        return new
        {
            runId, pipelineId = after.PipelineId, type = SnakeCaseEnum<WorkType>.ToText(after.Type),
            status = SnakeCaseEnum<RunStatus>.ToText(after.Status), previousStatus = SnakeCaseEnum<RunStatus>.ToText(before.Status),
        };
    }

    /// <summary>Pauses a pipeline as the operator, or resumes one the operator paused.</summary>
    internal static async Task<object> PauseAsync(
        IRunBroker runs,
        PipelinesRequest request,
        TextWriter error,
        CancellationToken ct)
    {
        var pipelineId = request.Pipeline!.Value;
        var pipeline = (await runs.SetPausedAsync(pipelineId, request.Command == "pause", ct)).ValueOrRefuse();
        string? reason = pipeline.PauseReasonType is { } pause ? SnakeCaseEnum<PipelinePauseReasonType>.ToText(pause) : null;
        await error.WriteLineAsync($"pipeline {pipelineId:D} is {SnakeCaseEnum<PipelineStatus>.ToText(pipeline.Status)}"
            + (reason is null ? "" : $" ({reason})"));

        return new { pipelineId, status = SnakeCaseEnum<PipelineStatus>.ToText(pipeline.Status), pauseReasonType = reason };
    }

    /// <summary>Lists every queued, running and paused run, oldest first, in one read-only query.</summary>
    internal static async Task<object> ActiveAsync(
        IServiceProvider services,
        TextWriter error,
        CancellationToken ct)
    {
        var now = services.GetRequiredService<IUtcClock>().UtcNow;
        var dataSource = services.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey);
        var rows = await PostgresPipelineReportRepository.ReadActiveAsync(dataSource, ct);

        var runs = rows.Select(row => new
        {
            runId = row.RunId,
            pipelineId = row.PipelineId,
            type = SnakeCaseEnum<WorkType>.TryParse(row.Type, out var kind) ? SnakeCaseEnum<WorkType>.ToText(kind) : row.Type,
            status = row.Status,
            triggerType = row.TriggerType,
            queuedAtUtc = row.QueuedAt,
            startedAtUtc = row.StartedAt,
            age = Age(now - row.QueuedAt),
        }).ToArray();
        foreach (var run in runs)
            await error.WriteLineAsync($"{run.type} run {run.runId:D} of pipeline {run.pipelineId:D} {run.status} ({run.triggerType}), queued {run.age} ago");
        await error.WriteLineAsync($"{runs.Length} active run(s)");

        return new { runs };
    }

    /// <summary>Spells how long ago a run was queued, in whole seconds: <c>0s</c>, <c>45s</c>, <c>3h12m</c>.</summary>
    private static string Age(TimeSpan age)
    {
        return age < TimeSpan.FromSeconds(1) ? "0s" : PipelineDurationFormatter.Format(TimeSpan.FromSeconds(Math.Floor(age.TotalSeconds)));
    }
}
