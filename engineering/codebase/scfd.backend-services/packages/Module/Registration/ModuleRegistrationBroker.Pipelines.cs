using Microsoft.EntityFrameworkCore;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Registration;

/// <summary>Holds the pipelines and their schedules: declared, updated and read.</summary>
internal sealed partial class ModuleRegistrationBroker
{
    private Result ValidateContentSourcePipeline(
        ContentSourceSettingsEntity source,
        PipelineScope scope,
        PipelineLimits limits)
    {
        ContentSourceModel model = source.ToModel();
        return readers.Of(model) is IContentSourcePipelineValidator validator
            ? validator.ValidatePipeline(model, scope, limits) : Result.Ok();
    }

    private string? SectionName(ContentSourceSettingsEntity source, PipelineScope scope)
    {
        ContentSourceModel model = source.ToModel();
        return readers.Of(model) is IContentSourceSectionCatalog catalog ? PipelineNames.OfSection(model, catalog.Sections(model), scope) : null;
    }

    private async Task<AppError?> ValidateProcessSchedulesAsync(
        ContentSourceSettingsEntity source,
        IReadOnlyList<ScheduleDeclaration> schedules,
        IReadOnlyList<ScheduleModel> previous,
        CancellationToken ct)
    {
        foreach (var schedule in schedules.Where(item => item.Type == WorkType.PostContentProcessing && item.IsEnabled && item.ModeType != ScheduleModeType.Manual))
        {
            var old = previous.FirstOrDefault(item => item.Type == WorkType.PostContentProcessing)?.Stage;
            var options = schedule.Stage ?? old ?? new PipelineStageOptions();

            if ((options.IsDisabled ?? old?.IsDisabled) is true || CaptureProcessors.ResolveKey(options) == ICaptureProcessor.DefaultKey)
                continue;

            if (await CaptureProcessors.PreflightAsync(CaptureProcessors.Resolve(services, options), source.ToModel(), options, ct,
                    automatic: true) is { } error)
                return error;
        }

        return null;
    }

    /// <inheritdoc />
    public async Task<Result<PipelineModel>> DeclarePipelineAsync(PipelineDeclaration declaration, CancellationToken cancellationToken = default)
    {
        var source = await db.ContentSourceSettings.AsNoTracking().SingleOrDefaultAsync(row => row.ContentSourceId == declaration.ContentSourceId, cancellationToken);

        if (source is null)
            return Result<PipelineModel>.Fail(RegistrationErrors.ContentSourceNotFound(declaration.ContentSourceId));
        if (declarationValidator.Check(declaration) is { } invalid)
            return Result<PipelineModel>.Fail(invalid);
        if (await ValidateProcessSchedulesAsync(source, declaration.Schedules, [], cancellationToken) is { } processingError)
            return Result<PipelineModel>.Fail(processingError);

        var scope = PipelineScopes.Normalize(declaration.Scope ?? new());
        var scopeKey = PipelineScopes.KeyOf(scope)!;

        if (ValidateContentSourcePipeline(source, scope, declaration.Limits)
            is Result.Failure { Error: var adapterError })
            return Result<PipelineModel>.Fail(adapterError);
        if (await db.Pipelines.AnyAsync(
                row => row.ContentSourceId == declaration.ContentSourceId && row.ScopeKey == scopeKey,
                cancellationToken))
            return Result<PipelineModel>.Fail(RegistrationErrors.PipelineExists(scopeKey));

        var now = clock.UtcNow;
        var pipeline = new PipelineEntity
        {
            Id = Guid.CreateVersion7(now),

            ContentSourceId = declaration.ContentSourceId,
            ScopeKey = scopeKey,
            Scope = StoreJson.Write(scope),
            Name = declaration.Name?.Trim() ?? SectionName(source, scope),
            Status = PipelineStatus.Active,
            StateSince = now,
            IsPinned = declaration.IsPinned,
            AiModeType = declaration.AiModeType,
            Limits = StoreJson.Write(declaration.Limits),
            StepOverrides = StoreJson.Write(declaration.Steps),
            CreatedAt = now,
        };
        var schedules = declaration.Schedules.Select(schedule => new ScheduleEntity
        {
            Id = Guid.CreateVersion7(now),

            PipelineId = pipeline.Id,
            Type = schedule.Type,
            ModeType = schedule.ModeType,
            EveryInterval = schedule.Every,
            MaxInterval = schedule.MaxEvery,
            Cron = schedule.Cron?.Trim(),
            TimeZone = schedule.TimeZone,
            WindowStart = schedule.Window?.Start,
            WindowEnd = schedule.Window?.End,
            IsEnabled = schedule.IsEnabled,
            StageOptions = schedule.Stage is null ? null : StoreJson.Write(schedule.Stage),
            CreatedAt = now,
        }).ToList();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync(AdvisoryLocks.LockPosts, cancellationToken);
        db.Pipelines.Add(pipeline);
        db.Schedules.AddRange(schedules);
        var result = await SaveAsync(() => pipeline.ToModel(schedules), () => RegistrationErrors.PipelineExists(scopeKey), cancellationToken);
        if (result is Result<PipelineModel>.Success)
        {
            if (schedules.Any(row => row.Type == WorkType.Check))
                await StoredLinkChecks.EnableAsync(db, readers, source.ToModel(), cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return result;
    }

    /// <inheritdoc />
    public async Task<Result<PipelineModel>> UpdatePipelineAsync(
        Guid pipelineId,
        PipelineUpdate update,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        // Use the scheduler's gate before the pipeline lock, so an edited cadence cannot race a frozen run.
        await db.Database.ExecuteSqlRawAsync(
            AdvisoryLocks.LockScheduler, cancellationToken);
        // Before the pipeline row, as in a capture's save.
        if (update.Schedules?.Any(spec => spec?.Type == WorkType.Check) is true)
            await db.Database.ExecuteSqlRawAsync(AdvisoryLocks.LockPosts, cancellationToken);
        var pipeline = await PostgresPipelineRepository.GetByIdForUpdateAsync(db, pipelineId, isTracked: true, cancellationToken);

        if (pipeline is null)
            return Result<PipelineModel>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));

        await db.Entry(pipeline).ReloadAsync(cancellationToken);
        var source = await db.ContentSourceSettings.AsNoTracking().SingleAsync(row => row.ContentSourceId == pipeline.ContentSourceId, cancellationToken);
        var schedules = await db.Schedules.Where(row => row.PipelineId == pipelineId).ToListAsync(cancellationToken);
        foreach (var row in schedules)
            await db.Entry(row).ReloadAsync(cancellationToken);
        var storedScope = StoreJson.Read(pipeline.Scope, new PipelineScope());
        bool isSameScope = update.Scope is not null && PipelineScopes.IsSame(storedScope, update.Scope);

        if (updateValidator.Check(NewInput(update, isSameScope, schedules)) is { } invalid)
            return Result<PipelineModel>.Fail(invalid);
        IReadOnlyList<ScheduleDeclaration> rows = update.Schedules!;
        if (await ValidateProcessSchedulesAsync(source, rows,
            schedules.Select(row => row.ToModel()).ToArray(), cancellationToken) is { } processingError)
            return Result<PipelineModel>.Fail(processingError);

        var scope = isSameScope ? storedScope : PipelineScopes.Normalize(update.Scope!);
        var scopeKey = isSameScope ? pipeline.ScopeKey : PipelineScopes.KeyOf(scope)!;

        if (pipeline.TargetKey is { } targetKey && scopeKey != pipeline.ScopeKey)
            return Result<PipelineModel>.Fail(RegistrationErrors.PipelineScopePlanned(targetKey));

        var storedLimits = StoreJson.Read(pipeline.Limits, new PipelineLimits());
        var limits = RegistrationRules.MergeLimits(storedLimits, update.Limits);
        // A stored scope its adapter no longer takes can still be renamed or turned off.
        if ((!isSameScope || limits != storedLimits)
            && ValidateContentSourcePipeline(source, scope, limits) is Result.Failure { Error: var adapterError })
            return Result<PipelineModel>.Fail(adapterError);
        if (await db.Pipelines.AnyAsync(row => row.Id != pipelineId
                && row.ContentSourceId == pipeline.ContentSourceId && row.ScopeKey == scopeKey, cancellationToken))
            return Result<PipelineModel>.Fail(RegistrationErrors.PipelineExists(scopeKey));

        foreach (var row in schedules)
        {
            if (rows.All(spec => spec.Type != row.Type))
            {
                Switch(row, isEnabled: false);
                row.NextDueAt = null;
            }
        }
        bool isTurnedOn = false;
        bool enablesCheck = false;
        foreach (var spec in rows)
        {
            var row = schedules.SingleOrDefault(candidate => candidate.Type == spec.Type);
            bool existed = row is not null;
            if (row is null)
            {
                row = new ScheduleEntity
                {
                    Id = Guid.CreateVersion7(clock.UtcNow), PipelineId = pipelineId,
                    Type = spec.Type, ModeType = spec.ModeType, TimeZone = spec.TimeZone, IsEnabled = spec.IsEnabled, CreatedAt = clock.UtcNow,
                };
                schedules.Add(row);
                db.Schedules.Add(row);
            }
            // Keep due times when only the name or URL changes; cadence edits are recomputed from the next tick.
            var previous = row.ToModel();
            var stage = spec.Stage is { } options ? PipelineScheduleRules.KeepSwitch(options, previous.Stage) : null;
            var changed = previous.ModeType != spec.ModeType || previous.Every != spec.Every || previous.MaxEvery != spec.MaxEvery
                || previous.Cron != spec.Cron?.Trim() || previous.TimeZone != spec.TimeZone
                || previous.Window != spec.Window || previous.IsEnabled != spec.IsEnabled
                || (stage is not null && (previous.Stage?.StartsOn != stage.StartsOn
                    || (previous.Stage?.IsDisabled is true) != (stage.IsDisabled is true)));
            // A collecting row the scheduler would not run and now would starts the failed-run count again.
            if (PipelineAutoOff.IsCollecting(spec.Type)
                && !(existed && previous.IsEnabled && previous.ModeType != ScheduleModeType.Manual && previous.Stage?.IsDisabled is not true)
                && spec.IsEnabled && spec.ModeType != ScheduleModeType.Manual && (stage ?? previous.Stage)?.IsDisabled is not true)
                isTurnedOn = true;
            if (spec.Type == WorkType.Check && (!existed || spec.IsEnabled && !previous.IsEnabled))
                enablesCheck = true;
            row.ModeType = spec.ModeType;
            row.EveryInterval = spec.Every;
            row.MaxInterval = spec.MaxEvery;
            row.Cron = spec.Cron?.Trim();
            row.TimeZone = spec.TimeZone;
            row.WindowStart = spec.Window?.Start;
            row.WindowEnd = spec.Window?.End;
            Switch(row, spec.IsEnabled);
            if (stage is not null)
                row.StageOptions = StoreJson.Write(stage);
            if (changed)
                row.NextDueAt = null;
        }
        if (isTurnedOn)
        {
            pipeline.FailuresSince = clock.UtcNow;
            pipeline.AutoOffAt = null;
            pipeline.AutoOffRunId = null;
            pipeline.AutoOffFailures = null;
            pipeline.AutoOffReason = null;
        }
        pipeline.Name = update.Name?.Trim();
        if (!isSameScope)
            pipeline.Scope = StoreJson.Write(scope);
        pipeline.ScopeKey = scopeKey;
        if (update.Limits is not null)
            pipeline.Limits = StoreJson.Write(limits);
        // Before the row takes its full lock: a saved processing result holds its link and then asks for the pipeline's key.
        if (enablesCheck)
            await StoredLinkChecks.EnableAsync(db, readers, source.ToModel(), cancellationToken);
        var result = await SaveAsync(() => pipeline.ToModel(schedules), () => RegistrationErrors.PipelineExists(scopeKey), cancellationToken);
        if (result is Result<PipelineModel>.Success)
            await transaction.CommitAsync(cancellationToken);

        return result;
    }

    /// <inheritdoc />
    public async Task<Result<PipelineModel>> GetPipelineAsync(Guid pipelineId, CancellationToken cancellationToken = default)
    {
        var row = await db.Pipelines.AsNoTracking().SingleOrDefaultAsync(pipeline => pipeline.Id == pipelineId, cancellationToken);

        if (row is null)
            return Result<PipelineModel>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));

        var schedules = await db.Schedules.AsNoTracking().Where(schedule => schedule.PipelineId == pipelineId).ToListAsync(cancellationToken);

        return Result<PipelineModel>.Ok(row.ToModel(schedules));
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<PipelineModel>>> GetAllPipelinesAsync(CancellationToken cancellationToken = default)
    {
        var rows = await db.Pipelines.AsNoTracking()
            .OrderBy(row => row.CreatedAt).ThenBy(row => row.Id)
            .ToListAsync(cancellationToken);
        var ids = rows.Select(row => row.Id).ToList();
        var schedules = (await db.Schedules.AsNoTracking().Where(schedule => ids.Contains(schedule.PipelineId)).ToListAsync(cancellationToken))
            .ToLookup(schedule => schedule.PipelineId);

        return Result<IReadOnlyList<PipelineModel>>.Ok([.. rows.Select(row => row.ToModel(schedules[row.Id]))]);
    }

    /// <summary>Returns the part of an update its rules judge: what differs from the stored pipeline, as it will run.</summary>
    /// <remarks>A scope stated again as stored passes, so a row the rules now refuse can still be edited.</remarks>
    private static PipelineUpdate NewInput(
        PipelineUpdate update,
        bool isSameScope,
        IReadOnlyList<ScheduleEntity> stored) => update with
    {
        Scope = isSameScope ? new PipelineScope() : update.Scope,
        Schedules = update.Schedules is not { } rows ? null! : [.. rows.Select(row => row is null ? null! : PipelineScheduleRules.AsItRuns(
            row, stored.SingleOrDefault(candidate => candidate.Type == row.Type)?.ToModel().Stage))],
    };

    /// <summary>Turns a row on or off as an operator does; a row that was on remembers when it went off.</summary>
    private void Switch(ScheduleEntity row, bool isEnabled)
    {
        row.TurnedOffAt = isEnabled ? null : row.IsEnabled ? clock.UtcNow : row.TurnedOffAt;
        row.IsEnabled = isEnabled;
    }
}
