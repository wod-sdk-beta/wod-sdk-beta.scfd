using Cronos;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Foundation.Time.Parsers;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Text.Json;
using System.Globalization;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Scfd.Registration;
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
public sealed partial class FakeRegistrationBroker(IUtcClock clock) : IRegistrationBroker, IContentSourceDeclarer
{
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";

    private static readonly ICronExpressionParser CronParser = new CronExpressionParser();

    private readonly Lock gate = new();
    private readonly List<TenantModel> tenants = [];
    private readonly List<(ApiKeyModel Key, string Hash)> keys = [];
    private readonly List<ContentSourceModel> sources = [];
    private readonly List<ContentPublisherDto> publishers = [];
    private readonly Dictionary<Guid, string> logoHashes = [];
    private readonly List<PipelineModel> pipelines = [];
    private readonly HashSet<Guid> unloaded = [];

    /// <summary>Gets every issued secret by key identifier, in place of a consumer's secret store.</summary>
    public IDictionary<Guid, string> IssuedSecrets { get; } = new Dictionary<Guid, string>();

    /// <summary>Gets the keys of the capture processors the host registers beside the default one; none at first.</summary>
    public ISet<string> CaptureProcessorKeys { get; } = new HashSet<string>(StringComparer.Ordinal);

    /// <inheritdoc />
    public Task<Result<TenantModel>> RegisterTenantAsync(TenantRegistration registration, CancellationToken cancellationToken = default)
    {
        var slug = registration.Slug?.Trim().ToLowerInvariant() ?? string.Empty;

        if (slug.Length is 0 or > RegistrationConstants.MaxSlugLength || !SlugRegex().IsMatch(slug))
            return Fail<TenantModel>(RegistrationErrors.Invalid("The slug is malformed."));
        if (Name(registration.Name, RegistrationConstants.MaxNameLength) is not { } name)
            return Fail<TenantModel>(RegistrationErrors.Invalid("The name is malformed."));

        lock (gate)
        {
            if (tenants.Any(tenant => tenant.Slug == slug))
                return Fail<TenantModel>(RegistrationErrors.TenantSlugTaken(slug));

            var now = clock.UtcNow;
            var tenant = new TenantModel
            {
                Id = Guid.CreateVersion7(now),
                Slug = slug,
                Name = name,
                Status = TenantStatus.Active,
                IsPlatformCredentialsAllowed = registration.IsPlatformCredentialsAllowed,
                CreatedAtUtc = now,
            };
            tenants.Add(tenant);
            return Ok(tenant);
        }
    }

    /// <inheritdoc />
    public Task<Result<TenantModel>> GetTenantAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        lock (gate)
            return tenants.FirstOrDefault(tenant => tenant.Id == tenantId) is { } tenant
                ? Ok(tenant)
                : Fail<TenantModel>(RegistrationErrors.TenantNotFound(tenantId));
    }

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<TenantModel>>> ListTenantsAsync(CancellationToken cancellationToken = default)
    {
        lock (gate)
            return Ok<IReadOnlyList<TenantModel>>([.. tenants.OrderBy(tenant => tenant.Slug, StringComparer.Ordinal)]);
    }

    /// <inheritdoc />
    public Task<Result<IssuedApiKeyModel>> IssueApiKeyAsync(Guid tenantId, ApiKeyIssue issue, CancellationToken cancellationToken = default)
    {
        lock (gate)
        {
            if (tenants.All(tenant => tenant.Id != tenantId))
                return Fail<IssuedApiKeyModel>(RegistrationErrors.TenantNotFound(tenantId));

            var now = clock.UtcNow;

            if (Name(issue.Name, ApiKeyConstants.MaxNameLength) is not { } name)
                return Fail<IssuedApiKeyModel>(RegistrationErrors.Invalid("The key name is malformed."));
            if (issue.Scopes is not { Count: > 0 } || issue.Scopes.Any(scope => !ScfdScopeConstants.TenantScopes.Contains(scope)))
                return Fail<IssuedApiKeyModel>(RegistrationErrors.Invalid("A key grants one or more tenant scopes."));
            if (issue.ExpiresAtUtc is { } expires && expires <= now)
                return Fail<IssuedApiKeyModel>(RegistrationErrors.Invalid("A key must expire in the future."));

            var secret = ApiKeyConstants.Marker + new string(RandomNumberGenerator.GetItems<char>(Alphabet, ApiKeyConstants.RandomLength));
            var key = new ApiKeyModel
            {
                Id = Guid.CreateVersion7(now),
                TenantId = tenantId,
                Name = name,
                Prefix = secret[..(ApiKeyConstants.Marker.Length + 8)],
                Scopes = [.. issue.Scopes.Distinct(StringComparer.Ordinal)
                    .Select(scope => JsonSerializer.SerializeToElement(scope).Deserialize<ApiKeyScopeType>())],
                Status = ApiKeyStatus.Active,
                CreatedAtUtc = now,
                ExpiresAtUtc = issue.ExpiresAtUtc?.ToUniversalTime(),
            };
            keys.Add((key, Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(secret)))));
            IssuedSecrets[key.Id] = secret;
            return Ok(new IssuedApiKeyModel { Key = key, Secret = secret });
        }
    }

    /// <inheritdoc />
    public Task<Result<ApiKeyModel>> GetApiKeyAsync(Guid keyId, CancellationToken cancellationToken = default)
    {
        lock (gate)
            return keys.FirstOrDefault(entry => entry.Key.Id == keyId).Key is { } key
                ? Ok(key)
                : Fail<ApiKeyModel>(RegistrationErrors.ApiKeyNotFound(keyId));
    }

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<ApiKeyModel>>> ListApiKeysAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        lock (gate)
        {
            if (tenants.All(tenant => tenant.Id != tenantId))
                return Fail<IReadOnlyList<ApiKeyModel>>(RegistrationErrors.TenantNotFound(tenantId));

            return Ok<IReadOnlyList<ApiKeyModel>>([.. keys.Select(entry => entry.Key).Where(key => key.TenantId == tenantId)]);
        }
    }

    /// <inheritdoc />
    public Task<Result<ApiKeyModel>> RevokeApiKeyAsync(Guid tenantId, Guid keyId, CancellationToken cancellationToken = default)
    {
        lock (gate)
        {
            var index = keys.FindIndex(entry => entry.Key.Id == keyId && entry.Key.TenantId == tenantId);

            if (index < 0)
                return Fail<ApiKeyModel>(RegistrationErrors.ApiKeyNotFound(keyId));

            if (keys[index].Key.Status == ApiKeyStatus.Active)
                keys[index] = (keys[index].Key with { Status = ApiKeyStatus.Revoked, RevokedAtUtc = clock.UtcNow }, keys[index].Hash);

            return Ok(keys[index].Key);
        }
    }

    /// <inheritdoc />
    public Task<Result<ContentSourceModel>> DeclareContentSourceAsync(ContentSourceRegistration registration, CancellationToken cancellationToken = default)
    {
        var spec = registration.Spec;
        lock (gate)
        {
            if (publishers.Find(item => item.Key == spec.ContentPublisherKey.Value) is not { } publisher)
                return Fail<ContentSourceModel>(AppErrorFactory.Conflict(
                    $"Content source {spec.Key.Value} names publisher {spec.ContentPublisherKey.Value}, which the registry does not hold."));

            var platformInstanceType = spec.PlatformInstanceType;
            var held = sources.FindIndex(source => source.Key == spec.Key.Value);

            if (held >= 0)
                return Redeclare(held, spec, publisher.Id);

            if (sources.Any(source => source.PlatformInstanceType == platformInstanceType && source.Url.AbsoluteUri == spec.Url.AbsoluteUri))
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
            sources.Add(source);
            return Ok(source);
        }
    }

    /// <inheritdoc />
    public Task<Result<ContentSourceModel>> GetContentSourceAsync(Guid contentSourceId, CancellationToken cancellationToken = default)
    {
        lock (gate)
            return sources.FirstOrDefault(source => source.Id == contentSourceId) is { } source
                ? Ok(source)
                : Fail<ContentSourceModel>(RegistrationErrors.ContentSourceNotFound(contentSourceId));
    }

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<ContentSourceModel>>> ListContentSourcesAsync(CancellationToken cancellationToken = default)
    {
        lock (gate)
        {
            return Ok<IReadOnlyList<ContentSourceModel>>([.. sources
                .OrderBy(source => source.Key, StringComparer.Ordinal)]);
        }
    }

    /// <summary>Takes a held key's new name and read method, as the sync does; its settings stay as they are.</summary>
    private Task<Result<ContentSourceModel>> Redeclare(int held, ContentSourceSpec spec, Guid publisherId)
    {
        var source = sources[held];

        if (source.PlatformInstanceType != spec.PlatformInstanceType || source.Url.AbsoluteUri != spec.Url.AbsoluteUri || source.ContentPublisherId != publisherId)
            return Fail<ContentSourceModel>(RegistrationErrors.ContentSourceExists(spec.Key.Value));

        sources[held] = source with { Name = spec.Name, ReadMethod = spec.ReadMethod };
        return Ok(sources[held]);
    }

    /// <inheritdoc />
    public Task<Result<ContentPublisherDto>> DeclareContentPublisherAsync(ContentPublisherSpec spec, CancellationToken cancellationToken = default)
    {
        var logo = Convert.ToHexStringLower(SHA256.HashData(spec.Logo.Content.Span));
        lock (gate)
        {
            if (publishers.Find(publisher => publisher.Key != spec.Key.Value
                    && string.Equals(publisher.Name, spec.Name, StringComparison.OrdinalIgnoreCase)) is { } holder)
                return Fail<ContentPublisherDto>(RegistrationErrors.ContentPublisherNameTaken(spec.Name, holder.Key, spec.Key.Value));

            var now = clock.UtcNow;
            var held = publishers.FindIndex(publisher => publisher.Key == spec.Key.Value);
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
                publishers.Add(publisher);
                logoHashes[publisher.Id] = logo;
                return Ok(publisher);
            }

            var current = publishers[held];
            var isNewLogo = logoHashes[current.Id] != logo;
            if (isNewLogo || current.Name != spec.Name || current.Description != spec.Description)
            {
                publishers[held] = current with
                {
                    Name = spec.Name, Description = spec.Description,
                    LogoFileId = isNewLogo ? Guid.CreateVersion7(now) : current.LogoFileId, UpdatedAt = now,
                };
                logoHashes[current.Id] = logo;
            }

            return Ok(publishers[held]);
        }
    }

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<ContentPublisherDto>>> ListContentPublishersAsync(CancellationToken cancellationToken = default)
    {
        lock (gate)
        {
            return Ok<IReadOnlyList<ContentPublisherDto>>([.. publishers
                .OrderBy(publisher => publisher.Name, StringComparer.OrdinalIgnoreCase).ThenBy(publisher => publisher.Id)]);
        }
    }

    /// <inheritdoc />
    public Task<Result<PipelineModel>> DeclarePipelineAsync(PipelineDeclaration declaration, CancellationToken cancellationToken = default)
    {
        ContentSourceModel? source;

        lock (gate)
        {
            source = sources.FirstOrDefault(candidate => candidate.Id == declaration.ContentSourceId);
        }

        if (source is null)
            return Fail<PipelineModel>(RegistrationErrors.ContentSourceNotFound(declaration.ContentSourceId));

        var scopeKey = ScopeKey(declaration.Scope);

        if (ScheduleError(declaration.Schedules, null) is { } refused)
            return Fail<PipelineModel>(refused);
        if (scopeKey is null
            || (declaration.Name is { } name && Name(name, PipelineConstants.MaxNameLength) is null)
            || !IsValid(declaration.Steps) || !IsValid(declaration.Limits))
            return Fail<PipelineModel>(RegistrationErrors.Invalid("The pipeline is malformed."));
        if (NormalizeScope(declaration.Scope ?? new()) is not { } scope)
            return Fail<PipelineModel>(RegistrationErrors.Invalid("The scope's parameters are malformed."));

        lock (gate)
        {
            if (pipelines.Any(pipeline => pipeline.ContentSourceId == declaration.ContentSourceId && pipeline.ScopeKey == scopeKey))
                return Fail<PipelineModel>(RegistrationErrors.PipelineExists(scopeKey));

            var now = clock.UtcNow;
            var pipeline = new PipelineModel
            {
                Id = Guid.CreateVersion7(now),
                
                ContentSourceId = declaration.ContentSourceId,
                ScopeKey = scopeKey,
                Scope = scope,
                Name = declaration.Name?.Trim(),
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
            pipelines.Add(pipeline);
            return Ok(pipeline);
        }
    }

    /// <inheritdoc />
    public Task<Result<PipelineModel>> UpdatePipelineAsync(Guid pipelineId, PipelineUpdate update, CancellationToken cancellationToken = default)
    {
        lock (gate)
        {
            int index = pipelines.FindIndex(candidate => candidate.Id == pipelineId);

            if (index < 0)
                return Fail<PipelineModel>(RegistrationErrors.PipelineNotFound(pipelineId));

            var pipeline = pipelines[index];
            var source = sources.Single(candidate => candidate.Id == pipeline.ContentSourceId);
            var scopeKey = ScopeKey(update.Scope);
            var disabledStages = pipeline.Schedules.Where(row => row.Stage?.IsDisabled is true).Select(row => row.Type).ToHashSet();

            if (update.Schedules is not null && ScheduleError(update.Schedules, disabledStages) is { } refused)
                return Fail<PipelineModel>(refused);
            if (update.Scope is null || update.Schedules is null || scopeKey is null
                || (update.Name is { } name && Name(name, PipelineConstants.MaxNameLength) is null)
                || update.Limits?.MaxPages is < 1 or > PipelineConstants.MaxPagesOnUpdate)
                return Fail<PipelineModel>(RegistrationErrors.Invalid("The pipeline is malformed."));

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
            if (!IsValid(limits))
                return Fail<PipelineModel>(RegistrationErrors.Invalid("The pipeline's limits are malformed."));
            if ((IsSameScope(pipeline.Scope, update.Scope) ? pipeline.Scope : NormalizeScope(update.Scope)) is not { } scope)
                return Fail<PipelineModel>(RegistrationErrors.Invalid("The scope's parameters are malformed."));
            if (pipelines.Any(candidate => candidate.Id != pipelineId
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
            pipelines[index] = pipeline with
            {
                Name = update.Name?.Trim(), Scope = scope, ScopeKey = scopeKey, Limits = limits,
                Schedules = [.. schedules.Values.OrderBy(row => row.Type)],
            };
            return Ok(pipelines[index]);
        }
    }

    /// <inheritdoc />
    public Task<Result<PipelineModel>> GetPipelineAsync(Guid pipelineId, CancellationToken cancellationToken = default)
    {
        lock (gate)
            return pipelines.FirstOrDefault(pipeline => pipeline.Id == pipelineId) is { } pipeline
                ? Ok(pipeline)
                : Fail<PipelineModel>(RegistrationErrors.PipelineNotFound(pipelineId));
    }

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<PipelineModel>>> ListPipelinesAsync(CancellationToken cancellationToken = default)
    {
        lock (gate)
        {
            return Ok<IReadOnlyList<PipelineModel>>([.. pipelines]);
        }
    }

    /// <summary>Adds the pipelines of a plan's targets, each with its schedules off, as the startup sync does.</summary>
    /// <param name="plan">The plan of a declared source; a target the fake already holds stays as it is.</param>
    public void ApplyPlan(PipelinePlanDeclaration plan)
    {
        ArgumentNullException.ThrowIfNull(plan);

        lock (gate)
        {
            var source = sources.Single(candidate => candidate.Key == plan.ContentSourceKey.Value);
            var now = clock.UtcNow;
            foreach (var target in plan.Targets.Where(target => !pipelines.Any(row => row.ContentSourceId == source.Id && row.TargetKey == target.Key)))
                pipelines.Add(new PipelineModel
                {
                    Id = Guid.CreateVersion7(now),
                    ContentSourceId = source.Id,
                    TargetKey = target.Key,
                    ScopeKey = ScopeKey(new PipelineScope { Url = target.Url })!,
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
        lock (gate)
            sources[sources.FindIndex(stored => stored.Id == source.Id)] = source;
    }

    /// <summary>Sets whether this host loads a source's package; a declared source starts loaded.</summary>
    /// <param name="contentSourceId">The source.</param>
    /// <param name="isLoaded">Whether the host loads its package; one it does not load starts no run.</param>
    public void SetLoaded(Guid contentSourceId, bool isLoaded)
    {
        lock (gate)
            _ = isLoaded ? unloaded.Remove(contentSourceId) : unloaded.Add(contentSourceId);
    }

    internal bool IsLoaded(Guid contentSourceId)
    {
        lock (gate)
            return !unloaded.Contains(contentSourceId);
    }

    /// <summary>Sets a pipeline's next due capture time, as the scheduler would.</summary>
    /// <param name="pipelineId">The pipeline.</param>
    /// <param name="kind">The schedule row's work kind.</param>
    /// <param name="nextDueAtUtc">The time the row is next due.</param>
    /// <returns>The pipeline; <c>NotFound</c> when no pipeline or row matches.</returns>
    public Result<PipelineModel> SetNextDue(Guid pipelineId, WorkType kind, DateTimeOffset? nextDueAtUtc)
    {
        lock (gate)
        {
            int index = pipelines.FindIndex(pipeline => pipeline.Id == pipelineId);

            if (index < 0 || pipelines[index].Schedules.All(row => row.Type != kind))
                return Result<PipelineModel>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));

            pipelines[index] = pipelines[index] with
            {
                Schedules = [.. pipelines[index].Schedules.Select(row => row.Type == kind ? row with { NextDueAtUtc = nextDueAtUtc } : row)],
            };
            return Result<PipelineModel>.Ok(pipelines[index]);
        }
    }

    internal Result<PipelineModel> SetPipelineState(Guid pipelineId, PipelineStatus state, PipelinePauseReasonType? pauseReason)
    {
        lock (gate)
        {
            int index = pipelines.FindIndex(pipeline => pipeline.Id == pipelineId);

            if (index < 0)
                return Result<PipelineModel>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));

            pipelines[index] = pipelines[index] with { Status = state, PauseReasonType = pauseReason };
            return Result<PipelineModel>.Ok(pipelines[index]);
        }
    }

    private DateTimeOffset? TurnedOffAt(ScheduleModel? previous, bool isEnabled) =>
        isEnabled ? null : previous is { IsEnabled: true } ? clock.UtcNow : previous?.TurnedOffAtUtc;

    private static Task<Result<T>> Ok<T>(T value) where T : notnull => Task.FromResult(Result<T>.Ok(value));

    private static Task<Result<T>> Fail<T>(AppError error) where T : notnull => Task.FromResult(Result<T>.Fail(error));

    private static string? Name(string? value, int maxLength) =>
        value?.Trim() is { Length: > 0 } trimmed && trimmed.Length <= maxLength ? trimmed : null;

    private static string? Optional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? ScopeKey(PipelineScope? scope)
    {
        var url = scope?.Url?.Trim();
        var parameters = scope?.Parameters ?? new Dictionary<string, string>();

        if (scope?.IsRestrictedToPath == true && string.IsNullOrEmpty(url))
            return null;
        if (string.IsNullOrEmpty(url) && parameters.Count == 0)
            return PipelineConstants.WholeScopeKey;

        var parts = new List<string>();
        if (!string.IsNullOrEmpty(url))
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
                return null;

            var query = string.Join('&', uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries).OrderBy(pair => pair, StringComparer.Ordinal));
            var normalized = uri.Scheme + "://" + uri.IdnHost.ToLowerInvariant()
                + (uri.IsDefaultPort ? string.Empty : ":" + uri.Port.ToString(CultureInfo.InvariantCulture))
                + uri.AbsolutePath + (query.Length > 0 ? "?" + query : string.Empty);
            parts.Add("url=" + Uri.EscapeDataString(normalized));
        }

        foreach (var (name, value) in parameters.OrderBy(pair => pair.Key.Trim(), StringComparer.Ordinal))
        {
            if (string.IsNullOrWhiteSpace(name))
                return null;

            parts.Add(Uri.EscapeDataString(name.Trim()) + "=" + Uri.EscapeDataString(value?.Trim() ?? string.Empty));
        }

        var key = (scope?.IsRestrictedToPath == true ? "path:" : string.Empty) + string.Join('&', parts);
        return key.Length <= PipelineConstants.MaxScopeKeyLength ? key : null;
    }

    /// <summary>Returns the scope with its parameters trimmed, or null when one is named url or stated twice.</summary>
    private static PipelineScope? NormalizeScope(PipelineScope scope)
    {
        var parameters = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (name, value) in scope.Parameters ?? new Dictionary<string, string>())
            if (name.Trim() == "url" || !parameters.TryAdd(name.Trim(), value?.Trim() ?? string.Empty))
                return null;

        return scope with { Parameters = parameters };
    }

    private static bool IsSameScope(PipelineScope stored, PipelineScope stated)
    {
        static IEnumerable<(string, string)> Parameters(PipelineScope scope) => (scope.Parameters ?? new Dictionary<string, string>())
            .Select(pair => (Name: pair.Key.Trim(), Value: pair.Value?.Trim() ?? string.Empty))
            .OrderBy(pair => pair.Name, StringComparer.Ordinal).ThenBy(pair => pair.Value, StringComparer.Ordinal);

        return (stored.Url?.Trim() ?? string.Empty) == (stated.Url?.Trim() ?? string.Empty)
            && stored.IsRestrictedToPath == stated.IsRestrictedToPath
            && Parameters(stored).SequenceEqual(Parameters(stated));
    }

    /// <summary>Returns the module's refusal of the rows by what they state, or null.</summary>
    private AppError? ScheduleError(IReadOnlyList<ScheduleDeclaration> schedules, IReadOnlySet<WorkType>? disabledStages) =>
        PipelineScheduleRules.Validate(schedules, CaptureProcessorKeys.Contains, CanReadCron, checkFirstSlot: _ => null, disabledStages);

    private static bool CanReadCron(string? expression)
    {
        try
        {
            CronParser.Parse(expression!.Trim());
            return true;
        }
        catch (CronFormatException)
        {
            return false;
        }
    }

    /// <summary>Tells whether the scheduler recomputes a row's next due time, as the module's update does.</summary>
    private static bool IsCadenceChanged(ScheduleModel previous, ScheduleDeclaration spec, PipelineStageOptions? stage) =>
        previous.ModeType != spec.ModeType || previous.Every != spec.Every || previous.MaxEvery != spec.MaxEvery
        || previous.Cron != spec.Cron?.Trim() || previous.TimeZone != spec.TimeZone
        || previous.Window != spec.Window || previous.IsEnabled != spec.IsEnabled
        || (stage is not null && (previous.Stage?.StartsOn != stage.StartsOn
            || (previous.Stage?.IsDisabled is true) != (stage.IsDisabled is true)));

    private static bool IsValid(IReadOnlyDictionary<string, StepOverride> steps) =>
        steps.All(pair => StepKeyRegex().IsMatch(pair.Key) && IsStep(pair.Value.Lane, pair.Value.MaxUsdPerMonth));

    private static bool IsValid(PipelineLimits limits) =>
        limits.PageSize is null or (>= 1 and <= 1000)
        && limits.MaxPages is null or (>= 1 and <= PipelineConstants.MaxPagesCap)
        && limits.MaxItems is null or (>= 1 and <= PipelineConstants.MaxItemsCap)
        && limits.MaxRequests is not <= 0 && limits.MaxBytes is not <= 0 && limits.MaxProbes is not <= 0
        && (limits.MaxDuration is not { } duration || duration > TimeSpan.Zero);

    private static bool IsStep(string? lane, decimal? maxUsdPerMonth) =>
        (lane is null || StepKeyRegex().IsMatch(lane)) && maxUsdPerMonth is not < 0;

    [GeneratedRegex("^[a-z0-9](?:[a-z0-9-]*[a-z0-9])?$")]
    private static partial Regex SlugRegex();

    [GeneratedRegex(StepConstants.KeyPattern)]
    private static partial Regex StepKeyRegex();
}
