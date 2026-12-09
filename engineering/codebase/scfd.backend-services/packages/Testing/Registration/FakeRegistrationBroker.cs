using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Text.Json;
using System.Globalization;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Foundation.Validation;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers;
using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Validators;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Validators;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.SocialMedia.Instagram.Constants;
using WoW.Two.Sdk.Beta.Be.SocialMedia.Telegram.Constants;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Testing.Registration;

/// <summary>Integrates an in-memory stand-in for SCFD's registry, for a consumer's tests; it passes the conformance
/// suite, so a test may rely on it as on the module.</summary>
/// <param name="time">The clock rows are stamped with; the system clock when omitted.</param>
/// <param name="publisherValidator">The validator of a declared publisher; the publisher rules when omitted.</param>
/// <param name="sourceValidator">The validator of a declared source; the source rules when omitted.</param>
public sealed partial class FakeRegistrationBroker(TimeProvider? time = null, IValidator<PostPublisherSpec>? publisherValidator = null,
    IValidator<PostSourceSpec>? sourceValidator = null) : IRegistrationBroker, IPostSourceDeclarer
{
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";

    /// <summary>Holds the retention classes the module's store seeds; the fake has no table to read them from.</summary>
    private static readonly HashSet<string> SeededRetentionClasses = ["standard", "youtube", "meta", "x", "telegram", "intake"];

    private readonly Lock gate = new();
    private readonly List<TenantModel> tenants = [];
    private readonly List<(ApiKeyModel Key, string Hash)> keys = [];
    private readonly List<PostSourceModel> sources = [];
    private readonly List<PostPublisherModel> publishers = [];
    private readonly List<PipelineModel> pipelines = [];

    private readonly IValidator<PostPublisherSpec> publisherRules =
        publisherValidator ?? new FluentValidationAdapter<PostPublisherSpec>([new PostPublisherSpecValidator()]);

    private readonly IValidator<PostSourceSpec> sourceRules =
        sourceValidator ?? new FluentValidationAdapter<PostSourceSpec>([new PostSourceSpecValidator()]);

    private TimeProvider Clock => time ?? TimeProvider.System;

    /// <summary>Gets every secret the fake issued, by key identifier — the fake's stand-in for a consumer's secret store.</summary>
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
    public Task<Result<PostSourceModel>> DeclarePostSourceAsync(PostSourceRegistration registration, CancellationToken cancellationToken = default)
    {
        if (sourceRules.Validate(registration.Spec) is { } validationError)
            return Fail<PostSourceModel>(validationError);

        var spec = registration.Spec;
        if (CanonicalUrl(spec.Type, spec.Url) is not { } url)
            return Fail<PostSourceModel>(RegistrationErrors.Invalid("The address is malformed."));
        if (registration.PostPublisherId == Guid.Empty)
            return Fail<PostSourceModel>(RegistrationErrors.Invalid("A source names the publisher code declared for it."));
        var name = spec.Name.Trim();
        if (name is { Length: 0 or > PostSourceConstants.MaxNameLength })
            return Fail<PostSourceModel>(RegistrationErrors.Invalid($"The name must be 1–{PostSourceConstants.MaxNameLength} characters."));
        if (registration.RobotsPolicyType != RobotsPolicyType.Obey)
            return Fail<PostSourceModel>(RegistrationErrors.Invalid("A declared source reads inside robots.txt: its robots policy is obey."));
        if (!SeededRetentionClasses.Contains(registration.RetentionClass))
            return Fail<PostSourceModel>(RegistrationErrors.Invalid($"The retention class '{registration.RetentionClass}' is not seeded."));
        if ((registration.CheckPolicy is { } checkPolicy && !PostSourceConstants.CheckPolicies.Contains(checkPolicy))
            || !Enum.IsDefined(registration.ModelProcessingModeType)
            || (registration.CapabilityPolicy is { } policy && !IsValid(policy)))
            return Fail<PostSourceModel>(RegistrationErrors.Invalid("The source is malformed."));

        lock (gate)
        {
            if (!publishers.Exists(publisher => publisher.Id == registration.PostPublisherId))
                return Fail<PostSourceModel>(RegistrationErrors.PostPublisherNotFound(registration.PostPublisherId));

            if (sources.Any(source => source.Key == spec.Key))
                return Fail<PostSourceModel>(RegistrationErrors.PostSourceExists(spec.Key));
            if (sources.Any(source => source.Type == spec.Type && source.Url == url))
                return Fail<PostSourceModel>(RegistrationErrors.PostSourceAddressTaken(spec.Type, url.AbsoluteUri));

            var now = Clock.GetUtcNow();
            var source = new PostSourceModel
            {
                Id = Guid.CreateVersion7(now),
                Key = spec.Key,
                Type = spec.Type,
                Url = url,
                ReadMethod = spec.ReadMethod,
                Name = name,
                PostPublisherId = registration.PostPublisherId,
                Permission = registration.Permission,
                ModelProcessingModeType = registration.ModelProcessingModeType,
                RobotsPolicyType = registration.RobotsPolicyType,
                RetentionClass = registration.RetentionClass,
                CheckPolicy = registration.CheckPolicy,
                CapabilityPolicy = registration.CapabilityPolicy ?? new CapabilityPolicy(),
                Status = PostSourceStatus.Active,
                StateSinceUtc = now,
                CreatedAtUtc = now,
            };
            sources.Add(source);
            return Ok(source);
        }
    }

    /// <inheritdoc />
    public Task<Result<PostSourceModel>> GetPostSourceAsync(Guid postSourceId, CancellationToken cancellationToken = default)
    {
        lock (gate)
            return sources.FirstOrDefault(source => source.Id == postSourceId) is { } source
                ? Ok(source)
                : Fail<PostSourceModel>(RegistrationErrors.PostSourceNotFound(postSourceId));
    }

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<PostSourceModel>>> ListPostSourcesAsync(CancellationToken cancellationToken = default)
    {
        lock (gate)
        {
            return Ok<IReadOnlyList<PostSourceModel>>([.. sources
                .OrderBy(source => source.Key, StringComparer.Ordinal)]);
        }
    }

    /// <inheritdoc />
    public Task<Result<PostSourceModel>> UpdatePostSourceAsync(Guid postSourceId, PostSourceUpdate update, CancellationToken cancellationToken = default)
    {
        var (mode, hasModeConflict) = update.ResolveModelProcessing();

        if (hasModeConflict || mode is { } requested && !Enum.IsDefined(requested))
            return Fail<PostSourceModel>(RegistrationErrors.Invalid("Set modelProcessing, or isAiAllowed that agrees with it."));

        // A source always has a name: a blank or oversized one is refused.
        var displayName = update.Name is null ? null : Name(update.Name, RegistrationConstants.MaxNameLength);

        if (update.Name is not null && displayName is null)
            return Fail<PostSourceModel>(RegistrationErrors.Invalid("The name is malformed."));

        lock (gate)
        {
            var index = sources.FindIndex(source => source.Id == postSourceId);

            if (index < 0)
                return Fail<PostSourceModel>(RegistrationErrors.PostSourceNotFound(postSourceId));

            var source = sources[index];

            if (update.IsPaused is not null && source.Status is not (PostSourceStatus.Active or PostSourceStatus.Paused))
                return Fail<PostSourceModel>(AppErrorFactory.Conflict("The source cannot change its master pause while unavailable or retired."));

            if (update.PostPublisherId is { } postPublisherId)
            {
                if (publishers.FirstOrDefault(publisher => publisher.Id == postPublisherId) is not { } publisher)
                    return Fail<PostSourceModel>(RegistrationErrors.PostPublisherNotFound(postPublisherId));
                source = source with { PostPublisherId = postPublisherId };
            }

            if (displayName is not null)
                source = source with { Name = displayName };
            if (update.IsPaused is { } isPaused && source.Status != (isPaused ? PostSourceStatus.Paused : PostSourceStatus.Active))
                source = source with { Status = isPaused ? PostSourceStatus.Paused : PostSourceStatus.Active, StateSinceUtc = Clock.GetUtcNow() };
            if (mode is { } processing)
                source = source with { ModelProcessingModeType = processing };
            sources[index] = source;
            return Ok(source);
        }
    }

    /// <inheritdoc />
    public Task<Result<PostPublisherModel>> DeclarePostPublisherAsync(PostPublisherSpec spec, CancellationToken cancellationToken = default)
    {
        if (publisherRules.Validate(spec) is { } error)
            return Fail<PostPublisherModel>(error);

        lock (gate)
        {
            var existing = publishers.Find(publisher => publisher.Key == spec.Key)
                ?? publishers.Find(publisher => string.Equals(publisher.Name, spec.Name, StringComparison.OrdinalIgnoreCase));

            if (existing is not null)
                return Ok(existing);

            var now = Clock.GetUtcNow();
            var publisher = new PostPublisherModel
            {
                Id = Guid.CreateVersion7(now),
                Key = spec.Key,
                Name = spec.Name,
                Description = spec.Description,
                IsRegistered = true,
                CreatedAt = now,
                UpdatedAt = now,
            };
            publishers.Add(publisher);
            return Ok(publisher);
        }
    }

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<PostPublisherModel>>> ListPostPublishersAsync(CancellationToken cancellationToken = default)
    {
        lock (gate)
        {
            return Ok<IReadOnlyList<PostPublisherModel>>([.. publishers
                .OrderBy(publisher => publisher.Name, StringComparer.OrdinalIgnoreCase).ThenBy(publisher => publisher.Id)]);
        }
    }

    /// <inheritdoc />
    public Task<Result<PipelineModel>> DeclarePipelineAsync(PipelineDeclaration declaration, CancellationToken cancellationToken = default)
    {
        PostSourceModel? source;

        lock (gate)
        {
            source = sources.FirstOrDefault(candidate => candidate.Id == declaration.PostSourceId);
        }

        if (source is null)
            return Fail<PipelineModel>(RegistrationErrors.PostSourceNotFound(declaration.PostSourceId));

        var scopeKey = ScopeKey(declaration.Scope);

        if (source.Permission == PostSourcePermission.Denied || scopeKey is null
            || (declaration.Name is { } name && Name(name, PipelineConstants.MaxNameLength) is null)
            || !IsValid(declaration.Schedules) || !IsValid(declaration.Steps) || !IsValid(declaration.Limits))
            return Fail<PipelineModel>(RegistrationErrors.Invalid("The pipeline is malformed."));

        lock (gate)
        {
            if (pipelines.Any(pipeline => pipeline.PostSourceId == declaration.PostSourceId && pipeline.ScopeKey == scopeKey))
                return Fail<PipelineModel>(RegistrationErrors.PipelineExists(scopeKey));

            var now = Clock.GetUtcNow();
            var pipeline = new PipelineModel
            {
                Id = Guid.CreateVersion7(now),
                
                PostSourceId = declaration.PostSourceId,
                ScopeKey = scopeKey,
                Scope = declaration.Scope ?? new PipelineScope(),
                Name = declaration.Name?.Trim(),
                Status = source.Permission is PostSourcePermission.Open or PostSourcePermission.Granted ? PipelineStatus.Active : PipelineStatus.PendingApproval,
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
            var source = sources.Single(candidate => candidate.Id == pipeline.PostSourceId);
            var scopeKey = ScopeKey(update.Scope);

            if (update.Scope is null || update.Schedules is null || scopeKey is null
                || source.Permission == PostSourcePermission.Denied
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

            if (!IsValid(limits))
                return Fail<PipelineModel>(RegistrationErrors.Invalid("The pipeline's limits are malformed."));
            if (pipelines.Any(candidate => candidate.Id != pipelineId
                    && candidate.PostSourceId == pipeline.PostSourceId && candidate.ScopeKey == scopeKey))
                return Fail<PipelineModel>(RegistrationErrors.PipelineExists(scopeKey));

            var schedules = pipeline.Schedules.ToDictionary(row => row.Type);
            foreach (var previous in pipeline.Schedules)
                if (update.Schedules.All(spec => spec.Type != previous.Type))
                    schedules[previous.Type] = previous with { IsEnabled = false, NextDueAtUtc = null };
            foreach (var spec in update.Schedules)
                schedules[spec.Type] = new ScheduleModel
                {
                    Id = schedules.GetValueOrDefault(spec.Type)?.Id ?? Guid.CreateVersion7(Clock.GetUtcNow()),
                    Type = spec.Type, ModeType = spec.ModeType, Every = spec.Every, MaxEvery = spec.MaxEvery,
                    Cron = spec.Cron?.Trim(), TimeZone = spec.TimeZone, Window = spec.Window, IsEnabled = spec.IsEnabled,
                    Stage = spec.Stage ?? schedules.GetValueOrDefault(spec.Type)?.Stage,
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

    /// <summary>Sets a pipeline's next due capture time, as the scheduler would; for a consumer's overview tests.</summary>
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

    private static Task<Result<T>> Ok<T>(T value) where T : notnull => Task.FromResult(Result<T>.Ok(value));

    private static Task<Result<T>> Fail<T>(AppError error) where T : notnull => Task.FromResult(Result<T>.Fail(error));

    private static string? Name(string? value, int maxLength) =>
        value?.Trim() is { Length: > 0 } trimmed && trimmed.Length <= maxLength ? trimmed : null;

    private static string? Optional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>Returns a source address in its canonical form, as the module stores it: an absolute http or https URL with no
    /// fragment, a Telegram channel as <c>https://t.me/{channel}</c> and an Instagram account as
    /// <c>https://www.instagram.com/{account}/</c>; <c>null</c> when the address is malformed for the type.</summary>
    private static Uri? CanonicalUrl(PostSourceType type, Uri? url)
    {
        if (url is not { IsAbsoluteUri: true } || url.Scheme is not ("http" or "https"))
            return null;

        var canonical = new UriBuilder(url) { Fragment = string.Empty }.Uri;
        var segments = canonical.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries).Select(Uri.UnescapeDataString).ToArray();

        switch (type)
        {
            case PostSourceType.Telegram:
                var channel = (segments is ["s", { } named, ..] ? named : segments.FirstOrDefault() ?? string.Empty).ToLowerInvariant();

                return canonical.IdnHost == TelegramConstants.Host && System.Text.RegularExpressions.Regex.IsMatch(channel, "^[a-z][a-z0-9_]{3,31}$")
                    ? new Uri($"https://{TelegramConstants.Host}/{channel}")
                    : null;
            case PostSourceType.Instagram:
                var account = (segments.FirstOrDefault() ?? string.Empty).ToLowerInvariant();

                return canonical.IdnHost is InstagramConstants.ApexHost or InstagramConstants.Host && account.Length > 0
                    ? new Uri($"https://{InstagramConstants.Host}/{Uri.EscapeDataString(account)}/")
                    : null;
            default:
                return canonical.AbsoluteUri.Length <= PostSourceConstants.MaxUrlLength ? canonical : null;
        }
    }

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

    private static bool IsValid(CapabilityPolicy policy) =>
        (policy.Defaults is null || IsStep(policy.Defaults.Lane, policy.Defaults.MaxUsdPerMonth))
        && policy.Steps.All(pair => StepKeyRegex().IsMatch(pair.Key) && IsStep(pair.Value.Lane, pair.Value.MaxUsdPerMonth))
        && policy.MonthUsd is not < 0;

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
