using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Tenants;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

/// <summary>Applies a marketplace profile: its tenant, subscriptions and key, and the pipelines no plan declares.</summary>
/// <remarks>Described in <c>engineering/codebase/scfd.backend-services/sources/Module/module.md</c>.</remarks>
public sealed class MarketplaceProvisioner
{
    private static readonly SemaphoreSlim SetupGate = new(1, 1);

    private readonly IRegistrationBroker _registry;
    private readonly EligibleContentSources _eligible;
    private readonly IContentSourceModeService _modes;
    private readonly IPipelineScheduleService _schedules;
    private readonly IDeliveryBroker _delivery;
    private readonly IEnumerable<PipelinePlanDeclaration> _plans;
    private readonly IContentSourceCatalogRecords? _records;
    private readonly MarketplaceRegisteredSites _registered;

    /// <summary>Composes setup over the registry, the host's accepted sources, delivery and the catalog records.</summary>
    /// <param name="registry">The registry setup writes to.</param>
    /// <param name="eligible">The sources this host's sync accepted.</param>
    /// <param name="modes">The operator's change of a source's model processing mode.</param>
    /// <param name="schedules">The switch of a stored pipeline's schedules.</param>
    /// <param name="delivery">The delivery broker subscriptions are made in.</param>
    /// <param name="plans">The host's pipeline plans, which say what a planned pipeline still collects.</param>
    /// <param name="records">The instance's catalog records, or none.</param>
    /// <param name="registered">The sites to provision, or none for the instance's set.</param>
    internal MarketplaceProvisioner(
        IRegistrationBroker registry,
        EligibleContentSources eligible,
        IContentSourceModeService modes,
        IPipelineScheduleService schedules,
        IDeliveryBroker delivery,
        IEnumerable<PipelinePlanDeclaration> plans,
        IContentSourceCatalogRecords? records = null,
        MarketplaceRegisteredSites? registered = null)
    {
        _registry = registry;
        _eligible = eligible;
        _modes = modes;
        _schedules = schedules;
        _delivery = delivery;
        _plans = plans;
        _records = records;
        _registered = registered ?? MarketplaceRegisteredSites.Current;
    }

    /// <summary>Creates what the profile names and is missing, for the registered sites only.</summary>
    /// <remarks>Finds each site's source by key among the accepted ones; repeat calls reuse identities.</remarks>
    /// <param name="profile">The profile to apply.</param>
    /// <param name="enableSchedules">Whether the capture and check cadences run.</param>
    /// <param name="keys">Whether to issue or rotate the consumer's key.</param>
    /// <param name="allowAi">The older switch that opens closed collected sources to <c>auto</c>.</param>
    /// <param name="modelProcessing">The declared mode for the collected sources, or none to keep each.</param>
    /// <param name="cancellationToken">The token that cancels setup.</param>
    /// <param name="siteKey">The one site to set up, as the catalog names an entry, or none for the profile.</param>
    /// <param name="recordCatalog">Whether setup stamps the catalog key and turns the entries on.</param>
    /// <returns>The IDs, the skipped entries and a key secret only when this call issued one.</returns>
    public async Task<Result<MarketplaceSetup>> EnsureAsync(
        MarketplaceProfile profile,
        bool enableSchedules = false,
        MarketplaceKeyActionType keys = MarketplaceKeyActionType.None,
        bool allowAi = false,
        ModelProcessingModeType? modelProcessing = null,
        CancellationToken cancellationToken = default,
        string? siteKey = null,
        bool recordCatalog = true)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (allowAi && modelProcessing is { } other && other != ModelProcessingModeType.Auto)
            return Result<MarketplaceSetup>.Fail(MarketplaceErrorTexts.AiModeConflict.ToError(AppErrorType.Validation));

        bool opensOnly = allowAi && modelProcessing is null;
        modelProcessing ??= allowAi ? ModelProcessingModeType.Auto : null;

        if (profile.Searches.Count == 0 || profile.Searches.Select(search => search.Key).Distinct(StringComparer.Ordinal).Count() != profile.Searches.Count)
            return Result<MarketplaceSetup>.Fail(MarketplaceErrorTexts.SearchesNotDistinct.ToError(AppErrorType.Validation));
        if (profile.Searches.FirstOrDefault(search => !Uri.TryCreate(search.Url, UriKind.Absolute, out Uri? url)
                || url.Scheme != Uri.UriSchemeHttps || url.IdnHost != search.Site.Host) is { } stray)
            return Result<MarketplaceSetup>.Fail(MarketplaceErrorTexts.SearchUrlOffSite.ToError(AppErrorType.Validation,
                [("search", stray.Key), ("host", stray.Site.Host)]));

        MarketplaceSearch[] offered = [.. profile.Searches.Where(search => _registered.Includes(search.Site))];
        IReadOnlyList<MarketplaceSearch> selected = offered;
        List<string> skipped = [];
        if (siteKey is not null)
        {
            selected = [.. offered.Where(search => search.Site.Key == siteKey)];

            if (selected.Count == 0)
                return Result<MarketplaceSetup>.Fail(MarketplaceErrorTexts.SiteWithoutSearches.ToError(AppErrorType.Validation,
                    [("profile", profile.Key), ("site", siteKey)]));
        }
        else if (_records is not null && recordCatalog)
        {
            // A whole-profile setup never turns a site the operator deliberately turned off back on.
            var off = await _records.OffKeysAsync(cancellationToken);
            var held = offered.Where(search => off.Contains(MarketplaceContentSourceCatalog.EntryKey(search.Site.Key))).ToArray();
            foreach (string key in held.Select(search => MarketplaceContentSourceCatalog.EntryKey(search.Site.Key)).Distinct(StringComparer.Ordinal))
                skipped.Add(key);
            selected = [.. offered.Except(held)];
        }

        await SetupGate.WaitAsync(cancellationToken);

        try
        {
            // A source this host did not accept stops setup before it writes anything.
            var stored = Value(await _registry.GetAllContentSourcesAsync(cancellationToken));
            var pipelines = Value(await _registry.GetAllPipelinesAsync(cancellationToken)).ToList();
            foreach (MarketplaceSite site in selected.Select(search => search.Site).Distinct())
            {
                var accepted = Value(AcceptedContentSources.Find(stored, SpecOf(site).Key, _eligible));
                foreach (MarketplaceSearch search in selected.Where(search => search.Site == site))
                    if (search.TargetKey is { } target && SetupLookup.Pipeline(pipelines, accepted.Id, target, search.Url) is null)
                        return Result<MarketplaceSetup>.Fail(SetupLookup.NotPlanned(accepted.Key, target));
            }

            var tenants = Value(await _registry.GetAllTenantsAsync(cancellationToken));
            TenantModel tenant = tenants.SingleOrDefault(item => item.Slug == profile.TenantSlug) ?? Value(await _registry.RegisterTenantAsync(
                new() { Slug = profile.TenantSlug, Name = profile.TenantName, IsPlatformCredentialsAllowed = false }, cancellationToken));

            var sources = new Dictionary<MarketplaceSite, ContentSourceModel>();
            var subscriptions = Value(await _delivery.GetAllSubscriptionsAsync(tenant.Id, cancellationToken)).ToList();
            var rows = new List<MarketplaceSearchRegistration>();
            foreach (MarketplaceSearch search in selected)
            {
                if (!sources.TryGetValue(search.Site, out var source))
                    sources[search.Site] = source = await EnsureContentSourceAsync(search.Site, modelProcessing, opensOnly, cancellationToken);
                bool canCapture = !search.Site.IsImportOnly && source.Status == ContentSourceStatus.Active;
                PipelineModel? pipeline = SetupLookup.Pipeline(pipelines, source.Id, search.TargetKey, search.Url);
                // The startup sync wrote a planned pipeline with its values; setup only turns its schedules on.
                var cadence = pipeline?.TargetKey is not null ? ScheduleProvisioning.Planned(pipeline, source.Key, _plans)
                    : Cadence(profile, search.Site, enableSchedules && canCapture);
                if (pipeline is not null && enableSchedules && canCapture)
                {
                    // An operator or a newer plan may have written the pipeline since setup read it, so it is read again.
                    Require(await _schedules.TurnOnAsync(pipeline.Id, cadence, cancellationToken));
                    pipeline = Value(await _registry.GetPipelineAsync(pipeline.Id, cancellationToken));
                    pipelines[pipelines.FindIndex(item => item.Id == pipeline.Id)] = pipeline;
                }
                if (pipeline is null)
                {
                    pipeline = Value(await _registry.DeclarePipelineAsync(new()
                    {
                        ContentSourceId = source.Id, Scope = new() { Url = search.Url }, Name = search.Name,
                        AiModeType = AiModeType.Off, IsPinned = false, Schedules = cadence, Limits = profile.Limits,
                    }, cancellationToken));
                    pipelines.Add(pipeline);
                }

                if (pipeline.AiModeType != AiModeType.Off)
                    return Result<MarketplaceSetup>.Fail(MarketplaceErrorTexts.PipelineEnablesAi.ToError(AppErrorType.Conflict,
                        [("search", search.Key)]));

                SubscriptionModel? subscription = SetupLookup.Subscription(subscriptions, item => IsOwn(item, pipeline.Id, profile));
                if (subscription is null)
                {
                    subscription = Value(await _delivery.SubscribeAsync(new()
                    {
                        TenantId = tenant.Id, PipelineId = pipeline.Id,
                        FilterKey = MarketplaceListingFilter.FilterKey, Schema = PostEnvelopeConstants.Schema,
                        Context = new Dictionary<string, string> { ["catalog"] = profile.Catalog, ["search"] = search.Key },
                        BackfillModeType = BackfillModeType.Live,
                    }, cancellationToken));
                    subscriptions.Add(subscription);
                }
                rows.Add(new(search.Key, search.Url, source.Id, pipeline.Id, subscription.Id, search.Site.IsImportOnly,
                    canCapture && pipeline.Status == PipelineStatus.Active)
                {
                    SubscriptionStatus = subscription.Status,
                    SchedulesLeftOff = enableSchedules && canCapture ? ScheduleProvisioning.LeftOff(pipeline, cadence) : [],
                });
            }

            if (_records is not null && recordCatalog)
                foreach (var entry in sources.GroupBy(pair => pair.Key.Key, StringComparer.Ordinal))
                    await _records.RecordSetUpAsync(MarketplaceContentSourceCatalog.EntryKey(entry.Key), [.. entry.Select(pair => pair.Value.Id).Distinct()],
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
            TenantModel? tenant = Value(await _registry.GetAllTenantsAsync(cancellationToken)).SingleOrDefault(item => item.Slug == profile.TenantSlug);

            if (tenant is null)
                return Result<MarketplaceStatus>.Fail(MarketplaceErrorTexts.TenantMissing.ToError(AppErrorType.NotFound,
                    [("slug", profile.TenantSlug)]));

            var pipelines = Value(await _registry.GetAllPipelinesAsync(cancellationToken));
            var sources = Value(await _registry.GetAllContentSourcesAsync(cancellationToken));
            var subscriptions = Value(await _delivery.GetAllSubscriptionsAsync(tenant.Id, cancellationToken));
            var rows = profile.Searches.Select(search =>
            {
                var source = FindContentSource(sources, search.Site);
                PipelineModel? pipeline = SetupLookup.Pipeline(pipelines, source?.Id, search.TargetKey, search.Url);
                var subscription = pipeline is null ? null : SetupLookup.Subscription(subscriptions, item => IsOwn(item, pipeline.Id, profile));
                return new MarketplaceSearchStatus(search.Key, pipeline, subscription?.Id, subscription?.Status);
            }).ToList();
            int active = Value(await _registry.GetAllApiKeysAsync(tenant.Id, cancellationToken))
                .Count(item => item.Name == profile.Consumer && item.Status == ApiKeyStatus.Active);

            return Result<MarketplaceStatus>.Ok(new(profile.Key, tenant.Id, rows, active));
        }
        catch (ProvisioningFailure failure) { return Result<MarketplaceStatus>.Fail(failure.Error); }
    }

    /// <summary>Checks whether setup made a subscription for a pipeline of the profile, whatever its status is now.</summary>
    private static bool IsOwn(
        SubscriptionModel subscription,
        Guid pipelineId,
        MarketplaceProfile profile) =>
        subscription.PipelineId == pipelineId && subscription.FilterKey == MarketplaceListingFilter.FilterKey
        && subscription.Schema == PostEnvelopeConstants.Schema
        && subscription.Context.TryGetValue("catalog", out string? catalog) && catalog == profile.Catalog;

    /// <summary>Finds the accepted source of a marketplace site and applies the requested model processing mode.</summary>
    private async Task<ContentSourceModel> EnsureContentSourceAsync(
        MarketplaceSite site,
        ModelProcessingModeType? modelProcessing,
        bool opensOnly,
        CancellationToken cancellationToken)
    {
        var source = Value(AcceptedContentSources.Find(Value(await _registry.GetAllContentSourcesAsync(cancellationToken)), SpecOf(site).Key, _eligible));

        ModelProcessingModeType? requested = site.IsImportOnly ? null : modelProcessing;

        if (source.RobotsPolicyType != RobotsPolicyType.Obey || (site.IsImportOnly && source.IsAiAllowed))
            throw new ProvisioningFailure(MarketplaceErrorTexts.SourcePostureDiffers.ToError(AppErrorType.Conflict, [("site", site.Name)]));
        if (site.IsImportOnly != IsImport(source))
            throw new ProvisioningFailure((site.IsImportOnly ? MarketplaceErrorTexts.SourceNotImport : MarketplaceErrorTexts.SourceIsImport)
                .ToError(AppErrorType.Conflict, [("site", site.Name)]));

        bool setsMode = requested is { } mode && source.ModelProcessingModeType != mode
            && (!opensOnly || source.ModelProcessingModeType == ModelProcessingModeType.Off);

        if (!setsMode)
            return source;

        Require(await _modes.UpdateModelProcessingModeAsync(source.Id, requested!.Value, cancellationToken));

        return Value(await _registry.GetContentSourceAsync(source.Id, cancellationToken));
    }

    /// <summary>Finds the stored source of a marketplace site by key, else by address, for status and catalog reads.</summary>
    /// <remarks>Setup does not use it: it takes a source by key among the accepted ones, never by address.</remarks>
    /// <param name="sources">The stored sources.</param>
    /// <param name="site">The marketplace site.</param>
    /// <returns>The source, or none when the site has none yet.</returns>
    internal static ContentSourceModel? FindContentSource(IEnumerable<ContentSourceModel> sources, MarketplaceSite site)
    {
        var all = sources as IReadOnlyCollection<ContentSourceModel> ?? [.. sources];
        var spec = SpecOf(site);

        return all.FirstOrDefault(item => item.Key == spec.Key.Value)
            ?? all.SingleOrDefault(item => item.PlatformInstanceType == spec.PlatformInstanceType && item.Url?.IdnHost == site.Host
                && (site.IsImportOnly ? IsImport(item) : !IsImport(item) && item.ReadMethod == site.ReadMethod));
    }

    /// <summary>Checks whether a source is an import-only site's source, which sits at <c>/import</c>.</summary>
    /// <param name="source">The stored source.</param>
    internal static bool IsImport(ContentSourceModel source) => source.Url is not null && ContentSourceImportConstants.IsImport(source);

    /// <summary>Builds a site's source spec: a web source at its root, or <c>/import</c> if import-only.</summary>
    /// <param name="site">The marketplace site.</param>
    internal static ContentSourceSpec SpecOf(MarketplaceSite site) => new()
    {
        Key = new ContentSourceKey($"{site.Key}_{site.SourceKeySuffix}"),
        ContentPublisherKey = new OrganizationKey(site.Key),
        Name = site.Name,
        PlatformInstanceType = PlatformInstanceType.Other,
        Url = new Uri(site.IsImportOnly ? $"https://{site.Host}{ContentSourceImportConstants.Path}" : $"https://{site.Host}/"),
        ReadMethod = site.ReadMethod,
    };

    /// <summary>Issues or rotates the consumer's <c>events:read</c> key as asked; reports the newest active.</summary>
    private async Task<MarketplaceConsumerKey?> EnsureKeyAsync(
        Guid tenantId,
        string consumer,
        MarketplaceKeyActionType action,
        CancellationToken cancellationToken)
    {
        var active = Value(await _registry.GetAllApiKeysAsync(tenantId, cancellationToken))
            .Where(item => item.Name == consumer && item.Status == ApiKeyStatus.Active)
            .OrderByDescending(item => item.CreatedAtUtc).ToList();
        if (action == MarketplaceKeyActionType.Rotate)
        {
            foreach (ApiKeyModel key in active)
                Value(await _registry.RevokeApiKeyAsync(tenantId, key.Id, cancellationToken));
            active.Clear();
        }

        if (action == MarketplaceKeyActionType.None || active.Count > 0)
            return active.FirstOrDefault() is { } newest ? new(newest.Id, newest.Prefix, null) : null;

        IssuedApiKeyModel issued = Value(await _registry.IssueApiKeyAsync(tenantId, new()
        {
            Name = consumer, Scopes = [ScfdScopeConstants.EventsRead],
        }, cancellationToken));

        return new(issued.Key.Id, issued.Key.Prefix, issued.Secret);
    }

    /// <summary>Builds the capture and check cadence of a site without a plan, switched on only when asked.</summary>
    private static List<ScheduleDeclaration> Cadence(
        MarketplaceProfile profile,
        MarketplaceSite site,
        bool isEnabled)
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

    private static void Require(Result result)
    {
        if (result is Result.Failure failure)
            throw new ProvisioningFailure(failure.Error);
    }

    private static T Value<T>(Result<T> result) where T : notnull => result switch
    {
        Result<T>.Success success => success.Value,
        Result<T>.Failure failure => throw new ProvisioningFailure(failure.Error),
        _ => throw new InvalidOperationException("Unexpected registry result."),
    };

    private sealed class ProvisioningFailure(AppError error) : Exception(error.Message)
    {
        internal AppError Error { get; } = error;
    }
}
