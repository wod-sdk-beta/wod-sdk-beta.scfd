using Npgsql;
using Scfd.Api.Configurations;
using Scfd.Api.Pipelines.Formatters;
using Scfd.Api.Pipelines.Models;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;

namespace Scfd.Api.Pipelines.Services;

/// <summary>Answers <c>pipelines show</c>: one pipeline's state, schedules and newest runs.</summary>
internal static class PipelineReportVerbService
{
    private const int DefaultRuns = 5;

    internal static async Task<object> ShowAsync(
        IRegistrationBroker registry,
        IRunBroker runs,
        PipelineAutoOff autoOff,
        IServiceProvider services,
        PipelinesRequest request,
        CancellationToken ct)
    {
        var pipelineId = request.Pipeline!.Value;
        var pipeline = (await registry.GetPipelineAsync(pipelineId, ct)).ValueOrRefuse();
        var autoOffState = (await autoOff.ReadAsync(pipelineId, ct)).ValueOrRefuse();
        int count = request.Runs ?? DefaultRuns;
        IReadOnlyList<RunModel> recent = count == 0 ? [] : (await runs.GetAllAsync([pipelineId], count, ct)).ValueOrRefuse();
        var limits = pipeline.Limits;
        var last24h = await ReadLast24hAsync(services, pipelineId, ct);

        return new
        {
            pipelineId,
            name = pipeline.Name,
            status = SnakeCaseEnum<PipelineStatus>.ToText(pipeline.Status),
            pauseReasonType = pipeline.PauseReasonType is { } reason ? SnakeCaseEnum<PipelinePauseReasonType>.ToText(reason) : null,
            limits = new
            {
                pageSize = limits.PageSize, maxPages = limits.MaxPages, maxItems = limits.MaxItems, maxRequests = limits.MaxRequests,
                maxBytes = limits.MaxBytes, maxDuration = limits.MaxDuration is { } duration ? PipelineDurationFormatter.Format(duration) : null,
                maxProbes = limits.MaxProbes,
            },
            schedules = pipeline.Schedules.OrderBy(schedule => schedule.Type).Select(PipelineScheduleVerbService.Describe).ToArray(),
            autoOff = PipelineScheduleVerbService.DescribeAutoOff(autoOffState),
            last24h,
            runs = recent.OrderByDescending(run => run.QueuedAtUtc).Select(run => new
            {
                runId = run.Id,
                type = SnakeCaseEnum<WorkType>.ToText(run.Type),
                status = SnakeCaseEnum<RunStatus>.ToText(run.Status),
                fetchOutcomeType = run.FetchOutcomeType is { } outcome ? SnakeCaseEnum<FetchOutcomeType>.ToText(outcome) : null,
                completionReasonType = run.CompletionReasonType is { } completion ? SnakeCaseEnum<RunReasonType>.ToText(completion) : null,
                requests = run.Requests,
                bytes = run.Bytes,
                captured = run.Captured,
                newPosts = run.NewPosts,
                failed = run.Failed,
                startedAtUtc = run.StartedAtUtc,
                finishedAtUtc = run.FinishedAtUtc,
            }).ToArray(),
        };
    }

    /// <summary>Reads the pipeline's runs of the last 24 hours in one read-only query.</summary>
    private static async Task<object> ReadLast24hAsync(
        IServiceProvider services,
        Guid pipelineId,
        CancellationToken ct)
    {
        var since = services.GetRequiredService<IUtcClock>().UtcNow.UtcDateTime.AddHours(-24);
        var dataSource = services.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey);
        var kinds = await PostgresPipelineReportRepository.ReadLast24hAsync(dataSource, pipelineId, since, ct);

        return new
        {
            since,
            runs = kinds.Sum(item => item.Runs), requests = kinds.Sum(item => item.Requests), bytes = kinds.Sum(item => item.Bytes),
            byType = kinds.Select(item => new
            {
                type = SnakeCaseEnum<WorkType>.TryParse(item.Type, out var kind) ? SnakeCaseEnum<WorkType>.ToText(kind) : item.Type,
                runs = item.Runs, requests = item.Requests, bytes = item.Bytes,
            }).ToArray(),
        };
    }
}
