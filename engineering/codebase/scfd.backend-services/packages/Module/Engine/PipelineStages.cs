using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Web.Contracts.Paging;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Reads and updates the staged source console over the shared SCFD schema.</summary>
public sealed class PipelineStages(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource database,
    SourceReaders readers,
    IEnumerable<IStepBroker> brokers,
    IUtcClock clock,
    IServiceProvider services,
    IServiceProviderIsKeyedService keyedServices)
{
    private static readonly WorkType[] Types = [.. PipelineStageKinds.All];

    /// <summary>Tells whether a section's settings allow a stage, apart from whether this host loaded the source.</summary>
    /// <param name="pipeline">The section's pipeline.</param>
    /// <param name="source">The section's source.</param>
    /// <param name="descriptor">The serving adapter's descriptor, empty without one.</param>
    /// <param name="catalog">The section's discovery catalog (<see cref="RunPlanner.DiscoverySection"/>).</param>
    /// <param name="kind">The stage.</param>
    internal static bool IsAvailable(
        PipelineModel pipeline,
        ContentSourceModel source,
        AdapterDescriptor descriptor,
        ContentSourceSectionDefinition? catalog,
        WorkType kind) =>
        pipeline.Status == PipelineStatus.Active && ContentSourceCollectionSelection.CanRead(source)
        && RunPlanner.StageSteps(descriptor, kind).Count > 0 && (kind != WorkType.PostPreviewCapture || catalog is not null);

    /// <summary>Returns an adapter's descriptor for a source, or an empty one when no adapter serves it.</summary>
    /// <param name="adapter">The serving adapter.</param>
    /// <param name="source">The source.</param>
    internal static AdapterDescriptor Describe(ISourceAdapter? adapter, ContentSourceModel source) => adapter?.Describe(source)
        ?? new AdapterDescriptor { Steps = [], Plans = new Dictionary<WorkType, IReadOnlyList<string>>() };

    /// <summary>Resolves one registered section by its source key and section url.</summary>
    public async Task<Guid?> FindSectionAsync(
        string? source,
        string? sectionUrl,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(source))
            return null;

        await using var connection = await database.OpenConnectionAsync(ct);

        return await PostgresPipelineRepository.FindIdBySectionAsync(connection, source, sectionUrl, ct);
    }

    /// <summary>Reads the three stages for an already authorized source section.</summary>
    /// <remarks>A source this host did not load has no available stage and no next due time.</remarks>
    public async Task<IReadOnlyList<PipelineStageModel>> GetAllAsync(
        PipelineModel pipeline,
        ContentSourceModel source,
        CancellationToken ct)
    {
        var adapter = readers.Of(source);
        var descriptor = Describe(adapter, source);
        await using var connection = await database.OpenConnectionAsync(ct);
        var recent = await PostgresRunRepository.ReadRecentStageRunsAsync(connection, pipeline.Id, ct);
        var (catalogPages, waiting, failed) = await PostgresDiscoveryRepository.ReadStageBacklogAsync(connection, pipeline.Id, ct);
        var pending = new Dictionary<WorkType, long?>
        {
            [WorkType.PostPreviewCapture] = catalogPages, [WorkType.PostFollowUpCapture] = waiting,
        };
        var catalog = RunPlanner.DiscoverySection(adapter, source, pipeline.Scope);
        var processorLabels = CaptureProcessors.PublicLabels(services, source);
        string[] processorKeys = [.. processorLabels.Keys];
        var processOptions = RunPlanner.StageOptions(pipeline, WorkType.PostContentProcessing)!;
        var readiness = await CaptureProcessors.PreflightAsync(
            CaptureProcessors.Resolve(services, processOptions), source, processOptions, ct);
        bool isLoaded = services.GetRequiredService<EligibleContentSources>().Contains(source.Id);

        return Types.Select(kind =>
        {
            var steps = RunPlanner.StageSteps(descriptor, kind);
            var options = RunPlanner.StageOptions(pipeline, kind)!;
            var processor = kind == WorkType.PostContentProcessing ? CaptureProcessors.Resolve(services, options) : null;
            if (processor is not null)
                options = options with { Processor = processor.Key };
            var schedule = pipeline.Schedules.FirstOrDefault(row => row.Type == kind);
            if (!isLoaded && schedule is not null)
                schedule = schedule with { NextDueAtUtc = null };

            return new PipelineStageModel(kind, isLoaded && IsAvailable(pipeline, source, descriptor, catalog, kind), schedule, options,
                pending.GetValueOrDefault(kind), kind == WorkType.PostFollowUpCapture ? failed : null,
                recent.Where(run => PipelineStageKinds.StageOf(run.Type) == kind).ToArray())
            {
                Catalog = kind == WorkType.PostPreviewCapture ? catalog : null,
                ProcessorKeys = kind == WorkType.PostContentProcessing ? processorKeys : [],
                ProcessorLabels = kind == WorkType.PostContentProcessing ? processorLabels : new Dictionary<string, LocalizedText>(),
                OperationKeys = PlanOf(kind, steps, adapter?.Key, processor),
                ReadinessError = kind == WorkType.PostContentProcessing ? readiness is null ? null : LocalizableText.Of(readiness) : null,
            };
        }).ToArray();
    }

    private IReadOnlyList<string> PlanOf(
        WorkType kind,
        IReadOnlyList<string> steps,
        string? adapterKey,
        ICaptureProcessor? processor)
    {
        if (kind == WorkType.PostContentProcessing)
            return CaptureProcessingService.OperationKeys(processor);

        var operations = new List<string>();
        foreach (var step in steps)
        {
            var broker = brokers.SingleOrDefault(row => row.AdapterKey == adapterKey && row.StepKey == step);
            operations.AddRange(broker?.OperationKeys is { Count: > 0 } keys ? keys : [step]);
        }

        if (operations.Count == 0)
            return operations;

        if (kind == WorkType.PostFollowUpCapture)
            operations.AddRange(["normalize-capture", "save-capture"]);
        else
            operations.Add("save-discoveries");

        return operations;
    }

    /// <summary>Saves one stage without replacing any other schedule on its section.</summary>
    /// <remarks>A saved "off" is marked as the operator's; a startup seed leaves a marked row as it is.</remarks>
    public async Task<Result<bool>> SaveAsync(
        PipelineModel pipeline,
        ContentSourceModel source,
        ScheduleDeclaration schedule,
        bool seedOnly,
        CancellationToken ct)
    {
        if (!Types.Contains(schedule.Type) || schedule.Stage is null)
            return Result<bool>.Fail(EngineErrorTexts.StageMissing.ToError(AppErrorType.Validation)
                .AtFields(Types.Contains(schedule.Type) ? nameof(schedule.Stage) : nameof(schedule.Type)));
        // A startup seed never touches a pipeline whose schedules were turned off automatically.
        if (seedOnly && pipeline.AutoOff is not null)
            return Result<bool>.Ok(false);
        if (RegistrationRules.ValidateSchedule(schedule, clock.UtcNow, key => CaptureProcessors.IsRegistered(keyedServices, key)) is { } invalid)
            return Result<bool>.Fail(invalid);

        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await connection.ExecuteAsync(transaction,
            AdvisoryLocks.LockScheduler, ct);
        if (schedule.Type == WorkType.PostContentProcessing && schedule.IsEnabled && schedule.ModeType != ScheduleModeType.Manual)
        {
            var (isKept, disabled) = await PostgresPipelineRepository.ReadProcessingRowAsync(connection, transaction, pipeline.Id,
                schedule.Type, schedule.Stage.IsDisabled, ct);

            if (seedOnly && isKept)
                return Result<bool>.Ok(false);
            if (!disabled && await CaptureProcessors.PreflightAsync(CaptureProcessors.Resolve(services, schedule.Stage),
                    source, schedule.Stage, ct, automatic: true) is { } processingError)
                return Result<bool>.Fail(processingError);
        }
        if ((schedule.Type is WorkType.PostPreviewCapture or WorkType.PostFollowUpCapture) && schedule.IsEnabled && schedule.ModeType != ScheduleModeType.Manual)
        {
            var (isKept, disabled, hasLiveCapture) = await PostgresPipelineRepository.ReadStageRowAsync(connection, transaction, pipeline.Id,
                schedule.Type, schedule.Stage.IsDisabled, ct);

            if (seedOnly && isKept)
                return Result<bool>.Ok(false);

            if (!disabled)
            {
                // Startup seeds fill missing options without changing the section's chosen capture path.
                if (hasLiveCapture)
                    return seedOnly ? Result<bool>.Ok(false) : Result<bool>.Fail(PipelineErrorTexts.SchedulePathsConflict.ToError(AppErrorType.Validation));
                if (schedule.Type == WorkType.PostPreviewCapture
                    && RunPlanner.DiscoverySection(readers.Of(source), source, pipeline.Scope) is null)
                    return Result<bool>.Fail(EngineErrorTexts.CatalogMissing.ToError(AppErrorType.Validation));
            }
        }
        var now = clock.UtcNow;
        bool tracksLiveness = !seedOnly && schedule.Type is WorkType.PostPreviewCapture or WorkType.PostFollowUpCapture;
        bool wasLive = tracksLiveness
            && await PostgresPipelineRepository.IsScheduleLiveAsync(connection, transaction, pipeline.Id, schedule.Type, ct);
        int changed = await PostgresPipelineRepository.UpsertStageAsync(connection, transaction, pipeline.Id, schedule, seedOnly, now, ct);
        // A row turned back on restarts the failed-run count and clears the turn-off record.
        if (tracksLiveness && !wasLive
            && await PostgresPipelineRepository.IsScheduleLiveAsync(connection, transaction, pipeline.Id, schedule.Type, ct))
            await PostgresPipelineRepository.ResumeAutoOffAsync(connection, transaction, pipeline.Id, now, ct);
        await transaction.CommitAsync(ct);

        return Result<bool>.Ok(changed > 0);
    }

    /// <summary>Lists one page of catalog discoveries in an authorized section, the newest found first.</summary>
    /// <remarks>A page starts after the section's first sighting of a discovery, which no later run changes.</remarks>
    /// <param name="pipelineId">The section's pipeline.</param>
    /// <param name="state">The detail status to keep, or null for every one.</param>
    /// <param name="cursor">The previous page's <c>next</c>, or null for the first page.</param>
    /// <param name="limit">The page size.</param>
    /// <param name="ct">The token that cancels the read.</param>
    /// <returns>The page, or a validation failure for a malformed cursor or one of another section's list.</returns>
    public async Task<Result<CursorPage<PipelineDiscoveryModel>>> DiscoveriesAsync(
        Guid pipelineId,
        string? state,
        string? cursor,
        int limit,
        CancellationToken ct)
    {
        DateTimeOffset? seenBefore = null;
        Guid? afterId = null;
        if (!string.IsNullOrEmpty(cursor))
        {
            if (!PageTokenMapper.TryDecode(cursor, [typeof(Guid), typeof(DateTimeOffset), typeof(Guid)], out var keys)
                || keys[0] is not Guid owner || owner != pipelineId || keys[1] is not DateTimeOffset firstSeen || keys[2] is not Guid id)
                return Result<CursorPage<PipelineDiscoveryModel>>.Fail(
                    EngineErrorTexts.DiscoveryCursorInvalid.ToError(AppErrorType.Validation).AtFields("Cursor"));

            (seenBefore, afterId) = (firstSeen.ToUniversalTime(), id);
        }

        await using var connection = await database.OpenConnectionAsync(ct);
        var (rows, lastFirstSeenAt, hasMore) =
            await PostgresDiscoveryRepository.ReadPageAsync(connection, pipelineId, state, seenBefore, afterId, limit, ct);
        // The next page starts after the last row of this one; a page without rows keeps the caller's cursor.
        string next = lastFirstSeenAt is { } last ? PageTokenMapper.Encode([pipelineId, last, rows[^1].Id]) : cursor ?? "";

        return Result<CursorPage<PipelineDiscoveryModel>>.Ok(
            new CursorPage<PipelineDiscoveryModel> { Data = rows, Next = next, HasMore = hasMore });
    }

    /// <summary>Lists the claims of an authorized run, with the operations inside each attempt.</summary>
    public async Task<IReadOnlyList<RunAttemptModel>> AuditAsync(
        Guid runId,
        int offset,
        int limit,
        CancellationToken ct,
        bool isNewestFirst = false)
    {
        await using var connection = await database.OpenConnectionAsync(ct);

        return await PostgresWorkItemRepository.ReadAttemptsAsync(connection, runId, offset, limit, isNewestFirst, ct);
    }
}
