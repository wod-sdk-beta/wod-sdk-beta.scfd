using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Eca.SocialMedia.Telegram.Constants;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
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
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha.Declarations;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Ocharo.Models;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

/// <summary>Explicitly registers reviewed channels; existing operator settings are preserved.</summary>
/// <remarks>Described in <c>engineering/codebase/scfd.backend-services/sources/Module/module.md</c>.</remarks>
public sealed class OcharoContentSourceProvisioner
{
    private static readonly SemaphoreSlim SetupGate = new(1, 1);

    private readonly IRegistrationBroker _registry;
    private readonly EligibleContentSources _eligible;
    private readonly IContentSourceModeService _modes;
    private readonly IPipelineScheduleService _schedules;
    private readonly IDeliveryBroker _delivery;
    private readonly IEnumerable<PipelinePlanDeclaration> _plans;
    private readonly IValidator<OcharoSetupRequest> _setupValidator;
    private readonly IContentSourceCatalogRecords? _records;
    private readonly OcharoRegisteredSources _registered;

    /// <summary>Composes setup over the registry, the host's accepted sources, delivery and the catalog records.</summary>
    /// <param name="registry">The registry setup writes to.</param>
    /// <param name="eligible">The sources this host's sync accepted.</param>
    /// <param name="modes">The operator's change of a source's model processing mode.</param>
    /// <param name="schedules">The switch of a stored pipeline's schedules.</param>
    /// <param name="delivery">The delivery broker subscriptions are made in.</param>
    /// <param name="plans">The host's pipeline plans, which say what a planned pipeline still collects.</param>
    /// <param name="setupValidator">The rules of what setup is asked for.</param>
    /// <param name="records">The instance's catalog records, or none.</param>
    /// <param name="registered">The sources to provision, or none for the instance's set.</param>
    internal OcharoContentSourceProvisioner(
        IRegistrationBroker registry,
        EligibleContentSources eligible,
        IContentSourceModeService modes,
        IPipelineScheduleService schedules,
        IDeliveryBroker delivery,
        IEnumerable<PipelinePlanDeclaration> plans,
        IValidator<OcharoSetupRequest> setupValidator,
        IContentSourceCatalogRecords? records = null,
        OcharoRegisteredSources? registered = null)
    {
        _registry = registry;
        _eligible = eligible;
        _modes = modes;
        _schedules = schedules;
        _delivery = delivery;
        _plans = plans;
        _setupValidator = setupValidator;
        _records = records;
        _registered = registered ?? OcharoRegisteredSources.Current;
    }

    /// <summary>Holds the slug of the tenant that owns Ocharo's sources by default.</summary>
    public const string DefaultTenantSlug = "ocharo";

    /// <summary>Creates missing subscriptions, and missing pipelines of unplanned sources, with cadences off.</summary>
    /// <remarks>Finds each channel's source by key among the accepted ones; run it from one operator host.</remarks>
    public async Task<Result<OcharoSetup>> EnsureAsync(
        bool enableSchedules = false,
        CancellationToken cancellationToken = default,
        bool includeInstagram = false,
        IReadOnlyList<string>? contentPublisherIds = null,
        string tenantSlug = DefaultTenantSlug,
        ModelProcessingModeType? modelProcessing = null,
        bool selector = false,
        bool selectorReset = false,
        bool recordCatalog = true,
        bool? instagramHourly = null)
    {
        var asked = new OcharoSetupRequest
        {
            ContentPublisherIds = contentPublisherIds, ShouldSetSelector = selector, ShouldResetSelector = selectorReset,
        };
        if (_setupValidator.Check(asked) is { } invalid)
            return Result<OcharoSetup>.Fail(invalid);
        if (instagramHourly.HasValue && (contentPublisherIds is null || enableSchedules))
            return Result<OcharoSetup>.Fail(OcharoErrorTexts.InstagramCadenceConflict.ToError(AppErrorType.Validation));

        OcharoContentSourceRegistry catalog = OcharoContentSourceRegistry.Current;
        var selection = contentPublisherIds?.ToHashSet(StringComparer.Ordinal);

        var routes = catalog.RegisteredRoutes(includeInstagram || instagramHourly.HasValue, selection, _registered)
            .Where(route => instagramHourly is null || route.Profile.PlatformInstanceType == PlatformInstanceType.Instagram).ToArray();
        List<string> skipped = [];
        if (selection is null && _records is not null && recordCatalog)
        {
            // A setup that names no publisher never turns an entry the operator deliberately turned off back on.
            var off = await _records.OffKeysAsync(cancellationToken);
            var held = routes.Where(route => off.Contains(OcharoContentSourceCatalog.EntryKey(route.ContentPublisher.Id))).ToArray();
            foreach (var key in held.Select(route => OcharoContentSourceCatalog.EntryKey(route.ContentPublisher.Id)).Distinct(StringComparer.Ordinal))
                skipped.Add(key);
            routes = [.. routes.Except(held)];
        }
        if (selection is not null)
        {
            var unavailable = selection.Except(routes.Select(route => route.ContentPublisher.Id)).Order(StringComparer.Ordinal).ToArray();

            if (unavailable.Length > 0)
                return Result<OcharoSetup>.Fail(OcharoErrorTexts.PublisherWithoutCollector.ToFieldError(
                    nameof(asked.ContentPublisherIds), [("publishers", string.Join(", ", unavailable))]));
        }

        await SetupGate.WaitAsync(cancellationToken);

        try
        {
            // A source this host did not accept stops setup before it writes anything.
            var stored = Value(await _registry.GetAllContentSourcesAsync(cancellationToken));
            var pipelines = Value(await _registry.GetAllPipelinesAsync(cancellationToken)).ToList();
            foreach (var route in routes.Where(route => SpecOf(route) is not null))
            {
                var accepted = Value(AcceptedContentSources.Find(stored, SpecOf(route)!.Key, _eligible));
                if (route.Channel.TargetKey is { } target && SetupLookup.Pipeline(pipelines, accepted.Id, target, route.Channel.PipelineUrl) is null)
                    return Result<OcharoSetup>.Fail(SetupLookup.NotPlanned(accepted.Key, target));
            }

            var tenants = Value(await _registry.GetAllTenantsAsync(cancellationToken));
            TenantModel tenant = tenants.SingleOrDefault(item => item.Slug == tenantSlug) ?? Value(await _registry.RegisterTenantAsync(
                new()
                {
                    Slug = tenantSlug, Name = tenantSlug == DefaultTenantSlug ? "Ocharo events" : "Ocharo events · " + tenantSlug,
                    IsPlatformCredentialsAllowed = false,
                }, cancellationToken));

            var sources = Value(await _registry.GetAllContentSourcesAsync(cancellationToken)).ToList();
            var subscriptions = Value(await _delivery.GetAllSubscriptionsAsync(tenant.Id, cancellationToken)).ToList();
            var rows = new List<OcharoContentSourceRegistration>();
            foreach (var (publisher, channel, profile) in routes)
            {
                string seed = channel.PipelineUrl;
                var uri = new Uri(seed);
                bool instagram = profile.PlatformInstanceType == PlatformInstanceType.Instagram;
                bool telegram = profile.PlatformInstanceType == PlatformInstanceType.Telegram;

                if (!OcharoContentSourceRegistry.TryReadUrl(profile, seed, out Uri address))
                    return Result<OcharoSetup>.Fail(instagram ? OcharoErrorTexts.InstagramSeedInvalid.ToError(AppErrorType.Validation)
                        : OcharoErrorTexts.TelegramSeedInvalid.ToError(AppErrorType.Validation, [("url", $"https://{TelegramConstants.Host}/s/{{username}}")]));

                var spec = SpecOf(publisher, channel, profile, address);
                ContentSourceModel source = Value(AcceptedContentSources.Find(sources, spec.Key, _eligible));

                if (source.RobotsPolicyType != RobotsPolicyType.Obey)
                    return Result<OcharoSetup>.Fail(OcharoErrorTexts.SourcePostureDiffers.ToError(AppErrorType.Conflict));

                if (modelProcessing is { } mode && source.ModelProcessingModeType != mode)
                {
                    Require(await _modes.UpdateModelProcessingModeAsync(source.Id, mode, cancellationToken));
                    int modeIndex = sources.IndexOf(source);
                    source = Value(await _registry.GetContentSourceAsync(source.Id, cancellationToken));
                    sources[modeIndex] = source;
                }

                PipelineModel? pipeline = SetupLookup.Pipeline(pipelines, source.Id, channel.TargetKey, seed);
                // The startup sync wrote a planned pipeline with its values; setup only turns its schedules on.
                var cadence = pipeline?.TargetKey is not null ? ScheduleProvisioning.Planned(pipeline, source.Key, _plans) :
                [
                    instagramHourly is { } hourly ? InstagramCapture(publisher, channel, hourly) : profile.Cadence.Declare(enableSchedules && !instagram),
                ];
                if (pipeline?.TargetKey is null && profile.CheckPolicy == "web-direct")
                    cadence.Add(new() { Type = WorkType.Check, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(24), TimeZone = "Asia/Tashkent", IsEnabled = enableSchedules });
                if (pipeline is not null && instagramHourly is { } instagramEnabled)
                {
                    // This asks for a cadence and a limit, not a switch alone, so it writes over the pipeline as it is now.
                    pipeline = Value(await _registry.GetPipelineAsync(pipeline.Id, cancellationToken));
                    pipeline = Value(await _registry.UpdatePipelineAsync(pipeline.Id, new()
                    {
                        Name = pipeline.Name, Scope = pipeline.Scope,
                        Schedules = InstagramSchedules(pipeline, cadence[0]),
                        Limits = instagramEnabled ? new() { MaxItems = Math.Min(pipeline.Limits.MaxItems ?? 50, 50) } : null,
                    }, cancellationToken));
                    pipelines[pipelines.FindIndex(item => item.Id == pipeline.Id)] = pipeline;
                }
                else if (pipeline is not null && enableSchedules)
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
                        ContentSourceId = source.Id, Scope = new() { Url = seed },
                        Name = profile.Name + (instagram ? " · @" + uri.AbsolutePath.Trim('/')
                            : telegram ? " · @" + address.AbsolutePath.Trim('/') : "") + " · Ocharo",
                        AiModeType = AiModeType.Off, IsPinned = false, Schedules = cadence,
                        Limits = new() { MaxPages = profile.MaxPages, MaxItems = instagramHourly is true ? 50 : 150, MaxRequests = 180,
                            MaxBytes = 30_000_000, MaxDuration = TimeSpan.FromMinutes(10), MaxProbes = 100 },
                    }, cancellationToken));
                    pipelines.Add(pipeline);
                }

                if (pipeline.AiModeType != AiModeType.Off)
                    return Result<OcharoSetup>.Fail(OcharoErrorTexts.PipelineEnablesAi.ToError(AppErrorType.Conflict));

                SubscriptionModel? subscription = SetupLookup.Subscription(subscriptions, item =>
                    item.PipelineId == pipeline.Id && item.FilterKey == OcharoFashionFilter.FilterKey
                    && item.Schema == PostEnvelopeConstants.EventSchema
                    && item.Context.TryGetValue("catalog", out string? target) && target == "ocharo-fashion");
                if (subscription is null)
                {
                    var context = new Dictionary<string, string>
                    {
                        ["catalog"] = "ocharo-fashion",
                        ["contentPublisher"] = publisher.Id, ["contentSourceChannel"] = channel.Id,
                    };
                    if (channel.EventFamily is { } family)
                        context["eventFamily"] = family;
                    subscription = Value(await _delivery.SubscribeAsync(new()
                    {
                        TenantId = tenant.Id, PipelineId = pipeline.Id,
                        FilterKey = OcharoFashionFilter.FilterKey, Schema = PostEnvelopeConstants.EventSchema,
                        Context = context, BackfillModeType = BackfillModeType.Live,
                    }, cancellationToken));
                    subscriptions.Add(subscription);
                }
                rows.Add(new(profile.Key, seed, source.Id, pipeline.Id, subscription.Id)
                {
                    ContentPublisherId = publisher.Id, ChannelId = channel.Id, EventFamily = channel.EventFamily,
                    SubscriptionStatus = subscription.Status,
                    SchedulesLeftOff = enableSchedules ? ScheduleProvisioning.LeftOff(pipeline, cadence) : [],
                });
            }
            if (_records is not null && recordCatalog)
                foreach (var entry in rows.GroupBy(row => row.ContentPublisherId, StringComparer.Ordinal))
                    await _records.RecordSetUpAsync(OcharoContentSourceCatalog.EntryKey(entry.Key), [.. entry.Select(row => row.ContentSourceId).Distinct()],
                        overrideOff: selection is not null, cancellationToken);
            SubscriptionModel? selected = selector ? await EnsureSelectorAsync(tenant, subscriptions, selectorReset,
                instagramHourly.HasValue ? selection : null, cancellationToken) : null;

            return Result<OcharoSetup>.Ok(new(tenant.Id, rows)
            {
                SelectorSubscriptionId = selected?.Id, SelectorStatus = selected?.Status, SelectorVersion = selected?.SelectorVersion, Skipped = skipped,
            });
        }
        catch (ProvisioningFailure failure) { return Result<OcharoSetup>.Fail(failure.Error); }
        finally { SetupGate.Release(); }
    }

    private static ScheduleDeclaration InstagramCapture(
        OcharoContentPublisher publisher,
        OcharoContentSourceChannel channel,
        bool isEnabled)
    {
        int index = publisher.Channels.TakeWhile(row => row.Id != channel.Id).Count();
        int minute = (publisher.Rank * 7 + index) % 60;
        return new()
        {
            Type = WorkType.Capture, ModeType = ScheduleModeType.Cron, Cron = $"{minute} * * * *",
            TimeZone = "Asia/Tashkent", IsEnabled = isEnabled,
        };
    }

    private static IReadOnlyList<ScheduleDeclaration> InstagramSchedules(PipelineModel pipeline, ScheduleDeclaration capture)
    {
        var retained = pipeline.Schedules.Where(row => !capture.IsEnabled || row.Type != WorkType.Capture)
            .Select(row => new ScheduleDeclaration
            {
                Type = row.Type, ModeType = row.ModeType, Every = row.Every, MaxEvery = row.MaxEvery, Cron = row.Cron,
                TimeZone = row.TimeZone, Window = row.Window, IsEnabled = capture.IsEnabled && row.IsEnabled, Stage = row.Stage,
            }).ToList();
        if (capture.IsEnabled || !retained.Any(row => row.Type == WorkType.Capture))
            retained.Add(capture);

        return retained;
    }

    /// <summary>Binds the shipped selector to the instance's publishers and subscribes the tenant to it.</summary>
    private async Task<SubscriptionModel> EnsureSelectorAsync(
        TenantModel tenant,
        IReadOnlyList<SubscriptionModel> subscriptions,
        bool reset,
        IReadOnlySet<string>? extendPublishers,
        CancellationToken cancellationToken)
    {
        OcharoSelector file = OcharoSelector.Current;
        var publishers = Value(await _registry.GetAllContentPublishersAsync(cancellationToken));
        SubscriptionSelector resolved = Value(file.Resolve(publishers));
        SubscriptionModel? existing = SetupLookup.Subscription(subscriptions, item => item.Type == SubscriptionType.Selector && item.Name == file.Name);

        if (existing is null)
            return Value(await _delivery.SubscribeAsync(new()
            {
                TenantId = tenant.Id, Name = file.Name, Selector = resolved, Schema = file.Schema,
                Context = file.Context, BackfillModeType = BackfillModeType.Live,
            }, cancellationToken));
        // An operator retired it: neither a reset nor a new publisher changes it.
        if (existing.Status == SubscriptionStatus.Archived)
            return existing;
        if (reset)
            return Value(await _delivery.SetSelectorAsync(existing.Id,
                new() { Selector = resolved, UpdatedBy = "ocharo setup" }, cancellationToken)).Subscription;
        if (extendPublishers is null || existing.Selector is not { ContentSources.Include.Count: > 0 } selector)
            return existing;

        var included = selector.ContentSources.Include.Select(source => source.ContentPublisherId).ToHashSet();
        var newPublishers = resolved.ContentSources.Include.Where(source => source.Context.TryGetValue("contentPublisher", out string? key)
            && extendPublishers.Contains(key) && !included.Contains(source.ContentPublisherId)).ToArray();

        if (newPublishers.Length == 0)
            return existing;

        var updated = selector with { ContentSources = selector.ContentSources with { Include = [.. selector.ContentSources.Include, .. newPublishers] } };

        return Value(await _delivery.SetSelectorAsync(existing.Id,
            new() { Selector = updated, UpdatedBy = "ocharo setup" }, cancellationToken)).Subscription;
    }

    /// <summary>Reads what setup owns on this target, writing nothing.</summary>
    /// <remarks>Answers <c>NotFound</c> for a tenant setup has not created.</remarks>
    public async Task<Result<OcharoStatus>> ReadAsync(
        IReadOnlyList<string>? contentPublisherIds = null,
        string tenantSlug = DefaultTenantSlug,
        CancellationToken cancellationToken = default)
    {
        if (_setupValidator.Check(new OcharoSetupRequest { ContentPublisherIds = contentPublisherIds }) is { } invalid)
            return Result<OcharoStatus>.Fail(invalid);

        OcharoContentSourceRegistry catalog = OcharoContentSourceRegistry.Current;
        var selection = contentPublisherIds?.ToHashSet(StringComparer.Ordinal);

        try
        {
            TenantModel? tenant = Value(await _registry.GetAllTenantsAsync(cancellationToken)).SingleOrDefault(item => item.Slug == tenantSlug);

            if (tenant is null)
                return Result<OcharoStatus>.Fail(OcharoErrorTexts.TenantMissing.ToError(AppErrorType.NotFound, [("slug", tenantSlug)]));

            var sources = Value(await _registry.GetAllContentSourcesAsync(cancellationToken));
            var pipelines = Value(await _registry.GetAllPipelinesAsync(cancellationToken));
            var routes = catalog.Routes(includeInstagram: true,
                selection ?? catalog.ContentPublishers.Select(publisher => publisher.Id).ToHashSet(StringComparer.Ordinal));
            var channels = routes
                .Select(route =>
                {
                    string seed = route.Channel.PipelineUrl;
                    ContentSourceModel? source = SpecOf(route) is { } spec ? FindContentSource(sources, spec) : null;
                    return (route.Channel.Setup, Status: new OcharoChannelStatus(route.ContentPublisher.Id, route.Channel.Id,
                        SetupLookup.Pipeline(pipelines, source?.Id, route.Channel.TargetKey, seed)));
                })
                .Where(row => selection is not null || row.Setup == "default" || row.Status.Pipeline is not null)
                .Select(row => row.Status)
                .ToList();
            var subscriptions = Value(await _delivery.GetAllSubscriptionsAsync(tenant.Id, cancellationToken));
            return Result<OcharoStatus>.Ok(new(tenant.Id, channels, [.. subscriptions.Where(item => item.Status != SubscriptionStatus.Archived)]));
        }
        catch (ProvisioningFailure failure) { return Result<OcharoStatus>.Fail(failure.Error); }
    }

    /// <summary>Names a source as the console shows it.</summary>
    private static string DisplayName(OcharoContentSourceRegistry.CollectionProfile profile, Uri address)
    {
        string host = address.IdnHost;
        string account = address.AbsolutePath.Trim('/');

        return profile.PlatformInstanceType switch
        {
            PlatformInstanceType.Telegram => "@" + account,
            PlatformInstanceType.Instagram => account,
            _ => profile.ReadMethod != ContentSourceReadMethod.Feed && host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? host[4..] : host,
        };
    }

    /// <summary>Builds the specification of a channel's source from its profile and address.</summary>
    /// <remarks>Afisha's website channels take the stored key of its package source, which they share.</remarks>
    /// <param name="publisher">The channel's publisher.</param>
    /// <param name="channel">The channel.</param>
    /// <param name="profile">The channel's collection profile.</param>
    /// <param name="address">The source's address.</param>
    internal static ContentSourceSpec SpecOf(
        OcharoContentPublisher publisher,
        OcharoContentSourceChannel channel,
        OcharoContentSourceRegistry.CollectionProfile profile,
        Uri address) => new()
    {
        Key = new ContentSourceKey(profile.PlatformInstanceType == PlatformInstanceType.Other && publisher.Id == AfishaContentPackage.OrganizationKey
            ? AfishaContentPackage.SourceKey
            : $"{publisher.Id}_{channel.Id.Replace('-', '_')}"),
        ContentPublisherKey = new OrganizationKey(publisher.Id),
        Name = channel.DisplayName ?? DisplayName(profile, address),
        PlatformInstanceType = profile.PlatformInstanceType,
        Url = address,
        ReadMethod = profile.ReadMethod,
    };

    /// <summary>Builds the declaration specification of a route's source.</summary>
    /// <param name="route">The collection route.</param>
    /// <returns>The specification, or none when the channel's seed is no address for its profile.</returns>
    internal static ContentSourceSpec? SpecOf(OcharoContentSourceRegistry.CollectionRoute route) =>
        OcharoContentSourceRegistry.TryReadUrl(route.Profile, route.Channel.PipelineUrl, out Uri address)
            ? SpecOf(route.ContentPublisher, route.Channel, route.Profile, address) : null;

    /// <summary>Finds the stored source of a specification by key, else by address, for status and catalog reads.</summary>
    /// <remarks>Setup does not use it: it takes a source by key among the accepted ones, never by address.</remarks>
    /// <param name="sources">The stored sources.</param>
    /// <param name="spec">The specification.</param>
    /// <returns>The source, or none when the registry has not declared it yet.</returns>
    internal static ContentSourceModel? FindContentSource(IReadOnlyCollection<ContentSourceModel> sources, ContentSourceSpec spec) =>
        sources.FirstOrDefault(item => item.Key == spec.Key.Value)
        ?? sources.FirstOrDefault(item => item.PlatformInstanceType == spec.PlatformInstanceType && item.Url?.AbsoluteUri == spec.Url.AbsoluteUri)
        ?? (spec.PlatformInstanceType == PlatformInstanceType.Other
            ? sources.FirstOrDefault(item => item.PlatformInstanceType == PlatformInstanceType.Other && item.ReadMethod == spec.ReadMethod
                && !MarketplaceProvisioner.IsImport(item) && item.Url?.IdnHost == spec.Url.IdnHost)
            : null);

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
