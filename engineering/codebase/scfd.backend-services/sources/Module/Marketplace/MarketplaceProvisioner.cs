using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.PostPublishers;
using WoW.Two.Sdk.Beta.Be.SocialMedia.PostSources.Enums;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

/// <summary>Applies a marketplace profile: the consumer's tenant, sources by marketplace and intake mode,
/// one pipeline and one listing subscription per saved search, and the consumer's key. Existing rows and operator settings
/// are kept.</summary>
public sealed class MarketplaceProvisioner
{
    private static readonly SemaphoreSlim SetupGate = new(1, 1);

    private readonly IRegistrationBroker registry;
    private readonly IPostSourceDeclarations declarations;
    private readonly IDeliveryBroker delivery;
    private readonly IPostSourceCatalogRecords? records;
    private readonly MarketplaceRegisteredSites registered;

    /// <summary>Composes setup over the registry, the host's publisher declarations, delivery and the instance's catalog
    /// records. Internal: publishers are declared inside the host only, so DI builds the provisioner.</summary>
    /// <param name="registry">The registry setup writes to.</param>
    /// <param name="declarations">The host's publisher and source declarations.</param>
    /// <param name="delivery">The delivery broker subscriptions are made in.</param>
    /// <param name="records">The instance's catalog records, or none.</param>
    /// <param name="registered">The sites setup provisions, or none for the instance's (<see cref="MarketplaceRegisteredSites.Current"/>).</param>
    internal MarketplaceProvisioner(IRegistrationBroker registry, IPostSourceDeclarations declarations, IDeliveryBroker delivery,
        IPostSourceCatalogRecords? records = null, MarketplaceRegisteredSites? registered = null)
    {
        this.registry = registry;
        this.declarations = declarations;
        this.delivery = delivery;
        this.records = records;
        this.registered = registered ?? MarketplaceRegisteredSites.Current;
    }

    /// <summary>Creates what the profile names and is missing, for the registered sites only (<see cref="MarketplaceRegisteredSites"/>):
    /// a search on a site outside the set is left alone. Schedules start disabled unless requested; a request also
    /// switches on the profile's cadences of pipelines that already exist, keeping an operator-tuned interval.</summary>
    /// <remarks>Repeat calls reuse identities and issue no key unless <paramref name="keys"/> asks. Call setup through one
    /// operator host at a time; the registry rejects conflicting creates. Collected sources start closed to models
    /// (<see cref="ModelProcessingModeType.Off"/>); <paramref name="modelProcessing"/> sets the mode of every collected source, new or
    /// existing, as <c>ocharo setup --model-processing</c> does, and without it an existing source keeps the mode it has.
    /// <paramref name="allowAi"/> alone is the older switch: it opens a closed collected source to
    /// <see cref="ModelProcessingModeType.Auto"/> and never changes a <c>manual</c> or <c>auto</c> one. Import-only sources keep their
    /// submitter-consent posture and their mode.</remarks>
    /// <param name="profile">The profile to apply.</param>
    /// <param name="enableSchedules">Whether the capture and check cadences run.</param>
    /// <param name="keys">Whether to issue or rotate the consumer's key.</param>
    /// <param name="allowAi">The older switch that opens closed collected sources to <see cref="ModelProcessingModeType.Auto"/>; with
    /// <paramref name="modelProcessing"/> it is refused unless that is <see cref="ModelProcessingModeType.Auto"/>.</param>
    /// <param name="modelProcessing">The model-processing mode to set on the profile's collected sources, or none to keep each as it is.</param>
    /// <param name="cancellationToken">The token that cancels setup.</param>
    /// <param name="siteKey">The one site to set up, as the catalog names an entry: only that site's searches, wherever the profile lists
    /// them, and its entry turns on even when it was off; none sets up the whole profile.</param>
    /// <param name="recordCatalog">Whether setup stamps the instance's catalog key on the sources it sets up and turns their entries on
    /// (<c>setup</c>); false leaves both to the caller, as the catalog's own set-up does. Without the instance's catalog records
    /// (<see cref="IPostSourceCatalogRecords"/>) setup neither stamps nor skips.</param>
    /// <returns>The IDs, the entries a whole-profile setup skipped because the instance turned them off
    /// (<see cref="MarketplaceSetup.Skipped"/>), and a key secret only when this call issued one.</returns>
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
    /// <remarks>A tenant setup has not created answers <c>NotFound</c>; a search without a pipeline reads as a
    /// row with no pipeline.</remarks>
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

    /// <summary>Creates or reuses the source for a marketplace site, named and grouped for the console; an
    /// operator's name or publisher is kept, and a collected source takes the requested model-processing mode.</summary>
    private async Task<PostSourceModel> EnsurePostSourceAsync(MarketplaceSite site, ModelProcessingModeType? modelProcessing,
        bool opensOnly, CancellationToken cancellationToken)
    {
        var sources = Value(await registry.ListPostSourcesAsync(cancellationToken));
        var source = FindPostSource(sources, site);

        ModelProcessingModeType? requested = site.IsImportOnly ? null : modelProcessing;

        if (source is null)
        {
            var publishers = Value(await registry.ListPostPublishersAsync(cancellationToken));
            var publisher = publishers.FirstOrDefault(item => item.Key == site.Key)
                ?? Value(await declarations.DeclarePostPublisherAsync(new()
                {
                    Key = site.Key,
                    Name = site.PostPublisher,
                    Description = site.Description,
                    Logo = PostPublisherLogoResources.Load(site.Key),
                }, cancellationToken));
            source = Value(await declarations.DeclarePostSourceAsync(new()
            {
                Spec = SpecOf(site),
                Permission = PermissionOf(site),
                ModelProcessingModeType = requested ?? ModelProcessingModeType.Off,
                RobotsPolicyType = RobotsPolicyType.Obey,
            }, cancellationToken));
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

        if (source.Name is not null && !setsMode)
            return source;

        return Value(await registry.UpdatePostSourceAsync(source.Id, new()
        {
            Name = source.Name is null ? site.Name : null,
            ModelProcessingModeType = setsMode ? requested : null,
        }, cancellationToken));
    }

    /// <summary>Finds the stored source of a site: the one with the site's source key, else the web source at the site's host that is
    /// read the same way and is import-only exactly when the site is.</summary>
    /// <param name="sources">The stored sources.</param>
    /// <param name="site">The marketplace site.</param>
    /// <returns>The source, or none when the site has none yet.</returns>
    internal static PostSourceModel? FindPostSource(IEnumerable<PostSourceModel> sources, MarketplaceSite site)
    {
        var all = sources as IReadOnlyCollection<PostSourceModel> ?? [.. sources];
        var spec = SpecOf(site);

        return all.FirstOrDefault(item => item.Key == spec.Key)
            ?? all.SingleOrDefault(item => item.Type == spec.Type && item.Url?.IdnHost == site.Host
                && (site.IsImportOnly ? item.Permission == PostSourcePermission.Restricted
                    : item.Permission != PostSourcePermission.Restricted && item.ReadMethod == site.ReadMethod));
    }

    /// <summary>Gets the permission a site's source registers with: restricted for an import-only site, else open.</summary>
    /// <param name="site">The marketplace site.</param>
    internal static PostSourcePermission PermissionOf(MarketplaceSite site) =>
        site.IsImportOnly ? PostSourcePermission.Restricted : PostSourcePermission.Open;

    /// <summary>Builds the declaration specification of a site's source: a web source at the site's root, read by the
    /// site's read method; an import-only site's source sits at <c>/import</c>, so it does not share an address with the collection
    /// source of the same host.</summary>
    /// <param name="site">The marketplace site.</param>
    internal static PostSourceSpec SpecOf(MarketplaceSite site) => new()
    {
        Key = $"{site.Key}_{site.SourceKeySuffix}",
        PostPublisherKey = site.Key,
        Name = site.Name,
        Type = PostSourceType.Web,
        Url = new Uri(site.IsImportOnly ? $"https://{site.Host}/import" : $"https://{site.Host}/"),
        ReadMethod = site.ReadMethod,
    };

    /// <summary>Issues or rotates the consumer's <c>events:read</c> key as asked, and reports the newest active one.</summary>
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
