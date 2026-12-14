using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using WoD.Sdk.Beta.Be.Files.Store;
using WoD.Sdk.Beta.Be.Files.Uploads;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Constants;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Identity.ApiKeys;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;

using WoD.Sdk.Beta.Be.Eca.ContentSources.Entities;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Repositories;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Configurations;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Repositories;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Registration;

/// <summary>Integrates the registry over the module's store: validates, normalizes and writes its tables.</summary>
/// <remarks>Duplicates are checked before the insert for a readable error; the unique indexes catch the race.</remarks>
internal sealed class ModuleRegistrationBroker(ScfdDbContext db, TimeProvider time, ContentSourceSectionRegistration sections,
    IContentPublisherRepository publishers, IContentSourceRepository sources, IContentSourceSettingsRepository settings, IServiceProviderIsKeyedService keyedServices, IServiceProvider services,
    IEnumerable<ISourceAdapter> adapters, IFileUploadsBroker uploads)
    : IRegistrationBroker, IContentSourceDeclarations
{
    /// <summary>Holds PostgreSQL's unique-violation state.</summary>
    private const string UniqueViolation = "23505";

    /// <summary>Holds PostgreSQL's foreign-key-violation state.</summary>
    private const string ForeignKeyViolation = "23503";

    /// <summary>Holds the name of the foreign key from a source's retention class to the retention policies.</summary>
    private const string ContentSourceRetentionConstraint = "fk_content_source_settings_retention";

    /// <summary>Holds the name of the unique constraint on a source's type and address.</summary>
    private const string ContentSourceAddressConstraint = ContentSourceEntityConfiguration.AddressConstraint;

    private Result ValidateContentSourcePipeline(ContentSourceSettingsEntity source, PipelineScope scope, PipelineLimits limits)
    {
        ContentSourceModel model = source.ToModel();
        return adapters.LastOrDefault(adapter => adapter.CanServe(model)) is IContentSourcePipelineValidator validator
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
    public async Task<Result<ContentSourceModel>> DeclareContentSourceAsync(ContentSourceRegistration declaration, CancellationToken cancellationToken = default)
    {
        var spec = declaration.Spec;
        var platformInstanceType = spec.PlatformInstanceType;

        if (await publishers.GetByKeyAsync(spec.ContentPublisherKey, cancellationToken) is not { } publisher)
            return Result<ContentSourceModel>.Fail(RegistrationRules.PublisherNotDeclared(spec.Key.Value, spec.ContentPublisherKey.Value));
        if (await sources.GetByKeyAsync(spec.Key, cancellationToken) is not null)
            return await RedeclareContentSourceAsync(declaration, platformInstanceType, publisher.Id, cancellationToken);
        if (await IsAddressTakenAsync(platformInstanceType, spec.Url, cancellationToken))
            return Result<ContentSourceModel>.Fail(RegistrationErrors.ContentSourceAddressTaken(platformInstanceType, spec.Url.AbsoluteUri));

        var now = Now();
        var id = Guid.CreateVersion7(now);
        var row = new ContentSourceSettingsEntity
        {
            Id = Guid.CreateVersion7(now),
            ContentSourceId = id,
            ContentSource = new ContentSourceEntity
            {
                Id = id,
                Key = spec.Key,
                ContentPublisherId = publisher.Id,
                ContentPublisherKey = publisher.Key,
                Name = spec.Name,
                PlatformInstanceType = platformInstanceType,
                Url = spec.Url,
                ReadMethod = spec.ReadMethod,
                IsRegistered = true,
                CreatedAt = now,
                UpdatedAt = now,
            },
            ModelProcessingModeType = declaration.ModelProcessingModeType,
            RobotsPolicyType = declaration.RobotsPolicyType,
            RetentionClass = declaration.RetentionClass,
            CapabilityPolicy = StoreJson.Write(declaration.CapabilityPolicy ?? new CapabilityPolicy()),
            Status = declaration.IsPaused ? ContentSourceStatus.Paused : ContentSourceStatus.Active,
            StateSince = now,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.ContentSourceSettings.Add(row);
        await sections.StageAsync(row.ToModel(), cancellationToken);

        return await SaveAsync(() => row.ToModel(), violation => violation.ConstraintName == ContentSourceAddressConstraint
            ? RegistrationErrors.ContentSourceAddressTaken(platformInstanceType, spec.Url.AbsoluteUri)
            : RegistrationErrors.ContentSourceExists(spec.Key.Value), cancellationToken,
            () => RegistrationErrors.Invalid($"The retention class '{declaration.RetentionClass}' is not seeded."));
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

    private async Task<Result<ContentSourceModel>> RedeclareContentSourceAsync(ContentSourceRegistration declaration, PlatformInstanceType platformInstanceType, Guid publisherId, CancellationToken ct)
    {
        var spec = declaration.Spec;

        // Queue creation and source pauses share this transaction lock, so a successful pause cannot race a new run.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync(AdvisoryLocks.LockScheduler, ct);

        if (await GetSettingsForUpdateAsync(spec.Key, ct) is not { ContentSource: { } source } row || source.PlatformInstanceType != platformInstanceType
            || source.Url.AbsoluteUri != spec.Url.AbsoluteUri || source.ContentPublisherId != publisherId)
            return Result<ContentSourceModel>.Fail(RegistrationErrors.ContentSourceExists(spec.Key.Value));

        var status = declaration.IsPaused ? ContentSourceStatus.Paused : ContentSourceStatus.Active;

        if (row.Status is ContentSourceStatus.Active or ContentSourceStatus.Paused && row.Status != status)
        {
            row.Status = status;
            row.StateSince = Now();
        }
        row.ModelProcessingModeType = declaration.ModelProcessingModeType;
        row.UpdatedAt = Now();
        source.Name = spec.Name;
        source.ReadMethod = spec.ReadMethod;
        source.IsRegistered = true;
        source.UpdatedAt = row.UpdatedAt;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return Result<ContentSourceModel>.Ok(await ToModelAsync(row, ct));
    }

    /// <summary>Determines whether a source of the platform already reads the address.</summary>
    private Task<bool> IsAddressTakenAsync(PlatformInstanceType platformInstanceType, Uri url, CancellationToken cancellationToken) =>
        db.ContentSources.AnyAsync(source => source.PlatformInstanceType == platformInstanceType && source.Url == url, cancellationToken);

    /// <summary>Gets a source's settings under a row lock in the current transaction.</summary>
    private async Task<ContentSourceSettingsEntity?> GetSettingsForUpdateAsync(ContentSourceKey key, CancellationToken cancellationToken)
    {
        if (await sources.GetByKeyAsync(key, cancellationToken) is not { } source)
            return null;

        var row = await RelationalQueryableExtensions.FromSql(db.ContentSourceSettings, $"""
            SELECT * FROM scfd.content_source_settings WHERE content_source_id = {source.Id} FOR UPDATE
            """).SingleOrDefaultAsync(cancellationToken);
        if (row is not null)
            await db.Entry(row).ReloadAsync(cancellationToken);
        return row;
    }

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
    public async Task<Result<ContentPublisherModel>> DeclareContentPublisherAsync(ContentPublisherSpec spec, CancellationToken cancellationToken = default)
    {
        // A publisher that exists keeps its logo: change detection is a separate analysis, so there is no re-upload.
        if (await FindPublisherAsync(spec, cancellationToken) is { } existing)
            return HeldBy(existing, spec);

        // Upload first and insert nothing on failure; a lost race between two logos can leave one orphan file in Files.
        var logo = spec.Logo;
        using var content = new MemoryStream(logo.Content.ToArray());
        var uploaded = await uploads.UploadAsync(content, new UploadSpec
        {
            Name = $"{spec.Key.Value}.svg",
            ContentType = logo.ContentType,
            Visibility = FileVisibility.Public,
            IdempotencyKey = $"scfd:content-publisher-logo:{spec.Key.Value}:{Convert.ToHexStringLower(SHA256.HashData(logo.Content.Span))}",
        }, cancellationToken);

        if (uploaded is Result<FileModel>.Failure failure)
            return Result<ContentPublisherModel>.Fail(failure.Error);

        var logoFileId = ((Result<FileModel>.Success)uploaded).Value.Id.Value;
        var now = Now();
        var publisher = new ContentPublisherEntity
        {
            Id = Guid.CreateVersion7(now),
            Key = spec.Key,
            Name = spec.Name,
            Description = spec.Description,
            LogoFileId = logoFileId,
            IsRegistered = true,
            CreatedAt = now,
            UpdatedAt = now,
        };
        try
        {
            if (await publishers.CreateAsync(publisher, cancellationToken) is Result<ContentPublisherEntity>.Failure invalid)
                return Result<ContentPublisherModel>.Fail(invalid.Error);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: UniqueViolation })
        {
            // A concurrent declare won the unique index: answer with the publisher it wrote.
            db.ChangeTracker.Clear();
            return HeldBy(await FindPublisherAsync(spec, cancellationToken)
                ?? throw new InvalidOperationException($"The content publisher '{spec.Key.Value}' is missing after its insert."), spec);
        }

        return HeldBy(publisher, spec);
    }

    /// <summary>Reads the publisher that holds the spec's key, else the one that holds its name in any case.</summary>
    private async Task<ContentPublisherEntity?> FindPublisherAsync(ContentPublisherSpec spec, CancellationToken cancellationToken) =>
        await publishers.GetByKeyAsync(spec.Key, cancellationToken)
        ?? (await publishers.GetAllAsync(cancellationToken))
            .FirstOrDefault(publisher => string.Equals(publisher.Name, spec.Name, StringComparison.OrdinalIgnoreCase));

    /// <summary>Answers with the publisher that holds the key, or refuses a name another key holds.</summary>
    private static Result<ContentPublisherModel> HeldBy(ContentPublisherEntity holder, ContentPublisherSpec spec) =>
        holder.Key == spec.Key
            ? Result<ContentPublisherModel>.Ok(holder.ToModel())
            : Result<ContentPublisherModel>.Fail(RegistrationErrors.ContentPublisherNameTaken(spec.Name, holder.Key.Value, spec.Key.Value));

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<ContentPublisherModel>>> ListContentPublishersAsync(CancellationToken cancellationToken = default)
    {
        var rows = await publishers.GetAllAsync(cancellationToken);
        return Result<IReadOnlyList<ContentPublisherModel>>.Ok([.. rows
            .OrderBy(row => row.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(row => row.Id)
            .Select(row => row.ToModel())]);
    }

    /// <inheritdoc />
    public async Task<Result<PipelineModel>> DeclarePipelineAsync(PipelineDeclaration declaration, CancellationToken cancellationToken = default)
    {
        var source = await db.ContentSourceSettings.AsNoTracking().SingleOrDefaultAsync(row => row.ContentSourceId == declaration.ContentSourceId, cancellationToken);

        if (source is null)
            return Result<PipelineModel>.Fail(RegistrationErrors.ContentSourceNotFound(declaration.ContentSourceId));
        if (RegistrationRules.ValidatePipeline(declaration, key => CaptureProcessors.IsRegistered(keyedServices, key)) is { } pipelineError)
            return Result<PipelineModel>.Fail(pipelineError);
        if (await ValidateProcessSchedulesAsync(source, declaration.Schedules, [], cancellationToken) is { } processingError)
            return Result<PipelineModel>.Fail(processingError);

        var (scopeKey, scopeError) = RegistrationRules.CanonicalScopeKey(declaration.Scope);

        if (scopeError is not null)
            return Result<PipelineModel>.Fail(scopeError);
        if (ValidateContentSourcePipeline(source, declaration.Scope ?? new(), declaration.Limits)
            is Result.Failure { Error: var adapterError })
            return Result<PipelineModel>.Fail(adapterError);
        if (await db.Pipelines.AnyAsync(
                row => row.ContentSourceId == declaration.ContentSourceId && row.ScopeKey == scopeKey,
                cancellationToken))
            return Result<PipelineModel>.Fail(RegistrationErrors.PipelineExists(scopeKey!));

        var now = Now();
        var pipeline = new PipelineEntity
        {
            Id = Guid.CreateVersion7(now),
            
            ContentSourceId = declaration.ContentSourceId,
            ScopeKey = scopeKey!,
            Scope = StoreJson.Write(declaration.Scope ?? new PipelineScope()),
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

        if (RegistrationRules.ValidatePipeline(declaration, key => CaptureProcessors.IsRegistered(keyedServices, key),
                disabledStages) is { } error)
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
        if (ValidateContentSourcePipeline(source, update.Scope, limits)
            is Result.Failure { Error: var adapterError })
            return Result<PipelineModel>.Fail(adapterError);
        if (await db.Pipelines.AnyAsync(row => row.Id != pipelineId
                && row.ContentSourceId == pipeline.ContentSourceId && row.ScopeKey == scopeKey, cancellationToken))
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

    /// <summary>Saves the pending rows; a raced unique violation maps to <paramref name="conflict"/>.</summary>
    private Task<Result<T>> SaveAsync<T>(Func<T> model, Func<AppError> conflict, CancellationToken cancellationToken) where T : notnull =>
        SaveAsync(model, _ => conflict(), cancellationToken);

    /// <summary>Saves the pending rows; a raced unique violation or unseeded retention maps to its error.</summary>
    private async Task<Result<T>> SaveAsync<T>(Func<T> model, Func<PostgresException, AppError> conflict, CancellationToken cancellationToken,
        Func<AppError>? unseededRetention = null) where T : notnull
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);

            return Result<T>.Ok(model());
        }
        catch (DbUpdateException exception) when (unseededRetention is not null
            && exception.InnerException is PostgresException { SqlState: ForeignKeyViolation, ConstraintName: ContentSourceRetentionConstraint })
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
