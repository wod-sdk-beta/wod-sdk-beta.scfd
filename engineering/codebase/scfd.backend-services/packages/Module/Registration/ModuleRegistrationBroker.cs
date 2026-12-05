using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence.Rows;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Identity.ApiKeys;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Registration;

/// <summary>Integrates the registry over the module's store: validates, normalizes and writes the registry tables.</summary>
/// <remarks>Duplicates are checked before the insert for a readable error, and the unique indexes catch the race.</remarks>
internal sealed class ModuleRegistrationBroker(ScfdDbContext db, TimeProvider time, PostSourceSectionRegistration sections,
    IServiceProviderIsKeyedService keyedServices, IServiceProvider services, IEnumerable<ISourceAdapter> adapters) : IRegistrationBroker
{
    /// <summary>Holds PostgreSQL's unique-violation state.</summary>
    private const string UniqueViolation = "23505";

    private async Task<Result> ValidatePostSourcePipelineAsync(PostSourceRow source, PipelineScope scope, PipelineLimits limits,
        CancellationToken ct)
    {
        var checkPolicy = source.CheckPolicyId is { } id
            ? await db.CheckPolicies.AsNoTracking().Where(policy => policy.Id == id).Select(policy => policy.Key).SingleOrDefaultAsync(ct)
            : null;
        PostSourceModel model = source.ToModel(checkPolicy);
        return adapters.LastOrDefault(adapter => adapter.Serves(model)) is IPostSourcePipelineValidator validator
            ? validator.ValidatePipeline(model, scope, limits) : Result.Ok();
    }

    private async Task<AppError?> ValidateProcessSchedulesAsync(PostSourceRow source,
        IReadOnlyList<ScheduleDeclaration> schedules, IReadOnlyList<ScheduleModel> previous, CancellationToken ct)
    {
        foreach (var schedule in schedules.Where(item => item.Kind == WorkKind.PostContentProcessing && item.Enabled && item.Mode != ScheduleMode.Manual))
        {
            var old = previous.FirstOrDefault(item => item.Kind == WorkKind.PostContentProcessing)?.Stage;
            var options = schedule.Stage ?? old ?? new PipelineStageOptions();

            if ((options.Disabled ?? old?.Disabled) is true || CaptureProcessors.ResolveKey(options) == ICaptureProcessor.DefaultKey)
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
        var row = new TenantRow
        {
            Id = Guid.CreateVersion7(now),
            Slug = slug!,
            Name = name!,
            State = TenantState.Active,
            PlatformCredentialsAllowed = registration.PlatformCredentialsAllowed,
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
        var row = new ApiKeyRow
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
    public async Task<Result<PostSourceModel>> RegisterPostSourceAsync(PostSourceRegistration registration, CancellationToken cancellationToken = default)
    {
        var (handle, handleError) = RegistrationRules.NormalizeHandle(registration.Family, registration.Handle);

        if (handleError is not null)
            return Result<PostSourceModel>.Fail(handleError);

        if (RegistrationRules.ValidatePostSource(registration) is { } postSourceError)
            return Result<PostSourceModel>.Fail(postSourceError);
        if (await db.PostSources.AnyAsync(
                row => row.Family == registration.Family && row.Handle == handle,
                cancellationToken))
            return Result<PostSourceModel>.Fail(RegistrationErrors.PostSourceExists(handle!));

        Guid? checkPolicyId = registration.CheckPolicy is { } checkPolicy
            ? await db.CheckPolicies.Where(row => row.Key == checkPolicy).Select(row => (Guid?)row.Id).SingleOrDefaultAsync(cancellationToken)
            : null;

        if (registration.CheckPolicy is not null && checkPolicyId is null)
            return Result<PostSourceModel>.Fail(RegistrationErrors.Invalid($"The check policy '{registration.CheckPolicy}' is not seeded."));

        Guid postPublisherId;

        if (registration.PostPublisherId is { } named)
        {
            if (!await db.PostPublishers.AnyAsync(publisher => publisher.Id == named, cancellationToken))
                return Result<PostSourceModel>.Fail(RegistrationErrors.PostPublisherNotFound(named));

            postPublisherId = named;
        }
        else
        {
            // Declared before the source is tracked: a declaration that races another clears the change tracker.
            var declared = await DeclarePostPublisherAsync(RegistrationRules.SitePublisher(handle!), cancellationToken);

            if (declared is not Result<PostPublisherModel>.Success { Value: var site })
                return Result<PostSourceModel>.Fail(((Result<PostPublisherModel>.Failure)declared).Error);

            postPublisherId = site.Id;
        }

        var now = Now();
        var row = new PostSourceRow
        {
            Id = Guid.CreateVersion7(now),
            
            Family = registration.Family,
            Handle = handle!,
            PostPublisherId = postPublisherId,
            Posture = registration.Posture,
            Permission = registration.Permission,
            ModelProcessing = registration.ModelProcessing,
            RobotsPolicy = registration.RobotsPolicy,
            Authority = (short)registration.Authority,
            RetentionClass = registration.RetentionClass,
            CheckPolicyId = checkPolicyId,
            CapabilityPolicy = StoreJson.Write(registration.CapabilityPolicy ?? new CapabilityPolicy()),
            State = PostSourceState.Active,
            StateSince = now,
            IsDeclared = true,
            CreatedAt = now,
        };
        db.PostSources.Add(row);
        await sections.StageAsync(row.ToModel(registration.CheckPolicy), cancellationToken);

        return await SaveAsync(() => row.ToModel(registration.CheckPolicy), () => RegistrationErrors.PostSourceExists(handle!), cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Result<PostSourceModel>> GetPostSourceAsync(Guid postSourceId, CancellationToken cancellationToken = default)
    {
        var row = await db.PostSources.AsNoTracking().SingleOrDefaultAsync(source => source.Id == postSourceId, cancellationToken);

        if (row is null)
            return Result<PostSourceModel>.Fail(RegistrationErrors.PostSourceNotFound(postSourceId));

        var checkPolicy = row.CheckPolicyId is { } id
            ? await db.CheckPolicies.AsNoTracking().Where(policy => policy.Id == id).Select(policy => policy.Key).SingleOrDefaultAsync(cancellationToken)
            : null;

        return Result<PostSourceModel>.Ok(row.ToModel(checkPolicy, await TurnedOnAsync(row, cancellationToken)));
    }

    /// <summary>Reads whether the instance keeps the row's catalog entry on: a row with no key, or an entry with no record or an
    /// <c>on</c> one, is on.</summary>
    private async Task<bool> TurnedOnAsync(PostSourceRow row, CancellationToken cancellationToken) =>
        row.CatalogKey is not { } key || !await db.CatalogRecords.AsNoTracking().AnyAsync(record => record.Key == key && !record.TurnedOn, cancellationToken);

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<PostSourceModel>>> ListPostSourcesAsync(CancellationToken cancellationToken = default)
    {
        var keys = await CheckPolicyKeysAsync(cancellationToken);
        var rows = await db.PostSources.AsNoTracking().ToListAsync(cancellationToken);
        var off = await db.CatalogRecords.AsNoTracking().Where(record => !record.TurnedOn).Select(record => record.Key).ToListAsync(cancellationToken);

        return Result<IReadOnlyList<PostSourceModel>>.Ok([.. rows
            .OrderBy(row => row.Family).ThenBy(row => row.Handle, StringComparer.Ordinal)
            .Select(row => row.ToModel(row.CheckPolicyId is { } id ? keys.GetValueOrDefault(id) : null,
                row.CatalogKey is not { } key || !off.Contains(key)))]);
    }

    /// <inheritdoc />
    public async Task<Result<PostSourceModel>> UpdatePostSourceAsync(Guid postSourceId, PostSourceUpdate update, CancellationToken cancellationToken = default)
    {
        var (mode, modeConflict) = update.ResolveModelProcessing();

        if (modeConflict)
            return Result<PostSourceModel>.Fail(RegistrationErrors.Invalid("Set modelProcessing, or aiAllowed that agrees with it."));
        if (mode is { } requested && !Enum.IsDefined(requested))
            return Result<PostSourceModel>.Fail(RegistrationErrors.Invalid("Model processing is off, manual or auto."));

        string? displayName = null;
        if (update.Name is not null && !string.IsNullOrWhiteSpace(update.Name))
        {
            var (name, nameError) = RegistrationRules.NormalizeName(update.Name);

            if (nameError is not null)
                return Result<PostSourceModel>.Fail(nameError);

            displayName = name;
        }

        // Queue creation and source pauses share this transaction lock, so a successful pause cannot race a new run.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (update.Paused is not null || mode is not null)
            await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(hashtextextended('scfd:scheduler',0))", cancellationToken);
        var row = await RelationalQueryableExtensions.FromSql(db.PostSources, $"SELECT * FROM scfd.post_sources WHERE id = {postSourceId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);

        if (row is null)
            return Result<PostSourceModel>.Fail(RegistrationErrors.PostSourceNotFound(postSourceId));

        await db.Entry(row).ReloadAsync(cancellationToken);

        if (update.Paused is not null && row.State is not (PostSourceState.Active or PostSourceState.Paused))
            return Result<PostSourceModel>.Fail(AppErrorFactory.Conflict("The source cannot change its master pause while unavailable or retired."));

        if (update.PostPublisherId is { } postPublisherId)
        {
            var publisher = await db.PostPublishers.AsNoTracking().SingleOrDefaultAsync(candidate => candidate.Id == postPublisherId, cancellationToken);

            if (publisher is null)
                return Result<PostSourceModel>.Fail(RegistrationErrors.PostPublisherNotFound(postPublisherId));

            row.PostPublisherId = postPublisherId;
        }

        if (update.Name is not null)
            row.DisplayName = displayName;
        if (update.Paused is { } paused && row.State != (paused ? PostSourceState.Paused : PostSourceState.Active))
        {
            row.State = paused ? PostSourceState.Paused : PostSourceState.Active;
            row.StateSince = Now();
        }
        if (mode is { } processing)
            row.ModelProcessing = processing;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var checkPolicy = row.CheckPolicyId is { } id
            ? await db.CheckPolicies.AsNoTracking().Where(policy => policy.Id == id).Select(policy => policy.Key).SingleOrDefaultAsync(cancellationToken)
            : null;

        return Result<PostSourceModel>.Ok(row.ToModel(checkPolicy, await TurnedOnAsync(row, cancellationToken)));
    }

    /// <inheritdoc />
    public async Task<Result<PostPublisherModel>> DeclarePostPublisherAsync(PostPublisherDeclaration declaration, CancellationToken cancellationToken = default)
    {
        var (name, nameError) = RegistrationRules.NormalizeName(declaration.Name);

        if (nameError is not null)
            return Result<PostPublisherModel>.Fail(nameError);

        var (key, keyError) = RegistrationRules.NormalizePostPublisherKey(declaration.Key);

        if (keyError is not null)
            return Result<PostPublisherModel>.Fail(keyError);

        var (description, descriptionError) = RegistrationRules.NormalizeDescription(declaration.Description);

        if (descriptionError is not null)
            return Result<PostPublisherModel>.Fail(descriptionError);

        for (var attempt = 1; ; attempt++)
        {
            if (await FindPublisherAsync(key, name!, cancellationToken) is { } existing)
                return Result<PostPublisherModel>.Ok(existing.ToModel());

            var now = Now();
            var publisher = new PostPublisherRow
            {
                Id = Guid.CreateVersion7(now),
                Key = key ?? await FreePublisherKeyAsync(name!, cancellationToken),
                Name = name!,
                Description = description,
                IsDeclared = true,
                CreatedAt = now,
            };
            db.PostPublishers.Add(publisher);

            try
            {
                await db.SaveChangesAsync(cancellationToken);

                return Result<PostPublisherModel>.Ok(publisher.ToModel());
            }
            catch (DbUpdateException exception) when (attempt < 3 && exception.InnerException is PostgresException { SqlState: UniqueViolation })
            {
                // A concurrent declaration took the name or the key: the next pass finds its publisher or another free key.
                db.ChangeTracker.Clear();
            }
        }
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<PostPublisherModel>>> ListPostPublishersAsync(CancellationToken cancellationToken = default)
    {
        var rows = await db.PostPublishers.AsNoTracking().ToListAsync(cancellationToken);

        return Result<IReadOnlyList<PostPublisherModel>>.Ok([.. rows
            .OrderBy(row => row.Name, StringComparer.OrdinalIgnoreCase).ThenBy(row => row.Id)
            .Select(row => row.ToModel())]);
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
        var pipeline = new PipelineRow
        {
            Id = Guid.CreateVersion7(now),
            
            PostSourceId = declaration.PostSourceId,
            ScopeKey = scopeKey!,
            Scope = StoreJson.Write(declaration.Scope ?? new PipelineScope()),
            Name = declaration.Name?.Trim(),
            State = PipelineRules.InitialState(source.Permission),
            StateSince = now,
            Pinned = declaration.Pinned,
            AiMode = declaration.Ai,
            Limits = StoreJson.Write(declaration.Limits),
            StepOverrides = StoreJson.Write(declaration.Steps),
            CreatedAt = now,
        };
        var schedules = declaration.Schedules.Select(schedule => new ScheduleRow
        {
            Id = Guid.CreateVersion7(now),
            
            PipelineId = pipeline.Id,
            Kind = schedule.Kind,
            Mode = schedule.Mode,
            EveryInterval = schedule.Every,
            MaxInterval = schedule.MaxEvery,
            Cron = schedule.Cron?.Trim(),
            TimeZone = schedule.TimeZone,
            WindowStart = schedule.Window?.Start,
            WindowEnd = schedule.Window?.End,
            Enabled = schedule.Enabled,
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
            "SELECT pg_advisory_xact_lock(hashtextextended('scfd:scheduler',0))", cancellationToken);
        var pipeline = await RelationalQueryableExtensions.FromSql(db.Pipelines,
            $"SELECT * FROM scfd.pipelines WHERE id = {pipelineId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken);

        if (pipeline is null)
            return Result<PipelineModel>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));

        await db.Entry(pipeline).ReloadAsync(cancellationToken);
        var source = await db.PostSources.AsNoTracking().SingleAsync(row => row.Id == pipeline.PostSourceId, cancellationToken);
        var schedules = await db.Schedules.Where(row => row.PipelineId == pipelineId).ToListAsync(cancellationToken);
        foreach (var row in schedules)
            await db.Entry(row).ReloadAsync(cancellationToken);
        var disabledStages = schedules.Where(row => row.ToModel().Stage?.Disabled is true)
            .Select(row => row.Kind).ToHashSet();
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
            if (update.Schedules.All(spec => spec.Kind != row.Kind))
            {
                row.Enabled = false;
                row.NextDueAt = null;
            }
        }
        bool turnedOn = false;
        foreach (var spec in update.Schedules)
        {
            var row = schedules.SingleOrDefault(candidate => candidate.Kind == spec.Kind);
            bool existed = row is not null;
            if (row is null)
            {
                row = new ScheduleRow
                {
                    Id = Guid.CreateVersion7(Now()), PipelineId = pipelineId,
                    Kind = spec.Kind, Mode = spec.Mode, TimeZone = spec.TimeZone, Enabled = spec.Enabled, CreatedAt = Now(),
                };
                schedules.Add(row);
                db.Schedules.Add(row);
            }
            // Keep due times when only the name or URL changes; cadence edits are recomputed from the next tick.
            var previous = row.ToModel();
            var stage = spec.Stage is { } options
                ? options with { Disabled = options.Disabled ?? previous.Stage?.Disabled }
                : null;
            var changed = previous.Mode != spec.Mode || previous.Every != spec.Every || previous.MaxEvery != spec.MaxEvery
                || previous.Cron != spec.Cron?.Trim() || previous.TimeZone != spec.TimeZone
                || previous.Window != spec.Window || previous.Enabled != spec.Enabled
                || (stage is not null && (previous.Stage?.StartsOn != stage.StartsOn
                    || (previous.Stage?.Disabled is true) != (stage.Disabled is true)));
            // A collecting row the scheduler would not run and now would starts the failed-run count again.
            if (PipelineAutoOff.IsCollecting(spec.Kind)
                && !(existed && previous.Enabled && previous.Mode != ScheduleMode.Manual && previous.Stage?.Disabled is not true)
                && spec.Enabled && spec.Mode != ScheduleMode.Manual && (stage ?? previous.Stage)?.Disabled is not true)
                turnedOn = true;
            row.Mode = spec.Mode;
            row.EveryInterval = spec.Every;
            row.MaxInterval = spec.MaxEvery;
            row.Cron = spec.Cron?.Trim();
            row.TimeZone = spec.TimeZone;
            row.WindowStart = spec.Window?.Start;
            row.WindowEnd = spec.Window?.End;
            row.Enabled = spec.Enabled;
            if (stage is not null)
                row.StageOptions = StoreJson.Write(stage);
            if (changed)
                row.NextDueAt = null;
        }
        if (turnedOn)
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

    /// <summary>Finds the publisher holding the stated key, else the one holding the name, whatever its case, with the
    /// unique index's own <c>lower</c>.</summary>
    private async Task<PostPublisherRow?> FindPublisherAsync(string? key, string name, CancellationToken cancellationToken)
    {
        if (key is not null
            && await db.PostPublishers.AsNoTracking().SingleOrDefaultAsync(row => row.Key == key, cancellationToken) is { } keyed)
            return keyed;

        return await RelationalQueryableExtensions.FromSql(db.PostPublishers,
                $"SELECT * FROM scfd.post_publishers WHERE lower(name) = lower({name})")
            .AsNoTracking().SingleOrDefaultAsync(cancellationToken);
    }

    /// <summary>Returns the key derived from the name, numbered past the ones other publishers hold.</summary>
    private async Task<string> FreePublisherKeyAsync(string name, CancellationToken cancellationToken)
    {
        var derived = RegistrationRules.DerivePostPublisherKey(name);

        for (var ordinal = 1; ; ordinal++)
        {
            var candidate = RegistrationRules.NumberPostPublisherKey(derived, ordinal);

            if (!await db.PostPublishers.AsNoTracking().AnyAsync(row => row.Key == candidate, cancellationToken))
                return candidate;
        }
    }

    /// <summary>Reads the seeded check policies' keys by identifier.</summary>
    private async Task<Dictionary<Guid, string>> CheckPolicyKeysAsync(CancellationToken cancellationToken) =>
        await db.CheckPolicies.AsNoTracking().ToDictionaryAsync(row => row.Id, row => row.Key, cancellationToken);

    /// <summary>Saves the pending rows, mapping a unique violation that raced the pre-check to <paramref name="conflict"/>.</summary>
    private async Task<Result<T>> SaveAsync<T>(Func<T> model, Func<AppError> conflict, CancellationToken cancellationToken) where T : notnull
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);

            return Result<T>.Ok(model());
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: UniqueViolation })
        {
            db.ChangeTracker.Clear();
            return Result<T>.Fail(conflict());
        }
    }
}
