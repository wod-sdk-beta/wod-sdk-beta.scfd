using WoD.Sdk.Beta.Be.Eca.SocialMedia.Telegram.Constants;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.PostPublishers.Models;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.PostPublishers;
using WoD.Sdk.Beta.Be.Eca.SocialMedia.PostSources.Enums;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

/// <summary>Explicitly registers reviewed channels; existing operator settings are preserved.</summary>
/// <remarks>Described in <c>engineering/codebase/scfd.backend-services/sources/Module/module.md</c>.</remarks>
public sealed class OcharoPostSourceProvisioner
{
    private static readonly SemaphoreSlim SetupGate = new(1, 1);

    private readonly IRegistrationBroker registry;
    private readonly IPostSourceDeclarations declarations;
    private readonly IDeliveryBroker delivery;
    private readonly IPostSourceCatalogRecords? records;
    private readonly OcharoRegisteredSources registered;

    /// <summary>Composes setup over the registry, the host's declarations, delivery and the catalog records.</summary>
    /// <param name="registry">The registry setup writes to.</param>
    /// <param name="declarations">The host's publisher and source declarations.</param>
    /// <param name="delivery">The delivery broker subscriptions are made in.</param>
    /// <param name="records">The instance's catalog records, or none.</param>
    /// <param name="registered">The sources to provision, or none for the instance's set.</param>
    internal OcharoPostSourceProvisioner(IRegistrationBroker registry, IPostSourceDeclarations declarations, IDeliveryBroker delivery,
        IPostSourceCatalogRecords? records = null, OcharoRegisteredSources? registered = null)
    {
        this.registry = registry;
        this.declarations = declarations;
        this.delivery = delivery;
        this.records = records;
        this.registered = registered ?? OcharoRegisteredSources.Current;
    }

    /// <summary>Holds the slug of the tenant that owns Ocharo's sources by default.</summary>
    public const string DefaultTenantSlug = "ocharo";

    private const string GenericSiteKey = "generic-site";

    /// <summary>Creates missing registry rows and filtered subscriptions; cadences start off unless asked.</summary>
    /// <remarks>Repeat calls reuse identities; call setup through one operator host at a time.</remarks>
    public async Task<Result<OcharoSetup>> EnsureAsync(bool enableSchedules = false, CancellationToken cancellationToken = default,
        bool includeInstagram = false, IReadOnlyList<string>? postPublisherIds = null, string tenantSlug = DefaultTenantSlug,
        ModelProcessingModeType? modelProcessing = null, bool selector = false, bool selectorReset = false, bool recordCatalog = true,
        bool? instagramHourly = null)
    {
        if (selectorReset && !selector)
            return Invalid("A selector reset needs the selector: ask for both.");
        if (instagramHourly.HasValue && (postPublisherIds is null || enableSchedules))
            return Invalid("Select named publishers for Instagram checks and use the Instagram cadence alone.");

        OcharoPostSourceRegistry catalog = OcharoPostSourceRegistry.Current;
        var selection = postPublisherIds?.ToHashSet(StringComparer.Ordinal);

        if (selection is not null && (selection.Count == 0 || selection.Count != postPublisherIds!.Count
            || selection.Any(id => !catalog.PostPublishers.Any(publisher => publisher.Id == id))))
            return Invalid("Select one or more distinct publisher IDs from the Ocharo post source registry.");

        var routes = catalog.RegisteredRoutes(includeInstagram || instagramHourly.HasValue, selection, registered)
            .Where(route => instagramHourly is null || route.Profile.Type == PostSourceType.Instagram).ToArray();
        List<string> skipped = [];
        if (selection is null && records is not null && recordCatalog)
        {
            // A setup that names no publisher never turns an entry the operator deliberately turned off back on.
            var off = await records.OffKeysAsync(cancellationToken);
            var held = routes.Where(route => off.Contains(OcharoPostSourceCatalog.EntryKey(route.PostPublisher.Id))).ToArray();
            foreach (var key in held.Select(route => OcharoPostSourceCatalog.EntryKey(route.PostPublisher.Id)).Distinct(StringComparer.Ordinal))
                skipped.Add(key);
            routes = [.. routes.Except(held)];
        }
        if (selection is not null)
        {
            var unavailable = selection.Except(routes.Select(route => route.PostPublisher.Id)).Order(StringComparer.Ordinal).ToArray();

            if (unavailable.Length > 0)
                return Invalid($"No selected collector for {string.Join(", ", unavailable)}. Check the channel mode and provider options in the registry.");
        }

        await SetupGate.WaitAsync(cancellationToken);

        try
        {
            var tenants = Value(await registry.ListTenantsAsync(cancellationToken));
            TenantModel tenant = tenants.SingleOrDefault(item => item.Slug == tenantSlug) ?? Value(await registry.RegisterTenantAsync(
                new()
                {
                    Slug = tenantSlug, Name = tenantSlug == DefaultTenantSlug ? "Ocharo events" : "Ocharo events · " + tenantSlug,
                    IsPlatformCredentialsAllowed = false,
                }, cancellationToken));

            var sources = Value(await registry.ListPostSourcesAsync(cancellationToken)).ToList();
            var pipelines = Value(await registry.ListPipelinesAsync(cancellationToken)).ToList();
            var subscriptions = Value(await delivery.ListSubscriptionsAsync(tenant.Id, cancellationToken)).ToList();
            List<PostPublisherModel>? publishers = null;
            var rows = new List<OcharoPostSourceRegistration>();
            foreach (var (publisher, channel, profile) in routes)
            {
                string seed = channel.PipelineUrl;
                var uri = new Uri(seed);
                bool instagram = profile.Type == PostSourceType.Instagram;
                bool telegram = profile.Type == PostSourceType.Telegram;

                if (!OcharoPostSourceRegistry.TryReadUrl(profile, seed, out Uri address))
                    return Invalid(instagram ? "An Instagram registry channel needs a public publisher profile URL."
                        : $"A Telegram registry channel needs the public preview URL of one channel, https://{TelegramConstants.Host}/s/{{username}}.");

                var spec = SpecOf(publisher, channel, profile, address);
                PostSourceModel? source = FindPostSource(sources, spec);
                if (source is null || source.Name is null)
                {
                    publishers ??= Value(await registry.ListPostPublishersAsync(cancellationToken)).ToList();
                    if (!publishers.Exists(item => item.Key == publisher.Id))
                        publishers.Add(Value(await declarations.DeclarePostPublisherAsync(new()
                        {
                            Key = new OrganizationKey(publisher.Id),
                            Name = publisher.Name,
                            Description = publisher.Description,
                            Logo = PostPublisherLogoResources.Load(publisher.Id),
                        }, cancellationToken)));
                }
                if (source is null)
                {
                    source = Value(await declarations.DeclarePostSourceAsync(new()
                    {
                        Spec = spec,
                        ModelProcessingModeType = modelProcessing ?? ModelProcessingModeType.Off,
                        RobotsPolicyType = RobotsPolicyType.Obey,
                    }, cancellationToken));
                    sources.Add(source);
                    // The registry may have declared the adapter's passive sections with the source.
                    pipelines = Value(await registry.ListPipelinesAsync(cancellationToken)).ToList();
                }

                if (source.RobotsPolicyType != RobotsPolicyType.Obey)
                    return Conflict("An existing post source has a different robots posture. Review it before applying this registry.");

                if (modelProcessing is { } mode && source.ModelProcessingModeType != mode)
                {
                    int modeIndex = sources.IndexOf(source);
                    source = Value(await registry.UpdatePostSourceAsync(source.Id, new() { ModelProcessingModeType = mode }, cancellationToken));
                    sources[modeIndex] = source;
                }
                if (source.Name is null)
                {
                    int index = sources.IndexOf(source);
                    source = Value(await registry.UpdatePostSourceAsync(source.Id, new()
                    {
                        Name = spec.Name,
                    }, cancellationToken));
                    sources[index] = source;
                }

                PipelineModel? pipeline = pipelines.SingleOrDefault(item => item.PostSourceId == source.Id && item.Scope.Url == seed);
                var schedules = new List<ScheduleDeclaration>
                {
                    instagramHourly is { } hourly ? InstagramCapture(publisher, channel, hourly) : profile.Cadence.Declare(enableSchedules && !instagram),
                };
                if (profile.CheckPolicy == "web-direct")
                    schedules.Add(new() { Type = WorkType.Check, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(24), TimeZone = "Asia/Tashkent", IsEnabled = enableSchedules });
                if (pipeline is not null && instagramHourly is { } instagramEnabled)
                {
                    pipeline = Value(await registry.UpdatePipelineAsync(pipeline.Id, new()
                    {
                        Name = pipeline.Name, Scope = pipeline.Scope,
                        Schedules = InstagramSchedules(pipeline, schedules[0]),
                        Limits = instagramEnabled ? new() { MaxItems = Math.Min(pipeline.Limits.MaxItems ?? 50, 50) } : null,
                    }, cancellationToken));
                    pipelines[pipelines.FindIndex(item => item.Id == pipeline.Id)] = pipeline;
                }
                else if (pipeline is not null && enableSchedules && ScheduleProvisioning.EnabledCadence(pipeline, schedules) is { } cadence)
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
                        PostSourceId = source.Id, Scope = new() { Url = seed },
                        Name = profile.Name + (instagram ? " · @" + uri.AbsolutePath.Trim('/')
                            : telegram ? " · @" + address.AbsolutePath.Trim('/') : "") + " · Ocharo",
                        AiModeType = AiModeType.Off, IsPinned = false, Schedules = schedules,
                        Limits = new() { MaxPages = profile.MaxPages, MaxItems = instagramHourly is true ? 50 : 150, MaxRequests = 180,
                            MaxBytes = 30_000_000, MaxDuration = TimeSpan.FromMinutes(10), MaxProbes = 100 },
                    }, cancellationToken));
                    pipelines.Add(pipeline);
                }

                if (pipeline.AiModeType != AiModeType.Off)
                    return Conflict("An existing Ocharo pipeline enables AI. Review it before using this registry.");

                SubscriptionModel? subscription = subscriptions.FirstOrDefault(item =>
                    item.PipelineId == pipeline.Id && item.FilterKey == OcharoFashionFilter.FilterKey
                    && item.Schema == PostEnvelopeConstants.EventSchema && item.Status == SubscriptionStatus.Active
                    && item.Context.TryGetValue("catalog", out string? target) && target == "ocharo-fashion");
                if (subscription is null)
                {
                    var context = new Dictionary<string, string>
                    {
                        ["catalog"] = "ocharo-fashion",
                        ["postPublisher"] = publisher.Id, ["postSourceChannel"] = channel.Id,
                    };
                    if (channel.EventFamily is { } family)
                        context["eventFamily"] = family;
                    subscription = Value(await delivery.SubscribeAsync(new()
                    {
                        TenantId = tenant.Id, PipelineId = pipeline.Id,
                        FilterKey = OcharoFashionFilter.FilterKey, Schema = PostEnvelopeConstants.EventSchema,
                        Context = context, BackfillModeType = BackfillModeType.Live,
                    }, cancellationToken));
                    subscriptions.Add(subscription);
                }
                rows.Add(new(profile.Key, seed, source.Id, pipeline.Id, subscription.Id)
                {
                    PostPublisherId = publisher.Id, ChannelId = channel.Id, EventFamily = channel.EventFamily,
                });
            }
            if (records is not null && recordCatalog)
                foreach (var entry in rows.GroupBy(row => row.PostPublisherId, StringComparer.Ordinal))
                    await records.RecordSetUpAsync(OcharoPostSourceCatalog.EntryKey(entry.Key), [.. entry.Select(row => row.PostSourceId).Distinct()],
                        overrideOff: selection is not null, cancellationToken);
            SubscriptionModel? selected = selector ? await EnsureSelectorAsync(tenant, subscriptions, selectorReset,
                instagramHourly.HasValue ? selection : null, cancellationToken) : null;

            return Result<OcharoSetup>.Ok(new(tenant.Id, rows)
            {
                SelectorSubscriptionId = selected?.Id, SelectorVersion = selected?.SelectorVersion, Skipped = skipped,
            });
        }
        catch (ProvisioningFailure failure) { return Result<OcharoSetup>.Fail(failure.Error); }
        finally { SetupGate.Release(); }
    }

    private static ScheduleDeclaration InstagramCapture(OcharoPostPublisher publisher, OcharoPostSourceChannel channel, bool isEnabled)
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
    private async Task<SubscriptionModel> EnsureSelectorAsync(TenantModel tenant,
        IReadOnlyList<SubscriptionModel> subscriptions, bool reset, IReadOnlySet<string>? extendPublishers, CancellationToken cancellationToken)
    {
        OcharoSelector file = OcharoSelector.Current;
        var publishers = Value(await registry.ListPostPublishersAsync(cancellationToken));
        SubscriptionSelector resolved = Value(file.Resolve(publishers));
        SubscriptionModel? existing = subscriptions.FirstOrDefault(item => item.Type == SubscriptionType.Selector
            && item.Name == file.Name && item.Status != SubscriptionStatus.Archived);

        if (existing is null)
            return Value(await delivery.SubscribeAsync(new()
            {
                TenantId = tenant.Id, Name = file.Name, Selector = resolved, Schema = file.Schema,
                Context = file.Context, BackfillModeType = BackfillModeType.Live,
            }, cancellationToken));
        if (reset)
            return Value(await delivery.SetSelectorAsync(existing.Id,
                new() { Selector = resolved, UpdatedBy = "ocharo setup" }, cancellationToken)).Subscription;
        if (extendPublishers is null || existing.Selector is not { PostSources.Include.Count: > 0 } selector)
            return existing;

        var included = selector.PostSources.Include.Select(source => source.PostPublisherId).ToHashSet();
        var newPublishers = resolved.PostSources.Include.Where(source => source.Context.TryGetValue("postPublisher", out string? key)
            && extendPublishers.Contains(key) && !included.Contains(source.PostPublisherId)).ToArray();

        if (newPublishers.Length == 0)
            return existing;

        var updated = selector with { PostSources = selector.PostSources with { Include = [.. selector.PostSources.Include, .. newPublishers] } };

        return Value(await delivery.SetSelectorAsync(existing.Id,
            new() { Selector = updated, UpdatedBy = "ocharo setup" }, cancellationToken)).Subscription;
    }

    /// <summary>Reads what setup owns on this target, writing nothing.</summary>
    /// <remarks>Answers <c>NotFound</c> for a tenant setup has not created.</remarks>
    public async Task<Result<OcharoStatus>> ReadAsync(IReadOnlyList<string>? postPublisherIds = null, string tenantSlug = DefaultTenantSlug,
        CancellationToken cancellationToken = default)
    {
        OcharoPostSourceRegistry catalog = OcharoPostSourceRegistry.Current;
        var selection = postPublisherIds?.ToHashSet(StringComparer.Ordinal);

        if (selection is not null && (selection.Count == 0 || selection.Count != postPublisherIds!.Count
            || selection.Any(id => !catalog.PostPublishers.Any(publisher => publisher.Id == id))))
            return Result<OcharoStatus>.Fail(AppErrorFactory.Validation("Select one or more distinct publisher IDs from the Ocharo post source registry."));

        try
        {
            TenantModel? tenant = Value(await registry.ListTenantsAsync(cancellationToken)).SingleOrDefault(item => item.Slug == tenantSlug);

            if (tenant is null)
                return Result<OcharoStatus>.Fail(AppErrorFactory.NotFound($"Tenant {tenantSlug} does not exist yet; run ocharo setup first."));

            var sources = Value(await registry.ListPostSourcesAsync(cancellationToken));
            var pipelines = Value(await registry.ListPipelinesAsync(cancellationToken));
            var routes = catalog.Routes(includeInstagram: true,
                selection ?? catalog.PostPublishers.Select(publisher => publisher.Id).ToHashSet(StringComparer.Ordinal));
            var channels = routes
                .Select(route =>
                {
                    string seed = route.Channel.PipelineUrl;
                    PostSourceModel? source = SpecOf(route) is { } spec ? FindPostSource(sources, spec) : null;
                    return (route.Channel.Setup, Status: new OcharoChannelStatus(route.PostPublisher.Id, route.Channel.Id,
                        pipelines.FirstOrDefault(pipeline => pipeline.PostSourceId == source?.Id && pipeline.Scope.Url == seed)));
                })
                .Where(row => selection is not null || row.Setup == "default" || row.Status.Pipeline is not null)
                .Select(row => row.Status)
                .ToList();
            return Result<OcharoStatus>.Ok(new(tenant.Id, channels));
        }
        catch (ProvisioningFailure failure) { return Result<OcharoStatus>.Fail(failure.Error); }
    }

    /// <summary>Names a source as the console shows it.</summary>
    private static string DisplayName(OcharoPostSourceRegistry.CollectionProfile profile, Uri address)
    {
        string host = address.IdnHost;
        string account = address.AbsolutePath.Trim('/');

        return profile.Type switch
        {
            PostSourceType.Telegram => "@" + account,
            PostSourceType.Instagram => account,
            _ => profile.ReadMethod != PostSourceReadMethod.Feed && host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? host[4..] : host,
        };
    }

    /// <summary>Builds the declaration specification of a channel's source from its profile and address.</summary>
    /// <param name="publisher">The channel's publisher.</param>
    /// <param name="channel">The channel.</param>
    /// <param name="profile">The channel's collection profile.</param>
    /// <param name="address">The source's address.</param>
    internal static ContentSourceSpec SpecOf(OcharoPostPublisher publisher, OcharoPostSourceChannel channel,
        OcharoPostSourceRegistry.CollectionProfile profile, Uri address) => new()
    {
        Key = new ContentSourceKey($"{publisher.Id}_{channel.Id.Replace('-', '_')}"),
        ContentPublisherKey = new OrganizationKey(publisher.Id),
        Name = channel.DisplayName ?? DisplayName(profile, address),
        Type = profile.Type,
        Url = address,
        ReadMethod = profile.ReadMethod,
    };

    /// <summary>Builds the declaration specification of a route's source.</summary>
    /// <param name="route">The collection route.</param>
    /// <returns>The specification, or none when the channel's seed is no address for its profile.</returns>
    internal static ContentSourceSpec? SpecOf(OcharoPostSourceRegistry.CollectionRoute route) =>
        OcharoPostSourceRegistry.TryReadUrl(route.Profile, route.Channel.PipelineUrl, out Uri address)
            ? SpecOf(route.PostPublisher, route.Channel, route.Profile, address) : null;

    /// <summary>Finds the stored source of a specification by key, address or shared site host.</summary>
    /// <param name="sources">The stored sources.</param>
    /// <param name="spec">The specification.</param>
    /// <returns>The source, or none when the registry has not declared it yet.</returns>
    internal static PostSourceModel? FindPostSource(IReadOnlyCollection<PostSourceModel> sources, ContentSourceSpec spec) =>
        sources.FirstOrDefault(item => item.Key == spec.Key.Value)
        ?? sources.FirstOrDefault(item => item.Type == spec.Type && item.Url?.AbsoluteUri == spec.Url.AbsoluteUri)
        ?? (spec.Type == PostSourceType.Web
            ? sources.FirstOrDefault(item => item.Type == PostSourceType.Web && item.ReadMethod == spec.ReadMethod
                && item.Permission != PostSourcePermission.Restricted && item.Url?.IdnHost == spec.Url.IdnHost)
            : null);

    private static T Value<T>(Result<T> result) where T : notnull => result switch
    {
        Result<T>.Success success => success.Value,
        Result<T>.Failure failure => throw new ProvisioningFailure(failure.Error),
        _ => throw new InvalidOperationException("Unexpected registry result."),
    };

    private static Result<OcharoSetup> Invalid(string message) => Result<OcharoSetup>.Fail(AppErrorFactory.Validation(message));
    private static Result<OcharoSetup> Conflict(string message) => Result<OcharoSetup>.Fail(AppErrorFactory.Conflict(message));

    private sealed class ProvisioningFailure(AppError error) : Exception(error.Message)
    {
        internal AppError Error { get; } = error;
    }
}
