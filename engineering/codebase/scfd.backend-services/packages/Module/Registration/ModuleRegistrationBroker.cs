using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Identity.ApiKeys;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Tenants;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Registration;

/// <summary>Integrates the registry over the module's store: validates, normalizes and writes its tables.</summary>
/// <remarks>Duplicates are checked before the insert for a readable error; the unique indexes catch the race.</remarks>
internal sealed class ModuleRegistrationBroker(ScfdDbContext db, IUtcClock clock, IContentPublisherRepository publishers,
    IContentSourceSettingsRepository settings, IServiceProviderIsKeyedService keyedServices, IServiceProvider services,
    SourceReaders readers)
    : IRegistrationBroker
{
    /// <summary>Holds PostgreSQL's unique-violation state.</summary>
    private const string UniqueViolation = "23505";

    private Result ValidateContentSourcePipeline(ContentSourceSettingsEntity source, PipelineScope scope, PipelineLimits limits)
    {
        ContentSourceModel model = source.ToModel();
        return readers.Of(model) is IContentSourcePipelineValidator validator
            ? validator.ValidatePipeline(model, scope, limits) : Result.Ok();
    }

    private async Task<AppError?> ValidateProcessSchedulesAsync(ContentSourceSettingsEntity source,
        IReadOnlyList<ScheduleDeclaration> schedules, IReadOnlyList<ScheduleModel> previous, CancellationToken ct)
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

    /// <summary>Mints SCFD-shaped secrets with core's factory, whatever key scheme the host registers.</summary>
    private static readonly ApiKeySecretFactory Secrets = new(Options.Create(new ApiKeyOptions
    {
        Marker = ApiKeyConstants.Marker,
        RandomLength = ApiKeyConstants.RandomLength,
    }));

    /// <inheritdoc />
    public async Task<Result<TenantModel>> RegisterTenantAsync(TenantRegistration registration, CancellationToken cancellationToken = default)
    {
        var (slug, slugError) = RegistrationRules.NormalizeSlug(registration.Slug);

        if (slugError is not null)
            return Result<TenantModel>.Fail(slugError);

        var (name, nameError) = RegistrationRules.NormalizeName(registration.Name);

        if (nameError is not null)
            return Result<TenantModel>.Fail(nameError);
        if (await db.Tenants.AnyAsync(row => row.Slug == slug, cancellationToken))
            return Result<TenantModel>.Fail(RegistrationErrors.TenantSlugTaken(slug!));

        var now = clock.UtcNow;
        var row = new TenantEntity
        {
            Id = Guid.CreateVersion7(now),
            Slug = slug!,
            Name = name!,
            Status = TenantStatus.Active,
            IsPlatformCredentialsAllowed = registration.IsPlatformCredentialsAllowed,
            CreatedAt = now,
        };
        db.Tenants.Add(row);

        return await SaveAsync(row.ToModel, () => RegistrationErrors.TenantSlugTaken(slug!), cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Result<TenantModel>> GetTenantAsync(Guid tenantId, CancellationToken cancellationToken = default) =>
        await db.Tenants.AsNoTracking().SingleOrDefaultAsync(row => row.Id == tenantId, cancellationToken) is { } row
            ? Result<TenantModel>.Ok(row.ToModel())
            : Result<TenantModel>.Fail(RegistrationErrors.TenantNotFound(tenantId));

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<TenantModel>>> ListTenantsAsync(CancellationToken cancellationToken = default)
    {
        var rows = await db.Tenants.AsNoTracking().OrderBy(row => row.Slug).ToListAsync(cancellationToken);

        return Result<IReadOnlyList<TenantModel>>.Ok([.. rows.Select(row => row.ToModel())]);
    }

    /// <inheritdoc />
    public async Task<Result<IssuedApiKeyModel>> IssueApiKeyAsync(Guid tenantId, ApiKeyIssue issue, CancellationToken cancellationToken = default)
    {
        if (!await db.Tenants.AnyAsync(row => row.Id == tenantId, cancellationToken))
            return Result<IssuedApiKeyModel>.Fail(RegistrationErrors.TenantNotFound(tenantId));

        var now = clock.UtcNow;

        if (RegistrationRules.ValidateApiKeyIssue(issue, now) is { } error)
            return Result<IssuedApiKeyModel>.Fail(error);

        var secret = Secrets.Create();
        var row = new ApiKeyEntity
        {
            Id = Guid.CreateVersion7(now),
            TenantId = tenantId,
            Name = issue.Name.Trim(),
            Prefix = secret.Prefix,
            Hash = secret.Hash,
            Scopes = [.. issue.Scopes.Distinct(StringComparer.Ordinal)],
            CreatedAt = now,
            ExpiresAt = issue.ExpiresAtUtc is { } expires ? expires.ToUniversalTime().ToMicroseconds() : null,
        };
        db.ApiKeys.Add(row);
        await db.SaveChangesAsync(cancellationToken);

        return Result<IssuedApiKeyModel>.Ok(new IssuedApiKeyModel { Key = row.ToModel(), Secret = secret.Secret });
    }

    /// <inheritdoc />
    public async Task<Result<ApiKeyModel>> GetApiKeyAsync(Guid keyId, CancellationToken cancellationToken = default) =>
        await db.ApiKeys.AsNoTracking().SingleOrDefaultAsync(row => row.Id == keyId, cancellationToken) is { } row
            ? Result<ApiKeyModel>.Ok(row.ToModel())
            : Result<ApiKeyModel>.Fail(RegistrationErrors.ApiKeyNotFound(keyId));

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<ApiKeyModel>>> ListApiKeysAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        if (!await db.Tenants.AnyAsync(row => row.Id == tenantId, cancellationToken))
            return Result<IReadOnlyList<ApiKeyModel>>.Fail(RegistrationErrors.TenantNotFound(tenantId));

        var rows = await db.ApiKeys.AsNoTracking()
            .Where(row => row.TenantId == tenantId)
            .OrderBy(row => row.CreatedAt).ThenBy(row => row.Id)
            .ToListAsync(cancellationToken);

        return Result<IReadOnlyList<ApiKeyModel>>.Ok([.. rows.Select(row => row.ToModel())]);
    }

    /// <inheritdoc />
    public async Task<Result<ApiKeyModel>> RevokeApiKeyAsync(Guid tenantId, Guid keyId, CancellationToken cancellationToken = default)
    {
        var now = clock.UtcNow;
        // One statement, so callers at once keep the first one's time: every answer names the moment the key stopped working.
        await db.ApiKeys.Where(key => key.Id == keyId && key.TenantId == tenantId && key.RevokedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(key => key.RevokedAt, now), cancellationToken);
        var row = await db.ApiKeys.AsNoTracking().SingleOrDefaultAsync(key => key.Id == keyId && key.TenantId == tenantId, cancellationToken);

        return row is null ? Result<ApiKeyModel>.Fail(RegistrationErrors.ApiKeyNotFound(keyId)) : Result<ApiKeyModel>.Ok(row.ToModel());
    }

    /// <inheritdoc />
    public async Task<Result<ContentSourceModel>> GetContentSourceAsync(Guid contentSourceId, CancellationToken cancellationToken = default)
    {
        var row = await settings.GetByContentSourceIdAsync(contentSourceId, cancellationToken);

        if (row is null)
            return Result<ContentSourceModel>.Fail(RegistrationErrors.ContentSourceNotFound(contentSourceId));

        return Result<ContentSourceModel>.Ok(await ToModelAsync(row, cancellationToken));
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<ContentSourceModel>>> ListContentSourcesAsync(CancellationToken cancellationToken = default) =>
        Result<IReadOnlyList<ContentSourceModel>>.Ok(await ListModelsAsync(cancellationToken));

    /// <summary>Builds a source's model with its catalog entry's on/off state.</summary>
    private async Task<ContentSourceModel> ToModelAsync(ContentSourceSettingsEntity row, CancellationToken cancellationToken)
    {
        var isTurnedOn = row.CatalogKey is not { } key
            || !await db.CatalogRecords.AnyAsync(record => record.Key == key && !record.IsTurnedOn, cancellationToken);
        return row.ToModel(isTurnedOn);
    }

    /// <summary>Builds every source's model in key order, each with its catalog entry's on/off state.</summary>
    private async Task<IReadOnlyList<ContentSourceModel>> ListModelsAsync(CancellationToken cancellationToken)
    {
        var rows = await settings.GetAllAsync(cancellationToken);
        var offKeys = await db.CatalogRecords.Where(record => !record.IsTurnedOn).Select(record => record.Key).ToListAsync(cancellationToken);
        var off = offKeys.ToHashSet(StringComparer.Ordinal);
        return [.. rows
            .OrderBy(row => row.ContentSource!.Key.Value, StringComparer.Ordinal)
            .Select(row => row.ToModel(row.CatalogKey is not { } key || !off.Contains(key)))];
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<ContentPublisherDto>>> ListContentPublishersAsync(CancellationToken cancellationToken = default)
    {
        var rows = await publishers.GetAllAsync(cancellationToken);
        return Result<IReadOnlyList<ContentPublisherDto>>.Ok([.. rows
            .OrderBy(row => row.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(row => row.Id)
            .Select(row => row.ToDto())]);
    }

    /// <inheritdoc />
    public async Task<Result<PipelineModel>> DeclarePipelineAsync(PipelineDeclaration declaration, CancellationToken cancellationToken = default)
    {
        var source = await db.ContentSourceSettings.AsNoTracking().SingleOrDefaultAsync(row => row.ContentSourceId == declaration.ContentSourceId, cancellationToken);

        if (source is null)
            return Result<PipelineModel>.Fail(RegistrationErrors.ContentSourceNotFound(declaration.ContentSourceId));
        if (RegistrationRules.ValidatePipeline(declaration, clock.UtcNow, key => CaptureProcessors.IsRegistered(keyedServices, key)) is { } pipelineError)
            return Result<PipelineModel>.Fail(pipelineError);
        if (await ValidateProcessSchedulesAsync(source, declaration.Schedules, [], cancellationToken) is { } processingError)
            return Result<PipelineModel>.Fail(processingError);

        var (scopeKey, scopeError) = RegistrationRules.CanonicalScopeKey(declaration.Scope);

        if (scopeError is not null)
            return Result<PipelineModel>.Fail(scopeError);
        var (scope, parameterError) = RegistrationRules.NormalizeScope(declaration.Scope ?? new());
        if (parameterError is not null)
            return Result<PipelineModel>.Fail(parameterError);
        if (ValidateContentSourcePipeline(source, scope!, declaration.Limits)
            is Result.Failure { Error: var adapterError })
            return Result<PipelineModel>.Fail(adapterError);
        if (await db.Pipelines.AnyAsync(
                row => row.ContentSourceId == declaration.ContentSourceId && row.ScopeKey == scopeKey,
                cancellationToken))
            return Result<PipelineModel>.Fail(RegistrationErrors.PipelineExists(scopeKey!));

        var now = clock.UtcNow;
        var pipeline = new PipelineEntity
        {
            Id = Guid.CreateVersion7(now),
            
            ContentSourceId = declaration.ContentSourceId,
            ScopeKey = scopeKey!,
            Scope = StoreJson.Write(scope!),
            Name = declaration.Name?.Trim(),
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
        var result = await SaveAsync(() => pipeline.ToModel(schedules), () => RegistrationErrors.PipelineExists(scopeKey!), cancellationToken);
        if (result is Result<PipelineModel>.Success)
        {
            if (schedules.Any(row => row.Type == WorkType.Check))
                await StoredLinkChecks.EnableAsync(db, readers, source.ToModel(), cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return result;
    }

    /// <inheritdoc />
    public async Task<Result<PipelineModel>> UpdatePipelineAsync(Guid pipelineId, PipelineUpdate update, CancellationToken cancellationToken = default)
    {
        if (update.Scope is null || update.Schedules is null)
            return Result<PipelineModel>.Fail(RegistrationErrors.Invalid("Scope and schedules are required."));

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        // Use the scheduler's gate before the pipeline lock, so an edited cadence cannot race a frozen run.
        await db.Database.ExecuteSqlRawAsync(
            AdvisoryLocks.LockScheduler, cancellationToken);
        // Before the pipeline row, as in a capture's save.
        if (update.Schedules.Any(spec => spec.Type == WorkType.Check))
            await db.Database.ExecuteSqlRawAsync(AdvisoryLocks.LockPosts, cancellationToken);
        var pipeline = await PostgresPipelineRepository.GetByIdForUpdateAsync(db, pipelineId, isTracked: true, cancellationToken);

        if (pipeline is null)
            return Result<PipelineModel>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));

        await db.Entry(pipeline).ReloadAsync(cancellationToken);
        var source = await db.ContentSourceSettings.AsNoTracking().SingleAsync(row => row.ContentSourceId == pipeline.ContentSourceId, cancellationToken);
        var schedules = await db.Schedules.Where(row => row.PipelineId == pipelineId).ToListAsync(cancellationToken);
        foreach (var row in schedules)
            await db.Entry(row).ReloadAsync(cancellationToken);
        var disabledStages = schedules.Where(row => row.ToModel().Stage?.IsDisabled is true)
            .Select(row => row.Type).ToHashSet();
        var declaration = new PipelineDeclaration
        {
            ContentSourceId = pipeline.ContentSourceId,
            Name = update.Name, Scope = update.Scope, Schedules = update.Schedules,
        };

        if (RegistrationRules.ValidatePipeline(declaration, clock.UtcNow, key => CaptureProcessors.IsRegistered(keyedServices, key),
                disabledStages) is { } error)
            return Result<PipelineModel>.Fail(error);
        if (await ValidateProcessSchedulesAsync(source, update.Schedules,
            schedules.Select(row => row.ToModel()).ToArray(), cancellationToken) is { } processingError)
            return Result<PipelineModel>.Fail(processingError);

        var (scopeKey, scopeError) = RegistrationRules.CanonicalScopeKey(update.Scope);

        if (scopeError is not null)
            return Result<PipelineModel>.Fail(scopeError);
        if (pipeline.TargetKey is { } targetKey && scopeKey != pipeline.ScopeKey)
            return Result<PipelineModel>.Fail(RegistrationErrors.PipelineScopePlanned(targetKey));

        var storedLimits = StoreJson.Read(pipeline.Limits, new PipelineLimits());
        var (limits, limitsError) = RegistrationRules.MergeLimits(storedLimits, update.Limits);

        if (limitsError is not null)
            return Result<PipelineModel>.Fail(limitsError);
        // The stored scope stated again is left as it is, so a row the rules now refuse can still be edited.
        var scope = StoreJson.Read(pipeline.Scope, new PipelineScope());
        bool isSameScope = RegistrationRules.IsSameScope(scope, update.Scope);
        if (!isSameScope)
        {
            var (stated, parameterError) = RegistrationRules.NormalizeScope(update.Scope);
            if (parameterError is not null)
                return Result<PipelineModel>.Fail(parameterError);
            scope = stated!;
        }
        // A stored scope its adapter no longer takes can still be renamed or turned off.
        if ((!isSameScope || limits != storedLimits)
            && ValidateContentSourcePipeline(source, scope, limits) is Result.Failure { Error: var adapterError })
            return Result<PipelineModel>.Fail(adapterError);
        if (await db.Pipelines.AnyAsync(row => row.Id != pipelineId
                && row.ContentSourceId == pipeline.ContentSourceId && row.ScopeKey == scopeKey, cancellationToken))
            return Result<PipelineModel>.Fail(RegistrationErrors.PipelineExists(scopeKey!));

        foreach (var row in schedules)
        {
            if (update.Schedules.All(spec => spec.Type != row.Type))
            {
                Switch(row, isEnabled: false);
                row.NextDueAt = null;
            }
        }
        bool isTurnedOn = false;
        bool enablesCheck = false;
        foreach (var spec in update.Schedules)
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
        pipeline.ScopeKey = scopeKey!;
        if (update.Limits is not null)
            pipeline.Limits = StoreJson.Write(limits);
        // Before the row takes its full lock: a saved processing result holds its link and then asks for the pipeline's key.
        if (enablesCheck)
            await StoredLinkChecks.EnableAsync(db, readers, source.ToModel(), cancellationToken);
        var result = await SaveAsync(() => pipeline.ToModel(schedules), () => RegistrationErrors.PipelineExists(scopeKey!), cancellationToken);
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
    public async Task<Result<IReadOnlyList<PipelineModel>>> ListPipelinesAsync(CancellationToken cancellationToken = default)
    {
        var rows = await db.Pipelines.AsNoTracking()
            .OrderBy(row => row.CreatedAt).ThenBy(row => row.Id)
            .ToListAsync(cancellationToken);
        var ids = rows.Select(row => row.Id).ToList();
        var schedules = (await db.Schedules.AsNoTracking().Where(schedule => ids.Contains(schedule.PipelineId)).ToListAsync(cancellationToken))
            .ToLookup(schedule => schedule.PipelineId);

        return Result<IReadOnlyList<PipelineModel>>.Ok([.. rows.Select(row => row.ToModel(schedules[row.Id]))]);
    }

    /// <summary>Turns a row on or off as an operator does; a row that was on remembers when it went off.</summary>
    private void Switch(ScheduleEntity row, bool isEnabled)
    {
        row.TurnedOffAt = isEnabled ? null : row.IsEnabled ? clock.UtcNow : row.TurnedOffAt;
        row.IsEnabled = isEnabled;
    }

    /// <summary>Saves the pending rows; a raced unique violation maps to <paramref name="conflict"/>.</summary>
    private async Task<Result<T>> SaveAsync<T>(Func<T> model, Func<AppError> conflict, CancellationToken cancellationToken) where T : notnull
    {
        try
        {
            await NewPipelines.SaveAsync(db, cancellationToken);

            return Result<T>.Ok(model());
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: UniqueViolation })
        {
            db.ChangeTracker.Clear();
            return Result<T>.Fail(conflict());
        }
    }
}
