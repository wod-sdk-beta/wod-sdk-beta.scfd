using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Foundation.Validation;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence.Entities;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.PostPublishers;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Identity.ApiKeys;
using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Models;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Registration;

/// <summary>Integrates the registry over the module's store: validates, normalizes and writes the registry tables.</summary>
/// <remarks>Duplicates are checked before the insert for a readable error, and the unique indexes catch the race.</remarks>
internal sealed class ModuleRegistrationBroker(ScfdDbContext db, TimeProvider time, PostSourceSectionRegistration sections,
    PostgresPostPublisherRepository publishers, PostgresPostSourceRepository sources, IServiceProviderIsKeyedService keyedServices, IServiceProvider services,
    IEnumerable<ISourceAdapter> adapters, IValidator<PostPublisherSpec> publisherValidator, IValidator<PostSourceSpec> sourceValidator)
    : IRegistrationBroker, IPostSourceDeclarations
{
    /// <summary>Holds PostgreSQL's unique-violation state.</summary>
    private const string UniqueViolation = "23505";

    /// <summary>Holds PostgreSQL's foreign-key-violation state.</summary>
    private const string ForeignKeyViolation = "23503";

    /// <summary>Holds the name of the foreign key from a source's retention class to the seeded retention policies.</summary>
    private const string PostSourceRetentionConstraint = "fk_post_sources_retention";

    /// <summary>Holds the name of the unique constraint on a source's type and address.</summary>
    private const string PostSourceAddressConstraint = "ux_post_sources_address";

    private async Task<Result> ValidatePostSourcePipelineAsync(PostSourceEntity source, PipelineScope scope, PipelineLimits limits,
        CancellationToken ct)
    {
        var checkPolicy = source.CheckPolicyId is { } id
            ? await db.CheckPolicies.AsNoTracking().Where(policy => policy.Id == id).Select(policy => policy.Key).SingleOrDefaultAsync(ct)
            : null;
        PostSourceModel model = source.ToModel(checkPolicy);
        return adapters.LastOrDefault(adapter => adapter.CanServe(model)) is IPostSourcePipelineValidator validator
            ? validator.ValidatePipeline(model, scope, limits) : Result.Ok();
    }

    private async Task<AppError?> ValidateProcessSchedulesAsync(PostSourceEntity source,
        IReadOnlyList<ScheduleDeclaration> schedules, IReadOnlyList<ScheduleModel> previous, CancellationToken ct)
    {
        foreach (var schedule in schedules.Where(item => item.Type == WorkType.PostContentProcessing && item.IsEnabled && item.ModeType != ScheduleModeType.Manual))
        {
            var old = previous.FirstOrDefault(item => item.Type == WorkType.PostContentProcessing)?.Stage;
            var options = schedule.Stage ?? old ?? new PipelineStageOptions();

            if ((options.IsDisabled ?? old?.IsDisabled) is true || CaptureProcessors.ResolveKey(options) == ICaptureProcessor.DefaultKey)
                continue;

            var checkPolicy = source.CheckPolicyId is { } id
                ? await db.CheckPolicies.AsNoTracking().Where(policy => policy.Id == id).Select(policy => policy.Key).SingleOrDefaultAsync(ct)
                : null;

            if (await CaptureProcessors.PreflightAsync(CaptureProcessors.Resolve(services, options), source.ToModel(checkPolicy), options, ct,
                    automatic: true) is { } error)
                return error;
        }

        return null;
    }

    /// <summary>Mints SCFD-shaped secrets with core's factory, independent of any key scheme the host registers.</summary>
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

        var now = Now();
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

        var now = Now();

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
            ExpiresAt = issue.ExpiresAtUtc is { } expires ? ToMicroseconds(expires.ToUniversalTime()) : null,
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
        var row = await db.ApiKeys.SingleOrDefaultAsync(key => key.Id == keyId && key.TenantId == tenantId, cancellationToken);

        if (row is null)
            return Result<ApiKeyModel>.Fail(RegistrationErrors.ApiKeyNotFound(keyId));

        if (row.RevokedAt is null)
        {
            row.RevokedAt = Now();
            await db.SaveChangesAsync(cancellationToken);
        }

        return Result<ApiKeyModel>.Ok(row.ToModel());
    }

    /// <inheritdoc />
    public async Task<Result<PostSourceModel>> DeclarePostSourceAsync(PostSourceRegistration declaration, CancellationToken cancellationToken = default)
    {
        if (sourceValidator.Validate(declaration.Spec) is { } validationError)
            return Result<PostSourceModel>.Fail(validationError);

        var spec = declaration.Spec;

        var (url, urlError) = RegistrationRules.NormalizeUrl(spec.Type, spec.Url);

        if (urlError is not null)
            return Result<PostSourceModel>.Fail(urlError);

        var (name, nameError) = RegistrationRules.NormalizeName(spec.Name, PostSourceConstants.MaxNameLength);

        if (nameError is not null)
            return Result<PostSourceModel>.Fail(nameError);

        if (RegistrationRules.ValidateDeclaredPostSource(declaration) is { } gateError)
            return Result<PostSourceModel>.Fail(gateError);
        if (RegistrationRules.ValidatePostSource(declaration) is { } postSourceError)
            return Result<PostSourceModel>.Fail(postSourceError);
        if (!await publishers.ExistsAsync(declaration.PostPublisherId, cancellationToken))
            return Result<PostSourceModel>.Fail(RegistrationRules.PublisherNotDeclared(spec.Key, declaration.PostPublisherId));
        if (await sources.ExistsAsync(spec.Key, cancellationToken))
            return Result<PostSourceModel>.Fail(RegistrationErrors.PostSourceExists(spec.Key));
        if (await sources.IsAddressTakenAsync(spec.Type, url!.AbsoluteUri, cancellationToken))
            return Result<PostSourceModel>.Fail(RegistrationErrors.PostSourceAddressTaken(spec.Type, url.AbsoluteUri));

        Guid? checkPolicyId = declaration.CheckPolicy is { } checkPolicy
            ? await db.CheckPolicies.Where(row => row.Key == checkPolicy).Select(row => (Guid?)row.Id).SingleOrDefaultAsync(cancellationToken)
            : null;

        if (declaration.CheckPolicy is not null && checkPolicyId is null)
            return Result<PostSourceModel>.Fail(RegistrationErrors.Invalid($"The check policy '{declaration.CheckPolicy}' is not seeded."));

        var now = Now();
        var row = new PostSourceEntity
        {
            Id = Guid.CreateVersion7(now),
            Key = spec.Key,
            Type = spec.Type,
            Url = url!.AbsoluteUri,
            ReadMethod = spec.ReadMethod,
            Name = name!,
            PostPublisherId = declaration.PostPublisherId,
            Permission = declaration.Permission,
            ModelProcessingModeType = declaration.ModelProcessingModeType,
            RobotsPolicyType = declaration.RobotsPolicyType,
            RetentionClass = declaration.RetentionClass,
            CheckPolicyId = checkPolicyId,
            CapabilityPolicy = StoreJson.Write(declaration.CapabilityPolicy ?? new CapabilityPolicy()),
            Status = PostSourceStatus.Active,
            StateSince = now,
            IsDeclared = true,
            CreatedAt = now,
        };
        sources.Add(row);
        await sections.StageAsync(row.ToModel(declaration.CheckPolicy), cancellationToken);

        return await SaveAsync(() => row.ToModel(declaration.CheckPolicy), violation => violation.ConstraintName == PostSourceAddressConstraint
            ? RegistrationErrors.PostSourceAddressTaken(spec.Type, url.AbsoluteUri)
            : RegistrationErrors.PostSourceExists(spec.Key), cancellationToken,
            () => RegistrationErrors.Invalid($"The retention class '{declaration.RetentionClass}' is not seeded."));
    }

    /// <inheritdoc />
    public async Task<Result<PostSourceModel>> GetPostSourceAsync(Guid postSourceId, CancellationToken cancellationToken = default)
    {
        var row = await sources.GetByIdAsync(postSourceId, cancellationToken);

        if (row is null)
            return Result<PostSourceModel>.Fail(RegistrationErrors.PostSourceNotFound(postSourceId));

        return Result<PostSourceModel>.Ok(await sources.GetModelAsync(row, cancellationToken));
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<PostSourceModel>>> ListPostSourcesAsync(CancellationToken cancellationToken = default) =>
        Result<IReadOnlyList<PostSourceModel>>.Ok(await sources.GetAllAsync(cancellationToken));

    /// <inheritdoc />
    public async Task<Result<PostSourceModel>> UpdatePostSourceAsync(Guid postSourceId, PostSourceUpdate update, CancellationToken cancellationToken = default)
    {
        var (mode, hasModeConflict) = update.ResolveModelProcessing();

        if (hasModeConflict)
            return Result<PostSourceModel>.Fail(RegistrationErrors.Invalid("Set modelProcessing, or isAiAllowed that agrees with it."));
        if (mode is { } requested && !Enum.IsDefined(requested))
            return Result<PostSourceModel>.Fail(RegistrationErrors.Invalid("Model processing is off, manual or auto."));

        string? displayName = null;
        if (update.Name is not null)
        {
            var (name, nameError) = RegistrationRules.NormalizeName(update.Name, PostSourceConstants.MaxNameLength);

            if (nameError is not null)
                return Result<PostSourceModel>.Fail(nameError);

            displayName = name;
        }

        // Queue creation and source pauses share this transaction lock, so a successful pause cannot race a new run.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (update.IsPaused is not null || mode is not null)
            await db.Database.ExecuteSqlRawAsync(AdvisoryLocks.LockScheduler, cancellationToken);
        var row = await sources.GetByIdForUpdateAsync(postSourceId, cancellationToken);

        if (row is null)
            return Result<PostSourceModel>.Fail(RegistrationErrors.PostSourceNotFound(postSourceId));

        if (update.IsPaused is not null && row.Status is not (PostSourceStatus.Active or PostSourceStatus.Paused))
            return Result<PostSourceModel>.Fail(AppErrorFactory.Conflict("The source cannot change its master pause while unavailable or retired."));

        if (update.PostPublisherId is { } postPublisherId)
        {
            if (!await publishers.ExistsAsync(postPublisherId, cancellationToken))
                return Result<PostSourceModel>.Fail(RegistrationErrors.PostPublisherNotFound(postPublisherId));

            row.PostPublisherId = postPublisherId;
        }

        if (displayName is not null)
            row.Name = displayName;
        if (update.IsPaused is { } isPaused && row.Status != (isPaused ? PostSourceStatus.Paused : PostSourceStatus.Active))
        {
            row.Status = isPaused ? PostSourceStatus.Paused : PostSourceStatus.Active;
            row.StateSince = Now();
        }
        if (mode is { } processing)
            row.ModelProcessingModeType = processing;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return Result<PostSourceModel>.Ok(await sources.GetModelAsync(row, cancellationToken));
    }

    /// <inheritdoc />
    public async Task<Result<PostPublisherModel>> DeclarePostPublisherAsync(PostPublisherSpec spec, CancellationToken cancellationToken = default)
    {
        if (publisherValidator.Validate(spec) is { } error)
            return Result<PostPublisherModel>.Fail(error);

        var publisher = await publishers.GetOrCreateAsync(spec.Key, spec.Name, spec.Description, cancellationToken);
        return Result<PostPublisherModel>.Ok(publisher.ToModel());
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<PostPublisherModel>>> ListPostPublishersAsync(CancellationToken cancellationToken = default)
    {
        var rows = await publishers.GetAllAsync(cancellationToken);
        return Result<IReadOnlyList<PostPublisherModel>>.Ok([.. rows.Select(row => row.ToModel())]);
    }

    /// <inheritdoc />
    public async Task<Result<PipelineModel>> DeclarePipelineAsync(PipelineDeclaration declaration, CancellationToken cancellationToken = default)
    {
        var source = await db.PostSources.AsNoTracking().SingleOrDefaultAsync(row => row.Id == declaration.PostSourceId, cancellationToken);

        if (source is null)
            return Result<PipelineModel>.Fail(RegistrationErrors.PostSourceNotFound(declaration.PostSourceId));
        if (PipelineRules.ValidatePostSource(source.Permission) is { } postSourceError)
            return Result<PipelineModel>.Fail(postSourceError);
        if (RegistrationRules.ValidatePipeline(declaration, key => CaptureProcessors.IsRegistered(keyedServices, key)) is { } pipelineError)
            return Result<PipelineModel>.Fail(pipelineError);
        if (await ValidateProcessSchedulesAsync(source, declaration.Schedules, [], cancellationToken) is { } processingError)
            return Result<PipelineModel>.Fail(processingError);

        var (scopeKey, scopeError) = RegistrationRules.CanonicalScopeKey(declaration.Scope);

        if (scopeError is not null)
            return Result<PipelineModel>.Fail(scopeError);
        if (await ValidatePostSourcePipelineAsync(source, declaration.Scope ?? new(), declaration.Limits, cancellationToken)
            is Result.Failure { Error: var adapterError })
            return Result<PipelineModel>.Fail(adapterError);
        if (await db.Pipelines.AnyAsync(
                row => row.PostSourceId == declaration.PostSourceId && row.ScopeKey == scopeKey,
                cancellationToken))
            return Result<PipelineModel>.Fail(RegistrationErrors.PipelineExists(scopeKey!));

        var now = Now();
        var pipeline = new PipelineEntity
        {
            Id = Guid.CreateVersion7(now),
            
            PostSourceId = declaration.PostSourceId,
            ScopeKey = scopeKey!,
            Scope = StoreJson.Write(declaration.Scope ?? new PipelineScope()),
            Name = declaration.Name?.Trim(),
            Status = PipelineRules.InitialState(source.Permission),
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
        db.Pipelines.Add(pipeline);
        db.Schedules.AddRange(schedules);

        return await SaveAsync(() => pipeline.ToModel(schedules), () => RegistrationErrors.PipelineExists(scopeKey!), cancellationToken);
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
        var pipeline = await RelationalQueryableExtensions.FromSql(db.Pipelines,
            $"SELECT * FROM scfd.pipelines WHERE id = {pipelineId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken);

        if (pipeline is null)
            return Result<PipelineModel>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));

        await db.Entry(pipeline).ReloadAsync(cancellationToken);
        var source = await db.PostSources.AsNoTracking().SingleAsync(row => row.Id == pipeline.PostSourceId, cancellationToken);
        var schedules = await db.Schedules.Where(row => row.PipelineId == pipelineId).ToListAsync(cancellationToken);
        foreach (var row in schedules)
            await db.Entry(row).ReloadAsync(cancellationToken);
        var disabledStages = schedules.Where(row => row.ToModel().Stage?.IsDisabled is true)
            .Select(row => row.Type).ToHashSet();
        var declaration = new PipelineDeclaration
        {
            PostSourceId = pipeline.PostSourceId,
            Name = update.Name, Scope = update.Scope, Schedules = update.Schedules,
        };

        if ((PipelineRules.ValidatePostSource(source.Permission)
            ?? RegistrationRules.ValidatePipeline(declaration, key => CaptureProcessors.IsRegistered(keyedServices, key),
                disabledStages)) is { } error)
            return Result<PipelineModel>.Fail(error);
        if (await ValidateProcessSchedulesAsync(source, update.Schedules,
            schedules.Select(row => row.ToModel()).ToArray(), cancellationToken) is { } processingError)
            return Result<PipelineModel>.Fail(processingError);

        var (scopeKey, scopeError) = RegistrationRules.CanonicalScopeKey(update.Scope);

        if (scopeError is not null)
            return Result<PipelineModel>.Fail(scopeError);

        var (limits, limitsError) = RegistrationRules.MergeLimits(StoreJson.Read(pipeline.Limits, new PipelineLimits()), update.Limits);

        if (limitsError is not null)
            return Result<PipelineModel>.Fail(limitsError);
        if (await ValidatePostSourcePipelineAsync(source, update.Scope, limits, cancellationToken)
            is Result.Failure { Error: var adapterError })
            return Result<PipelineModel>.Fail(adapterError);
        if (await db.Pipelines.AnyAsync(row => row.Id != pipelineId
                && row.PostSourceId == pipeline.PostSourceId && row.ScopeKey == scopeKey, cancellationToken))
            return Result<PipelineModel>.Fail(RegistrationErrors.PipelineExists(scopeKey!));

        foreach (var row in schedules)
        {
            if (update.Schedules.All(spec => spec.Type != row.Type))
            {
                row.IsEnabled = false;
                row.NextDueAt = null;
            }
        }
        bool isTurnedOn = false;
        foreach (var spec in update.Schedules)
        {
            var row = schedules.SingleOrDefault(candidate => candidate.Type == spec.Type);
            bool existed = row is not null;
            if (row is null)
            {
                row = new ScheduleEntity
                {
                    Id = Guid.CreateVersion7(Now()), PipelineId = pipelineId,
                    Type = spec.Type, ModeType = spec.ModeType, TimeZone = spec.TimeZone, IsEnabled = spec.IsEnabled, CreatedAt = Now(),
                };
                schedules.Add(row);
                db.Schedules.Add(row);
            }
            // Keep due times when only the name or URL changes; cadence edits are recomputed from the next tick.
            var previous = row.ToModel();
            var stage = spec.Stage is { } options
                ? options with { IsDisabled = options.IsDisabled ?? previous.Stage?.IsDisabled }
                : null;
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
            row.ModeType = spec.ModeType;
            row.EveryInterval = spec.Every;
            row.MaxInterval = spec.MaxEvery;
            row.Cron = spec.Cron?.Trim();
            row.TimeZone = spec.TimeZone;
            row.WindowStart = spec.Window?.Start;
            row.WindowEnd = spec.Window?.End;
            row.IsEnabled = spec.IsEnabled;
            if (stage is not null)
                row.StageOptions = StoreJson.Write(stage);
            if (changed)
                row.NextDueAt = null;
        }
        if (isTurnedOn)
        {
            pipeline.FailuresSince = Now();
            pipeline.AutoOffAt = null;
            pipeline.AutoOffRunId = null;
            pipeline.AutoOffFailures = null;
            pipeline.AutoOffReason = null;
        }
        pipeline.Name = update.Name?.Trim();
        pipeline.Scope = StoreJson.Write(update.Scope);
        pipeline.ScopeKey = scopeKey!;
        if (update.Limits is not null)
            pipeline.Limits = StoreJson.Write(limits);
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

    /// <summary>Reads the clock at PostgreSQL's microsecond precision, so a written row reads back unchanged.</summary>
    private DateTimeOffset Now() => ToMicroseconds(time.GetUtcNow());

    /// <summary>Drops the ticks below a microsecond, which timestamptz does not keep.</summary>
    private static DateTimeOffset ToMicroseconds(DateTimeOffset value) => value.AddTicks(-(value.Ticks % 10));

    /// <summary>Saves the pending rows, mapping a unique violation that raced the pre-check to <paramref name="conflict"/>.</summary>
    private Task<Result<T>> SaveAsync<T>(Func<T> model, Func<AppError> conflict, CancellationToken cancellationToken) where T : notnull =>
        SaveAsync(model, _ => conflict(), cancellationToken);

    /// <summary>Saves the pending rows, mapping a unique violation that raced the pre-check to <paramref name="conflict"/>
    /// and, when <paramref name="unseededRetention"/> is given, a retention class the store does not seed to it.</summary>
    private async Task<Result<T>> SaveAsync<T>(Func<T> model, Func<PostgresException, AppError> conflict, CancellationToken cancellationToken,
        Func<AppError>? unseededRetention = null) where T : notnull
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);

            return Result<T>.Ok(model());
        }
        catch (DbUpdateException exception) when (unseededRetention is not null
            && exception.InnerException is PostgresException { SqlState: ForeignKeyViolation, ConstraintName: PostSourceRetentionConstraint })
        {
            db.ChangeTracker.Clear();
            return Result<T>.Fail(unseededRetention());
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: UniqueViolation } violation)
        {
            db.ChangeTracker.Clear();
            return Result<T>.Fail(conflict(violation));
        }
    }
}
