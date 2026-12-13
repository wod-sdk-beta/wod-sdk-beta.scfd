using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.PostPublishers;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

/// <summary>Applies a marketplace profile: its tenant, sources, per-search pipelines, subscriptions and key.</summary>
/// <remarks>Described in <c>engineering/codebase/scfd.backend-services/sources/Module/module.md</c>.</remarks>
public sealed class MarketplaceProvisioner
{
    private static readonly SemaphoreSlim SetupGate = new(1, 1);

    private readonly IRegistrationBroker registry;
    private readonly IPostSourceDeclarations declarations;
    private readonly IDeliveryBroker delivery;
    private readonly IPostSourceCatalogRecords? records;
    private readonly MarketplaceRegisteredSites registered;

    /// <summary>Composes setup over the registry, the host's declarations, delivery and the catalog records.</summary>
    /// <param name="registry">The registry setup writes to.</param>
    /// <param name="declarations">The host's publisher and source declarations.</param>
    /// <param name="delivery">The delivery broker subscriptions are made in.</param>
    /// <param name="records">The instance's catalog records, or none.</param>
    /// <param name="registered">The sites to provision, or none for the instance's set.</param>
    internal MarketplaceProvisioner(IRegistrationBroker registry, IPostSourceDeclarations declarations, IDeliveryBroker delivery,
        IPostSourceCatalogRecords? records = null, MarketplaceRegisteredSites? registered = null)
    {
        this.registry = registry;
        this.declarations = declarations;
        this.delivery = delivery;
        this.records = records;
        this.registered = registered ?? MarketplaceRegisteredSites.Current;
    }

    /// <summary>Creates what the profile names and is missing, for the registered sites only.</summary>
    /// <remarks>Repeat calls reuse identities and issue no key unless <paramref name="keys"/> asks.</remarks>
    /// <param name="profile">The profile to apply.</param>
    /// <param name="enableSchedules">Whether the capture and check cadences run.</param>
    /// <param name="keys">Whether to issue or rotate the consumer's key.</param>
    /// <param name="allowAi">The older switch that opens closed collected sources to <c>auto</c>.</param>
    /// <param name="modelProcessing">The declared mode for the collected sources, or none to keep each.</param>
    /// <param name="cancellationToken">The token that cancels setup.</param>
    /// <param name="siteKey">The one site to set up, as the catalog names an entry, or none for the profile.</param>
    /// <param name="recordCatalog">Whether setup stamps the catalog key and turns the entries on.</param>
    /// <returns>The IDs, the skipped entries and a key secret only when this call issued one.</returns>
    public async Task<Result<MarketplaceSetup>> EnsureAsync(MarketplaceProfile profile, bool enableSchedules = false,
        MarketplaceKeyActionType keys = MarketplaceKeyActionType.None, bool allowAi = false, ModelProcessingModeType? modelProcessing = null,
        CancellationToken cancellationToken = default, string? siteKey = null, bool recordCatalog = true)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (allowAi && modelProcessing is { } other && other != ModelProcessingModeType.Auto)
            return Invalid("allowAi means model processing auto; ask for one or the other.");

        bool opensOnly = allowAi && modelProcessing is null;
        modelProcessing ??= allowAi ? ModelProcessingModeType.Auto : null;

        if (profile.Searches.Count == 0 || profile.Searches.Select(search => search.Key).Distinct(StringComparer.Ordinal).Count() != profile.Searches.Count)
            return Invalid("A marketplace profile needs one or more searches with distinct keys.");
        if (profile.Searches.FirstOrDefault(search => !Uri.TryCreate(search.Url, UriKind.Absolute, out Uri? url)
                || url.Scheme != Uri.UriSchemeHttps || url.IdnHost != search.Site.Host) is { } stray)
            return Invalid($"Search {stray.Key} must be an https URL on {stray.Site.Host}.");

        MarketplaceSearch[] offered = [.. profile.Searches.Where(search => registered.Includes(search.Site))];
        IReadOnlyList<MarketplaceSearch> selected = offered;
        List<string> skipped = [];
        if (siteKey is not null)
        {
            selected = [.. offered.Where(search => search.Site.Key == siteKey)];

            if (selected.Count == 0)
                return Invalid($"The profile {profile.Key} has no registered searches on the site {siteKey}.");
        }
        else if (records is not null && recordCatalog)
        {
            // A whole-profile setup never turns a site the operator deliberately turned off back on.
            var off = await records.OffKeysAsync(cancellationToken);
            var held = offered.Where(search => off.Contains(MarketplacePostSourceCatalog.EntryKey(search.Site.Key))).ToArray();
            foreach (string key in held.Select(search => MarketplacePostSourceCatalog.EntryKey(search.Site.Key)).Distinct(StringComparer.Ordinal))
                skipped.Add(key);
            selected = [.. offered.Except(held)];
        }

        await SetupGate.WaitAsync(cancellationToken);

        try
        {
            var tenants = Value(await registry.ListTenantsAsync(cancellationToken));
            TenantModel tenant = tenants.SingleOrDefault(item => item.Slug == profile.TenantSlug) ?? Value(await registry.RegisterTenantAsync(
                new() { Slug = profile.TenantSlug, Name = profile.TenantName, IsPlatformCredentialsAllowed = false }, cancellationToken));

            var sources = new Dictionary<MarketplaceSite, PostSourceModel>();
            var pipelines = Value(await registry.ListPipelinesAsync(cancellationToken)).ToList();
            var subscriptions = Value(await delivery.ListSubscriptionsAsync(tenant.Id, cancellationToken)).ToList();
            var rows = new List<MarketplaceSearchRegistration>();
            foreach (MarketplaceSearch search in selected)
            {
                if (!sources.TryGetValue(search.Site, out var source))
                    sources[search.Site] = source = await EnsurePostSourceAsync(search.Site, modelProcessing, opensOnly, cancellationToken);
                bool canCapture = !search.Site.IsImportOnly && source.Status == PostSourceStatus.Active
                    && source.Permission is PostSourcePermission.Open or PostSourcePermission.Granted;
                var schedules = Cadence(profile, search.Site, enableSchedules && canCapture);
                PipelineModel? pipeline = pipelines.SingleOrDefault(item => item.PostSourceId == source.Id && item.Scope.Url == search.Url);
                if (pipeline is not null && enableSchedules && canCapture
                    && ScheduleProvisioning.EnabledCadence(pipeline, schedules) is { } cadence)
                {
                    pipeline = Value(await registry.UpdatePipelineAsync(pipeline.Id, new()
                    {
                        Name = pipeline.Name, Scope = pipeline.Scope, Schedules = cadence,
                    }, cancellationToken));
                    pipelines[pipelines.FindIndex(item => item.Id == pipeline.Id)] = pipeline;
                }
                if (pipeline is null)
                {
                    pipeline = Value(await registry.DeclarePipelineAsync(new()
                    {
                        PostSourceId = source.Id, Scope = new() { Url = search.Url }, Name = search.Name,
                        AiModeType = AiModeType.Off, IsPinned = false, Schedules = schedules, Limits = profile.Limits,
                    }, cancellationToken));
                    pipelines.Add(pipeline);
                }

                if (pipeline.AiModeType != AiModeType.Off)
                    return Conflict($"The existing {search.Key} pipeline enables AI. Review it before applying this profile.");

                SubscriptionModel? subscription = subscriptions.FirstOrDefault(item =>
                    item.PipelineId == pipeline.Id && item.FilterKey == MarketplaceListingFilter.FilterKey
                    && item.Schema == PostEnvelopeConstants.Schema && item.Status == SubscriptionStatus.Active
                    && item.Context.TryGetValue("catalog", out string? catalog) && catalog == profile.Catalog);
                if (subscription is null)
                {
                    subscription = Value(await delivery.SubscribeAsync(new()
                    {
                        TenantId = tenant.Id, PipelineId = pipeline.Id,
                        FilterKey = MarketplaceListingFilter.FilterKey, Schema = PostEnvelopeConstants.Schema,
                        Context = new Dictionary<string, string> { ["catalog"] = profile.Catalog, ["search"] = search.Key },
                        BackfillModeType = BackfillModeType.Live,
                    }, cancellationToken));
                    subscriptions.Add(subscription);
                }
                rows.Add(new(search.Key, search.Url, source.Id, pipeline.Id, subscription.Id, search.Site.IsImportOnly,
                    canCapture && pipeline.Status == PipelineStatus.Active));
            }

            if (records is not null && recordCatalog)
                foreach (var entry in sources.GroupBy(pair => pair.Key.Key, StringComparer.Ordinal))
                    await records.RecordSetUpAsync(MarketplacePostSourceCatalog.EntryKey(entry.Key), [.. entry.Select(pair => pair.Value.Id).Distinct()],
                        overrideOff: siteKey is not null, cancellationToken);

            MarketplaceConsumerKey? key = await EnsureKeyAsync(tenant.Id, profile.Consumer, keys, cancellationToken);

            return Result<MarketplaceSetup>.Ok(new(profile.Key, tenant.Id, rows, key) { Skipped = skipped });
        }
        catch (ProvisioningFailure failure) { return Result<MarketplaceSetup>.Fail(failure.Error); }
        finally { SetupGate.Release(); }
    }

    /// <summary>Reads what setup owns for a profile, writing nothing.</summary>
    /// <remarks>Answers <c>NotFound</c> for a tenant setup has not created.</remarks>
    /// <param name="profile">The profile to read.</param>
    /// <param name="cancellationToken">The token that cancels the read.</param>
    /// <returns>The tenant and one row per search.</returns>
    public async Task<Result<MarketplaceStatus>> ReadAsync(MarketplaceProfile profile, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(profile);

        try
        {
            TenantModel? tenant = Value(await registry.ListTenantsAsync(cancellationToken)).SingleOrDefault(item => item.Slug == profile.TenantSlug);

            if (tenant is null)
                return Result<MarketplaceStatus>.Fail(AppErrorFactory.NotFound(
                    $"Tenant {profile.TenantSlug} does not exist yet; run marketplace setup first."));

            var pipelines = Value(await registry.ListPipelinesAsync(cancellationToken));
            var sources = Value(await registry.ListPostSourcesAsync(cancellationToken));
            var subscriptions = Value(await delivery.ListSubscriptionsAsync(tenant.Id, cancellationToken));
            var rows = profile.Searches.Select(search =>
            {
                var source = FindPostSource(sources, search.Site);
                PipelineModel? pipeline = pipelines.FirstOrDefault(item => item.PostSourceId == source?.Id && item.Scope.Url == search.Url);
                Guid? subscription = pipeline is null ? null : subscriptions.FirstOrDefault(item => item.PipelineId == pipeline.Id
                    && item.FilterKey == MarketplaceListingFilter.FilterKey && item.Status == SubscriptionStatus.Active)?.Id;
                return new MarketplaceSearchStatus(search.Key, pipeline, subscription);
            }).ToList();
            int active = Value(await registry.ListApiKeysAsync(tenant.Id, cancellationToken))
                .Count(item => item.Name == profile.Consumer && item.Status == ApiKeyStatus.Active);

            return Result<MarketplaceStatus>.Ok(new(profile.Key, tenant.Id, rows, active));
        }
        catch (ProvisioningFailure failure) { return Result<MarketplaceStatus>.Fail(failure.Error); }
    }

    /// <summary>Creates or reuses the source for a marketplace site, named and grouped for the console.</summary>
    private async Task<PostSourceModel> EnsurePostSourceAsync(MarketplaceSite site, ModelProcessingModeType? modelProcessing,
        bool opensOnly, CancellationToken cancellationToken)
    {
        var sources = Value(await registry.ListPostSourcesAsync(cancellationToken));
        var source = FindPostSource(sources, site);
        var spec = SpecOf(site);

        ModelProcessingModeType? requested = site.IsImportOnly ? null : modelProcessing;

        if (source is null)
        {
            var publishers = Value(await registry.ListPostPublishersAsync(cancellationToken));
            _ = publishers.FirstOrDefault(item => item.Key == site.Key)
                ?? Value(await declarations.DeclarePostPublisherAsync(new()
                {
                    Key = new OrganizationKey(site.Key),
                    Name = site.PostPublisher,
                    Description = site.Description,
                    Logo = PostPublisherLogoResources.Load(site.Key),
                }, cancellationToken));
            source = await DeclareAsync(spec, site, requested ?? ModelProcessingModeType.Off, isPaused: false, cancellationToken);
        }

        if (source.RobotsPolicyType != RobotsPolicyType.Obey || (site.IsImportOnly && source.IsAiAllowed))
            throw new ProvisioningFailure(AppErrorFactory.Conflict(
                $"The existing {site.Name} post source has a different AI or robots posture. Review it before applying this profile."));
        if (site.IsImportOnly != (source.Permission == PostSourcePermission.Restricted))
            throw new ProvisioningFailure(AppErrorFactory.Conflict(site.IsImportOnly
                ? $"The existing {site.Name} post source is not restricted to imports."
                : $"The existing {site.Name} post source is restricted to imports."));

        bool setsMode = requested is { } mode && source.ModelProcessingModeType != mode
            && (!opensOnly || source.ModelProcessingModeType == ModelProcessingModeType.Off);

        return setsMode && source.Key == spec.Key.Value
            ? await DeclareAsync(spec, site, requested!.Value, source.Status == PostSourceStatus.Paused, cancellationToken)
            : source;
    }

    private async Task<PostSourceModel> DeclareAsync(ContentSourceSpec spec, MarketplaceSite site, ModelProcessingModeType mode, bool isPaused,
        CancellationToken cancellationToken) =>
        Value(await declarations.DeclarePostSourceAsync(new()
        {
            Spec = spec,
            Permission = PermissionOf(site),
            ModelProcessingModeType = mode,
            IsPaused = isPaused,
            RobotsPolicyType = RobotsPolicyType.Obey,
        }, cancellationToken));

    /// <summary>Finds the stored source of a marketplace site.</summary>
    /// <param name="sources">The stored sources.</param>
    /// <param name="site">The marketplace site.</param>
    /// <returns>The source, or none when the site has none yet.</returns>
    internal static PostSourceModel? FindPostSource(IEnumerable<PostSourceModel> sources, MarketplaceSite site)
    {
        var all = sources as IReadOnlyCollection<PostSourceModel> ?? [.. sources];
        var spec = SpecOf(site);

        return all.FirstOrDefault(item => item.Key == spec.Key.Value)
            ?? all.SingleOrDefault(item => item.Type == spec.PlatformInstanceType.ToPostSourceType() && item.Url?.IdnHost == site.Host
                && (site.IsImportOnly ? item.Permission == PostSourcePermission.Restricted
                    : item.Permission != PostSourcePermission.Restricted && item.ReadMethod == site.ReadMethod));
    }

    /// <summary>Gets the permission a site's source registers with: restricted if import-only, else open.</summary>
    /// <param name="site">The marketplace site.</param>
    internal static PostSourcePermission PermissionOf(MarketplaceSite site) =>
        site.IsImportOnly ? PostSourcePermission.Restricted : PostSourcePermission.Open;

    /// <summary>Builds a site's source spec: a web source at its root, or <c>/import</c> if import-only.</summary>
    /// <param name="site">The marketplace site.</param>
    internal static ContentSourceSpec SpecOf(MarketplaceSite site) => new()
    {
        Key = new ContentSourceKey($"{site.Key}_{site.SourceKeySuffix}"),
        ContentPublisherKey = new OrganizationKey(site.Key),
        Name = site.Name,
        PlatformInstanceType = PlatformInstanceType.Other,
        Url = new Uri(site.IsImportOnly ? $"https://{site.Host}/import" : $"https://{site.Host}/"),
        ReadMethod = site.ReadMethod,
    };

    /// <summary>Issues or rotates the consumer's <c>events:read</c> key as asked; reports the newest active.</summary>
    private async Task<MarketplaceConsumerKey?> EnsureKeyAsync(Guid tenantId, string consumer, MarketplaceKeyActionType action,
        CancellationToken cancellationToken)
    {
        var active = Value(await registry.ListApiKeysAsync(tenantId, cancellationToken))
            .Where(item => item.Name == consumer && item.Status == ApiKeyStatus.Active)
            .OrderByDescending(item => item.CreatedAtUtc).ToList();
        if (action == MarketplaceKeyActionType.Rotate)
        {
            foreach (ApiKeyModel key in active)
                Value(await registry.RevokeApiKeyAsync(tenantId, key.Id, cancellationToken));
            active.Clear();
        }

        if (action == MarketplaceKeyActionType.None || active.Count > 0)
            return active.FirstOrDefault() is { } newest ? new(newest.Id, newest.Prefix, null) : null;

        IssuedApiKeyModel issued = Value(await registry.IssueApiKeyAsync(tenantId, new()
        {
            Name = consumer, Scopes = [ScfdScopeConstants.EventsRead],
        }, cancellationToken));

        return new(issued.Key.Id, issued.Key.Prefix, issued.Secret);
    }

    /// <summary>The profile's capture and check cadence, switched on only when asked.</summary>
    private static List<ScheduleDeclaration> Cadence(MarketplaceProfile profile, MarketplaceSite site, bool isEnabled)
    {
        if (site.IsImportOnly)
            return [];

        var schedules = new List<ScheduleDeclaration>
        {
            new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = profile.CaptureEvery, TimeZone = profile.TimeZone, IsEnabled = isEnabled },
        };
        if (site.CheckPolicy != "none")
            schedules.Add(new() { Type = WorkType.Check, ModeType = ScheduleModeType.Interval, Every = profile.CheckEvery, TimeZone = profile.TimeZone, IsEnabled = isEnabled });

        return schedules;
    }

    private static T Value<T>(Result<T> result) where T : notnull => result switch
    {
        Result<T>.Success success => success.Value,
        Result<T>.Failure failure => throw new ProvisioningFailure(failure.Error),
        _ => throw new InvalidOperationException("Unexpected registry result."),
    };

    private static Result<MarketplaceSetup> Invalid(string message) => Result<MarketplaceSetup>.Fail(AppErrorFactory.Validation(message));
    private static Result<MarketplaceSetup> Conflict(string message) => Result<MarketplaceSetup>.Fail(AppErrorFactory.Conflict(message));

    private sealed class ProvisioningFailure(AppError error) : Exception(error.Message)
    {
        internal AppError Error { get; } = error;
    }
}
