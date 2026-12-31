using Cronos;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Foundation.Time.Parsers;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Text.Json;
using System.Globalization;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Pipelines.Validators;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Registration.Validators;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Constants;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Tenants.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;

namespace WoD.Sdk.Beta.Be.Scfd.Testing.Registration;

/// <summary>Integrates an in-memory stand-in for SCFD's registry.</summary>
/// <remarks>Only the module judges whether a cron ever falls due, and whether a registered processor can run.</remarks>
/// <param name="clock">The clock rows are stamped with.</param>
public sealed class FakeRegistrationBroker(IUtcClock clock) : IRegistrationBroker, IContentSourceDeclarer
{
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";

    private readonly IValidator<TenantRegistration> _tenantValidator = Adapt(new TenantRegistrationValidator());
    private readonly IValidator<ApiKeyIssue> _apiKeyValidator = Adapt(new ApiKeyIssueValidator(clock));

    private readonly Lock _gate = new();
    private readonly List<TenantModel> _tenants = [];
    private readonly List<(ApiKeyModel Key, string Hash)> _keys = [];
    private readonly List<ContentSourceModel> _sources = [];
    private readonly List<ContentPublisherDto> _publishers = [];
    private readonly Dictionary<Guid, string> _logoHashes = [];
    private readonly List<PipelineModel> _pipelines = [];
    private readonly HashSet<Guid> _unloaded = [];

    /// <summary>Gets every issued secret by key identifier, in place of a consumer's secret store.</summary>
    public IDictionary<Guid, string> IssuedSecrets { get; } = new Dictionary<Guid, string>();

    /// <summary>Gets the keys of the capture processors the host registers beside the default one; none at first.</summary>
    public ISet<string> CaptureProcessorKeys { get; } = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>Gets or sets the sections the sources' adapters declare; none at first.</summary>
    public IContentSourceSectionCatalog? SectionCatalog { get; set; }

    /// <inheritdoc />
    public Task<Result<TenantModel>> RegisterTenantAsync(TenantRegistration registration, CancellationToken cancellationToken = default)
    {
        if (_tenantValidator.Check(registration) is { } invalid)
            return Fail<TenantModel>(invalid);

        var slug = TenantSlug.Normalize(registration.Slug);

        lock (_gate)
        {
            if (_tenants.Any(tenant => tenant.Slug == slug))
                return Fail<TenantModel>(RegistrationErrors.TenantSlugTaken(slug));

            var now = clock.UtcNow;
            var tenant = new TenantModel
            {
                Id = Guid.CreateVersion7(now),
                Slug = slug,
                Name = registration.Name.Trim(),
                Status = TenantStatus.Active,
                IsPlatformCredentialsAllowed = registration.IsPlatformCredentialsAllowed,
                CreatedAtUtc = now,
            };
            _tenants.Add(tenant);
            return Ok(tenant);
        }
    }

    /// <inheritdoc />
    public Task<Result<TenantModel>> GetTenantAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        lock (_gate)
            return _tenants.FirstOrDefault(tenant => tenant.Id == tenantId) is { } tenant
                ? Ok(tenant)
                : Fail<TenantModel>(RegistrationErrors.TenantNotFound(tenantId));
    }

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<TenantModel>>> GetAllTenantsAsync(CancellationToken cancellationToken = default)
    {
        lock (_gate)
            return Ok<IReadOnlyList<TenantModel>>([.. _tenants.OrderBy(tenant => tenant.Slug, StringComparer.Ordinal)]);
    }

    /// <inheritdoc />
    public Task<Result<IssuedApiKeyModel>> IssueApiKeyAsync(
        Guid tenantId,
        ApiKeyIssue issue,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (_tenants.All(tenant => tenant.Id != tenantId))
                return Fail<IssuedApiKeyModel>(RegistrationErrors.TenantNotFound(tenantId));

            var now = clock.UtcNow;

            if (_apiKeyValidator.Check(issue) is { } invalid)
                return Fail<IssuedApiKeyModel>(invalid);

            var secret = ApiKeyConstants.Marker + new string(RandomNumberGenerator.GetItems<char>(Alphabet, ApiKeyConstants.RandomLength));
            var key = new ApiKeyModel
            {
                Id = Guid.CreateVersion7(now),
                TenantId = tenantId,
                Name = issue.Name.Trim(),
                Prefix = secret[..(ApiKeyConstants.Marker.Length + 8)],
                Scopes = [.. issue.Scopes.Distinct(StringComparer.Ordinal)
                    .Select(scope => JsonSerializer.SerializeToElement(scope).Deserialize<ApiKeyScopeType>())],
                Status = ApiKeyStatus.Active,
                CreatedAtUtc = now,
                ExpiresAtUtc = issue.ExpiresAtUtc?.ToUniversalTime(),
            };
            _keys.Add((key, Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(secret)))));
            IssuedSecrets[key.Id] = secret;
            return Ok(new IssuedApiKeyModel { Key = key, Secret = secret });
        }
    }

    /// <inheritdoc />
    public Task<Result<ApiKeyModel>> GetApiKeyAsync(Guid keyId, CancellationToken cancellationToken = default)
    {
        lock (_gate)
            return _keys.FirstOrDefault(entry => entry.Key.Id == keyId).Key is { } key
                ? Ok(key)
                : Fail<ApiKeyModel>(RegistrationErrors.ApiKeyNotFound(keyId));
    }

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<ApiKeyModel>>> GetAllApiKeysAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (_tenants.All(tenant => tenant.Id != tenantId))
                return Fail<IReadOnlyList<ApiKeyModel>>(RegistrationErrors.TenantNotFound(tenantId));

            return Ok<IReadOnlyList<ApiKeyModel>>([.. _keys.Select(entry => entry.Key).Where(key => key.TenantId == tenantId)]);
        }
    }

    /// <inheritdoc />
    public Task<Result<ApiKeyModel>> RevokeApiKeyAsync(
        Guid tenantId,
        Guid keyId,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            var index = _keys.FindIndex(entry => entry.Key.Id == keyId && entry.Key.TenantId == tenantId);

            if (index < 0)
                return Fail<ApiKeyModel>(RegistrationErrors.ApiKeyNotFound(keyId));

            if (_keys[index].Key.Status == ApiKeyStatus.Active)
                _keys[index] = (_keys[index].Key with { Status = ApiKeyStatus.Revoked, RevokedAtUtc = clock.UtcNow }, _keys[index].Hash);

            return Ok(_keys[index].Key);
        }
    }

    /// <inheritdoc />
    public Task<Result<ContentSourceModel>> DeclareContentSourceAsync(ContentSourceRegistration registration, CancellationToken cancellationToken = default)
    {
        var spec = registration.Spec;
        lock (_gate)
        {
            if (_publishers.Find(item => item.Key == spec.ContentPublisherKey.Value) is not { } publisher)
                return Fail<ContentSourceModel>(AppErrorFactory.Conflict(
                    $"Content source {spec.Key.Value} names publisher {spec.ContentPublisherKey.Value}, which the registry does not hold."));

            var platformInstanceType = spec.PlatformInstanceType;
            var held = _sources.FindIndex(source => source.Key == spec.Key.Value);

            if (held >= 0)
                return Redeclare(held, spec, publisher.Id);

            if (_sources.Any(source => source.PlatformInstanceType == platformInstanceType && source.Url.AbsoluteUri == spec.Url.AbsoluteUri))
                return Fail<ContentSourceModel>(RegistrationErrors.ContentSourceAddressTaken(platformInstanceType, spec.Url.AbsoluteUri));

            var now = clock.UtcNow;
            var source = new ContentSourceModel
            {
                Id = Guid.CreateVersion7(now),
                Key = spec.Key.Value,
                PlatformInstanceType = platformInstanceType,
                Url = spec.Url,
                ReadMethod = spec.ReadMethod,
                Name = spec.Name,
                ContentPublisherId = publisher.Id,
                ModelProcessingModeType = registration.ModelProcessingModeType,
                RobotsPolicyType = registration.RobotsPolicyType,
                RetentionClass = registration.RetentionClass,
                CapabilityPolicy = registration.CapabilityPolicy ?? new CapabilityPolicy(),
                Status = ContentSourceStatus.Active,
                StateSinceUtc = now,
                CreatedAtUtc = now,
            };
            _sources.Add(source);
            return Ok(source);
        }
    }

    /// <inheritdoc />
    public Task<Result<ContentSourceModel>> GetContentSourceAsync(Guid contentSourceId, CancellationToken cancellationToken = default)
    {
        lock (_gate)
            return _sources.FirstOrDefault(source => source.Id == contentSourceId) is { } source
                ? Ok(source)
                : Fail<ContentSourceModel>(RegistrationErrors.ContentSourceNotFound(contentSourceId));
    }

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<ContentSourceModel>>> GetAllContentSourcesAsync(CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            return Ok<IReadOnlyList<ContentSourceModel>>([.. _sources
                .OrderBy(source => source.Key, StringComparer.Ordinal)]);
        }
    }

    /// <summary>Takes a held key's new name and read method, as the sync does; its settings stay as they are.</summary>
    private Task<Result<ContentSourceModel>> Redeclare(
        int held,
        ContentSourceSpec spec,
        Guid publisherId)
    {
        var source = _sources[held];

        if (source.PlatformInstanceType != spec.PlatformInstanceType || source.Url.AbsoluteUri != spec.Url.AbsoluteUri || source.ContentPublisherId != publisherId)
            return Fail<ContentSourceModel>(RegistrationErrors.ContentSourceExists(spec.Key.Value));

        _sources[held] = source with { Name = spec.Name, ReadMethod = spec.ReadMethod };
        return Ok(_sources[held]);
    }

    /// <inheritdoc />
    public Task<Result<ContentPublisherDto>> DeclareContentPublisherAsync(ContentPublisherSpec spec, CancellationToken cancellationToken = default)
    {
        var logo = Convert.ToHexStringLower(SHA256.HashData(spec.Logo.Content.Span));
        lock (_gate)
        {
            if (_publishers.Find(publisher => publisher.Key != spec.Key.Value
                    && string.Equals(publisher.Name, spec.Name, StringComparison.OrdinalIgnoreCase)) is { } holder)
                return Fail<ContentPublisherDto>(RegistrationErrors.ContentPublisherNameTaken(spec.Name, holder.Key, spec.Key.Value));

            var now = clock.UtcNow;
            var held = _publishers.FindIndex(publisher => publisher.Key == spec.Key.Value);
            if (held < 0)
            {
                var publisher = new ContentPublisherDto
                {
                    Id = Guid.CreateVersion7(now),
                    Key = spec.Key.Value,
                    Name = spec.Name,
                    Description = spec.Description,
                    LogoFileId = Guid.CreateVersion7(now),
                    CreatedAt = now,
                    UpdatedAt = now,
                };
                _publishers.Add(publisher);
                _logoHashes[publisher.Id] = logo;
                return Ok(publisher);
            }

            var current = _publishers[held];
            var isNewLogo = _logoHashes[current.Id] != logo;
            if (isNewLogo || current.Name != spec.Name || current.Description != spec.Description)
            {
                _publishers[held] = current with
                {
                    Name = spec.Name, Description = spec.Description,
                    LogoFileId = isNewLogo ? Guid.CreateVersion7(now) : current.LogoFileId, UpdatedAt = now,
                };
                _logoHashes[current.Id] = logo;
            }

            return Ok(_publishers[held]);
        }
    }

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<ContentPublisherDto>>> GetAllContentPublishersAsync(CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            return Ok<IReadOnlyList<ContentPublisherDto>>([.. _publishers
                .OrderBy(publisher => publisher.Name, StringComparer.OrdinalIgnoreCase).ThenBy(publisher => publisher.Id)]);
        }
    }

    /// <inheritdoc />
    public Task<Result<PipelineModel>> DeclarePipelineAsync(PipelineDeclaration declaration, CancellationToken cancellationToken = default)
    {
        ContentSourceModel? source;

        lock (_gate)
        {
            source = _sources.FirstOrDefault(candidate => candidate.Id == declaration.ContentSourceId);
        }

        if (source is null)
            return Fail<PipelineModel>(RegistrationErrors.ContentSourceNotFound(declaration.ContentSourceId));

        if (Adapt(new PipelineDeclarationValidator(Capabilities)).Check(declaration) is { } invalid)
            return Fail<PipelineModel>(invalid);

        var scope = PipelineScopes.Normalize(declaration.Scope ?? new());
        var scopeKey = PipelineScopes.KeyOf(scope)!;

        lock (_gate)
        {
            if (_pipelines.Any(pipeline => pipeline.ContentSourceId == declaration.ContentSourceId && pipeline.ScopeKey == scopeKey))
                return Fail<PipelineModel>(RegistrationErrors.PipelineExists(scopeKey));

            var now = clock.UtcNow;
            var pipeline = new PipelineModel
            {
                Id = Guid.CreateVersion7(now),
                
                ContentSourceId = declaration.ContentSourceId,
                ScopeKey = scopeKey,
                Scope = scope,
                Name = declaration.Name?.Trim() ?? PipelineNames.OfSection(source, SectionCatalog?.Sections(source) ?? [], scope),
                Status = PipelineStatus.Active,
                IsPinned = declaration.IsPinned,
                AiModeType = declaration.AiModeType,
                Limits = declaration.Limits,
                Steps = declaration.Steps,
                Schedules = [.. declaration.Schedules.OrderBy(schedule => schedule.Type).Select(schedule => new ScheduleModel
                {
                    Id = Guid.CreateVersion7(now),
                    Type = schedule.Type,
                    ModeType = schedule.ModeType,
                    Every = schedule.Every,
                    MaxEvery = schedule.MaxEvery,
                    Cron = schedule.Cron?.Trim(),
                    TimeZone = schedule.TimeZone,
                    Window = schedule.Window,
                    IsEnabled = schedule.IsEnabled,
                    Stage = schedule.Stage,
                })],
                CreatedAtUtc = now,
            };
            _pipelines.Add(pipeline);
            return Ok(pipeline);
        }
    }

    /// <inheritdoc />
    public Task<Result<PipelineModel>> UpdatePipelineAsync(
        Guid pipelineId,
        PipelineUpdate update,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            int index = _pipelines.FindIndex(candidate => candidate.Id == pipelineId);

            if (index < 0)
                return Fail<PipelineModel>(RegistrationErrors.PipelineNotFound(pipelineId));

            var pipeline = _pipelines[index];
            var source = _sources.Single(candidate => candidate.Id == pipeline.ContentSourceId);
            bool isSameScope = update.Scope is not null && PipelineScopes.IsSame(pipeline.Scope, update.Scope);

            if (Adapt(new PipelineUpdateValidator(Capabilities)).Check(update with
                {
                    Scope = isSameScope ? new PipelineScope() : update.Scope!,
                    Schedules = update.Schedules is not { } rows ? null! : [.. rows.Select(row => row is null ? null! : PipelineScheduleRules.AsItRuns(
                        row, pipeline.Schedules.FirstOrDefault(stored => stored.Type == row.Type)?.Stage))],
                }) is { } invalid)
                return Fail<PipelineModel>(invalid);

            var scope = isSameScope ? pipeline.Scope : PipelineScopes.Normalize(update.Scope!);
            var scopeKey = isSameScope ? pipeline.ScopeKey : PipelineScopes.KeyOf(scope)!;
            var limits = update.Limits is not { } stated ? pipeline.Limits : pipeline.Limits with
            {
                PageSize = stated.PageSize ?? pipeline.Limits.PageSize,
                MaxPages = stated.MaxPages ?? pipeline.Limits.MaxPages,
                MaxItems = stated.MaxItems ?? pipeline.Limits.MaxItems,
                MaxRequests = stated.MaxRequests ?? pipeline.Limits.MaxRequests,
                MaxBytes = stated.MaxBytes ?? pipeline.Limits.MaxBytes,
                MaxDuration = stated.MaxDuration ?? pipeline.Limits.MaxDuration,
                MaxProbes = stated.MaxProbes ?? pipeline.Limits.MaxProbes,
            };

            if (pipeline.TargetKey is { } targetKey && scopeKey != pipeline.ScopeKey)
                return Fail<PipelineModel>(RegistrationErrors.PipelineScopePlanned(targetKey));
            if (_pipelines.Any(candidate => candidate.Id != pipelineId
                    && candidate.ContentSourceId == pipeline.ContentSourceId && candidate.ScopeKey == scopeKey))
                return Fail<PipelineModel>(RegistrationErrors.PipelineExists(scopeKey));

            var schedules = pipeline.Schedules.ToDictionary(row => row.Type);
            foreach (var previous in pipeline.Schedules)
                if (update.Schedules.All(spec => spec.Type != previous.Type))
                    schedules[previous.Type] = previous with { IsEnabled = false, NextDueAtUtc = null, TurnedOffAtUtc = TurnedOffAt(previous, false) };
            foreach (var spec in update.Schedules)
            {
                var previous = schedules.GetValueOrDefault(spec.Type);
                var stage = spec.Stage is { } options ? PipelineScheduleRules.KeepSwitch(options, previous?.Stage) : null;
                schedules[spec.Type] = new ScheduleModel
                {
                    Id = previous?.Id ?? Guid.CreateVersion7(clock.UtcNow),
                    Type = spec.Type, ModeType = spec.ModeType, Every = spec.Every, MaxEvery = spec.MaxEvery,
                    Cron = spec.Cron?.Trim(), TimeZone = spec.TimeZone, Window = spec.Window, IsEnabled = spec.IsEnabled,
                    Stage = stage ?? previous?.Stage,
                    TurnedOffAtUtc = TurnedOffAt(previous, spec.IsEnabled),
                    NextDueAtUtc = previous is null || IsCadenceChanged(previous, spec, stage) ? null : previous.NextDueAtUtc,
                };
            }
            _pipelines[index] = pipeline with
            {
                Name = update.Name?.Trim(), Scope = scope, ScopeKey = scopeKey, Limits = limits,
                Schedules = [.. schedules.Values.OrderBy(row => row.Type)],
            };
            return Ok(_pipelines[index]);
        }
    }

    /// <inheritdoc />
    public Task<Result<PipelineModel>> GetPipelineAsync(Guid pipelineId, CancellationToken cancellationToken = default)
    {
        lock (_gate)
            return _pipelines.FirstOrDefault(pipeline => pipeline.Id == pipelineId) is { } pipeline
                ? Ok(pipeline)
                : Fail<PipelineModel>(RegistrationErrors.PipelineNotFound(pipelineId));
    }

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<PipelineModel>>> GetAllPipelinesAsync(CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            return Ok<IReadOnlyList<PipelineModel>>([.. _pipelines]);
        }
    }

    /// <summary>Adds the pipelines of a plan's targets, each with its schedules off, as the startup sync does.</summary>
    /// <param name="plan">The plan of a declared source; a target the fake already holds stays as it is.</param>
    public void ApplyPlan(PipelinePlanDeclaration plan)
    {
        ArgumentNullException.ThrowIfNull(plan);

        lock (_gate)
        {
            var source = _sources.Single(candidate => candidate.Key == plan.ContentSourceKey.Value);
            var now = clock.UtcNow;
            foreach (var target in plan.Targets.Where(target => !_pipelines.Any(row => row.ContentSourceId == source.Id && row.TargetKey == target.Key)))
                _pipelines.Add(new PipelineModel
                {
                    Id = Guid.CreateVersion7(now),
                    ContentSourceId = source.Id,
                    TargetKey = target.Key,
                    ScopeKey = PipelineScopes.KeyOf(new PipelineScope { Url = target.Url })!,
                    Scope = new PipelineScope { Url = target.Url },
                    Name = target.Name,
                    Status = PipelineStatus.Active,
                    IsPinned = false,
                    AiModeType = AiModeType.Off,
                    Limits = target.Limits,
                    Steps = new Dictionary<string, StepOverride>(),
                    Schedules = [.. target.Operations.OrderBy(operation => operation.Type).Select(operation => new ScheduleModel
                    {
                        Id = Guid.CreateVersion7(now), Type = operation.Type, ModeType = operation.ModeType, Every = operation.Every,
                        Cron = operation.Cron, TimeZone = operation.TimeZone, IsEnabled = false,
                    })],
                    CreatedAtUtc = now,
                });
        }
    }

    /// <summary>Replaces a stored source, for a status or a model mode no call of the contract sets.</summary>
    /// <param name="source">The source as it is stored from now on, found by its id.</param>
    public void SeedContentSource(ContentSourceModel source)
    {
        lock (_gate)
            _sources[_sources.FindIndex(stored => stored.Id == source.Id)] = source;
    }

    /// <summary>Sets whether this host loads a source's package; a declared source starts loaded.</summary>
    /// <param name="contentSourceId">The source.</param>
    /// <param name="isLoaded">Whether the host loads its package; one it does not load starts no run.</param>
    public void SetLoaded(Guid contentSourceId, bool isLoaded)
    {
        lock (_gate)
            _ = isLoaded ? _unloaded.Remove(contentSourceId) : _unloaded.Add(contentSourceId);
    }

    internal bool IsLoaded(Guid contentSourceId)
    {
        lock (_gate)
            return !_unloaded.Contains(contentSourceId);
    }

    /// <summary>Sets a pipeline's next due capture time, as the scheduler would.</summary>
    /// <param name="pipelineId">The pipeline.</param>
    /// <param name="kind">The schedule row's work kind.</param>
    /// <param name="nextDueAtUtc">The time the row is next due.</param>
    /// <returns>The pipeline; <c>NotFound</c> when no pipeline or row matches.</returns>
    public Result<PipelineModel> SetNextDue(
        Guid pipelineId,
        WorkType kind,
        DateTimeOffset? nextDueAtUtc)
    {
        lock (_gate)
        {
            int index = _pipelines.FindIndex(pipeline => pipeline.Id == pipelineId);

            if (index < 0 || _pipelines[index].Schedules.All(row => row.Type != kind))
                return Result<PipelineModel>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));

            _pipelines[index] = _pipelines[index] with
            {
                Schedules = [.. _pipelines[index].Schedules.Select(row => row.Type == kind ? row with { NextDueAtUtc = nextDueAtUtc } : row)],
            };
            return Result<PipelineModel>.Ok(_pipelines[index]);
        }
    }

    internal Result<PipelineModel> SetPipelineState(
        Guid pipelineId,
        PipelineStatus state,
        PipelinePauseReasonType? pauseReason)
    {
        lock (_gate)
        {
            int index = _pipelines.FindIndex(pipeline => pipeline.Id == pipelineId);

            if (index < 0)
                return Result<PipelineModel>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));

            _pipelines[index] = _pipelines[index] with { Status = state, PauseReasonType = pauseReason };
            return Result<PipelineModel>.Ok(_pipelines[index]);
        }
    }

    private DateTimeOffset? TurnedOffAt(ScheduleModel? previous, bool isEnabled) =>
        isEnabled ? null : previous is { IsEnabled: true } ? clock.UtcNow : previous?.TurnedOffAtUtc;

    private static Task<Result<T>> Ok<T>(T value) where T : notnull => Task.FromResult(Result<T>.Ok(value));

    private static Task<Result<T>> Fail<T>(AppError error) where T : notnull => Task.FromResult(Result<T>.Fail(error));

    /// <summary>Gets what the validators ask of a host: the processors a test names; every cadence falls due.</summary>
    private FakePipelineCapabilities Capabilities => new(CaptureProcessorKeys);

    private static IValidator<T> Adapt<T>(FluentValidation.IValidator<T> validator) => new FluentValidationAdapter<T>([validator]);

    private static string? Optional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>Tells whether the scheduler recomputes a row's next due time, as the module's update does.</summary>
    private static bool IsCadenceChanged(
        ScheduleModel previous,
        ScheduleDeclaration spec,
        PipelineStageOptions? stage) =>
        previous.ModeType != spec.ModeType || previous.Every != spec.Every || previous.MaxEvery != spec.MaxEvery
        || previous.Cron != spec.Cron?.Trim() || previous.TimeZone != spec.TimeZone
        || previous.Window != spec.Window || previous.IsEnabled != spec.IsEnabled
        || (stage is not null && (previous.Stage?.StartsOn != stage.StartsOn
            || (previous.Stage?.IsDisabled is true) != (stage.IsDisabled is true)));
}
