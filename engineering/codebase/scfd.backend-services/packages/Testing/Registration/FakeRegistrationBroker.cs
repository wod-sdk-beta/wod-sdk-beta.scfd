using WoD.Sdk.Beta.Be.Platforms.Enums;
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
/// <param name="time">The clock rows are stamped with; the system clock when omitted.</param>
public sealed partial class FakeRegistrationBroker(TimeProvider? time = null) : IRegistrationBroker, IContentSourceDeclarer
{
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";

    /// <summary>Holds the retention classes the fake accepts; it has no table for them.</summary>
    private static readonly HashSet<string> SeededRetentionClasses = ["standard", "youtube", "meta", "x", "telegram", "intake"];

    private readonly Lock gate = new();
    private readonly List<TenantModel> tenants = [];
    private readonly List<(ApiKeyModel Key, string Hash)> keys = [];
    private readonly List<ContentSourceModel> sources = [];
    private readonly List<ContentPublisherDto> publishers = [];
    private readonly List<PipelineModel> pipelines = [];
    private readonly HashSet<Guid> unloaded = [];

    private TimeProvider Clock => time ?? TimeProvider.System;

    /// <summary>Gets every issued secret by key identifier, in place of a consumer's secret store.</summary>
    public IDictionary<Guid, string> IssuedSecrets { get; } = new Dictionary<Guid, string>();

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

            var now = Clock.GetUtcNow();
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

            var now = Clock.GetUtcNow();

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
                keys[index] = (keys[index].Key with { Status = ApiKeyStatus.Revoked, RevokedAtUtc = Clock.GetUtcNow() }, keys[index].Hash);

            return Ok(keys[index].Key);
        }
    }

    /// <inheritdoc />
    public Task<Result<ContentSourceModel>> DeclareContentSourceAsync(ContentSourceRegistration registration, CancellationToken cancellationToken = default)
    {
        var spec = registration.Spec;
        if (!SeededRetentionClasses.Contains(registration.RetentionClass))
            return Fail<ContentSourceModel>(RegistrationErrors.Invalid($"The retention class '{registration.RetentionClass}' is not seeded."));

        lock (gate)
        {
            if (publishers.Find(item => item.Key == spec.ContentPublisherKey.Value) is not { } publisher)
                return Fail<ContentSourceModel>(RegistrationErrors.ContentPublisherKeyNotFound(spec.ContentPublisherKey.Value));

            var platformInstanceType = spec.PlatformInstanceType;
            var held = sources.FindIndex(source => source.Key == spec.Key.Value);

            if (held >= 0)
                return Redeclare(held, registration, platformInstanceType, publisher.Id);

            if (sources.Any(source => source.PlatformInstanceType == platformInstanceType && source.Url.AbsoluteUri == spec.Url.AbsoluteUri))
                return Fail<ContentSourceModel>(RegistrationErrors.ContentSourceAddressTaken(platformInstanceType, spec.Url.AbsoluteUri));

            var now = Clock.GetUtcNow();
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
                Status = registration.IsPaused ? ContentSourceStatus.Paused : ContentSourceStatus.Active,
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

    private Task<Result<ContentSourceModel>> Redeclare(int held, ContentSourceRegistration registration, PlatformInstanceType platformInstanceType, Guid publisherId)
    {
        var source = sources[held];

        if (source.PlatformInstanceType != platformInstanceType || source.Url.AbsoluteUri != registration.Spec.Url.AbsoluteUri || source.ContentPublisherId != publisherId)
            return Fail<ContentSourceModel>(RegistrationErrors.ContentSourceExists(registration.Spec.Key.Value));

        var status = registration.IsPaused ? ContentSourceStatus.Paused : ContentSourceStatus.Active;

        if (source.Status is ContentSourceStatus.Active or ContentSourceStatus.Paused && source.Status != status)
            source = source with { Status = status, StateSinceUtc = Clock.GetUtcNow() };
        source = source with { ModelProcessingModeType = registration.ModelProcessingModeType };
        sources[held] = source;

        return Ok(source);
    }

    /// <inheritdoc />
    public Task<Result<ContentPublisherDto>> DeclareContentPublisherAsync(ContentPublisherSpec spec, CancellationToken cancellationToken = default)
    {
        lock (gate)
        {
            var existing = publishers.Find(publisher => publisher.Key == spec.Key.Value)
                ?? publishers.Find(publisher => string.Equals(publisher.Name, spec.Name, StringComparison.OrdinalIgnoreCase));

            if (existing is not null)
                return existing.Key == spec.Key.Value
                    ? Ok(existing)
                    : Fail<ContentPublisherDto>(RegistrationErrors.ContentPublisherNameTaken(spec.Name, existing.Key, spec.Key.Value));

            var now = Clock.GetUtcNow();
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
            return Ok(publisher);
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

        if (scopeKey is null
            || (declaration.Name is { } name && Name(name, PipelineConstants.MaxNameLength) is null)
            || !IsValid(declaration.Schedules) || !IsValid(declaration.Steps) || !IsValid(declaration.Limits))
            return Fail<PipelineModel>(RegistrationErrors.Invalid("The pipeline is malformed."));

        lock (gate)
        {
            if (pipelines.Any(pipeline => pipeline.ContentSourceId == declaration.ContentSourceId && pipeline.ScopeKey == scopeKey))
                return Fail<PipelineModel>(RegistrationErrors.PipelineExists(scopeKey));

            var now = Clock.GetUtcNow();
            var pipeline = new PipelineModel
            {
                Id = Guid.CreateVersion7(now),
                
                ContentSourceId = declaration.ContentSourceId,
                ScopeKey = scopeKey,
                Scope = declaration.Scope ?? new PipelineScope(),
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

            if (update.Scope is null || update.Schedules is null || scopeKey is null
                || (update.Name is { } name && Name(name, PipelineConstants.MaxNameLength) is null)
                || !IsValid(update.Schedules)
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
            if (pipelines.Any(candidate => candidate.Id != pipelineId
                    && candidate.ContentSourceId == pipeline.ContentSourceId && candidate.ScopeKey == scopeKey))
                return Fail<PipelineModel>(RegistrationErrors.PipelineExists(scopeKey));

            var schedules = pipeline.Schedules.ToDictionary(row => row.Type);
            foreach (var previous in pipeline.Schedules)
                if (update.Schedules.All(spec => spec.Type != previous.Type))
                    schedules[previous.Type] = previous with { IsEnabled = false, NextDueAtUtc = null, TurnedOffAtUtc = TurnedOffAt(previous, false) };
            foreach (var spec in update.Schedules)
                schedules[spec.Type] = new ScheduleModel
                {
                    Id = schedules.GetValueOrDefault(spec.Type)?.Id ?? Guid.CreateVersion7(Clock.GetUtcNow()),
                    Type = spec.Type, ModeType = spec.ModeType, Every = spec.Every, MaxEvery = spec.MaxEvery,
                    Cron = spec.Cron?.Trim(), TimeZone = spec.TimeZone, Window = spec.Window, IsEnabled = spec.IsEnabled,
                    Stage = spec.Stage ?? schedules.GetValueOrDefault(spec.Type)?.Stage,
                    TurnedOffAtUtc = TurnedOffAt(schedules.GetValueOrDefault(spec.Type), spec.IsEnabled),
                };
            pipelines[index] = pipeline with
            {
                Name = update.Name?.Trim(), Scope = update.Scope, ScopeKey = scopeKey, Limits = limits,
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
            var now = Clock.GetUtcNow();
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
        isEnabled ? null : previous is { IsEnabled: true } ? Clock.GetUtcNow() : previous?.TurnedOffAtUtc;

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

    private static bool IsValid(IReadOnlyList<ScheduleDeclaration> schedules)
    {
        var kinds = new HashSet<WorkType>();
        return schedules.All(schedule =>
            PipelineConstants.SchedulableTypes.Contains(schedule.Type)
            && kinds.Add(schedule.Type)
            && TimeZoneInfo.TryFindSystemTimeZoneById(schedule.TimeZone, out _)
            && (schedule.Window is not { } window || window.Start != window.End)
            && schedule.ModeType switch
            {
                ScheduleModeType.Interval => schedule.Every >= PipelineConstants.MinIntervalFor(schedule.Type) && schedule.Cron is null,
                ScheduleModeType.Cron => schedule.Every is null && schedule.Cron?.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length is 5 or 6,
                ScheduleModeType.Adaptive => schedule.Every >= PipelineConstants.MinIntervalFor(schedule.Type) && schedule.MaxEvery >= schedule.Every,
                _ => true,
            });
    }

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
