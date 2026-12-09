using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.PostPublishers;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

/// <summary>Explicitly registers reviewed channels; existing operator settings are preserved.</summary>
public sealed class OcharoPostSourceProvisioner
{
    private static readonly SemaphoreSlim SetupGate = new(1, 1);

    private readonly IRegistrationBroker registry;
    private readonly IPostSourceDeclarations declarations;
    private readonly IDeliveryBroker delivery;
    private readonly IPostSourceCatalogRecords? records;

    /// <summary>Composes setup over the registry, the host's publisher declarations, delivery and the instance's catalog
    /// records. Internal: publishers are declared inside the host only, so DI builds the provisioner.</summary>
    internal OcharoPostSourceProvisioner(IRegistrationBroker registry, IPostSourceDeclarations declarations, IDeliveryBroker delivery,
        IPostSourceCatalogRecords? records = null)
    {
        this.registry = registry;
        this.declarations = declarations;
        this.delivery = delivery;
        this.records = records;
    }

    /// <summary>Holds the slug of the tenant that owns Ocharo's sources by default.</summary>
    public const string DefaultTenantSlug = "ocharo";

    private const string GenericSiteKey = "generic-site";

    /// <summary>Creates missing registry rows and filtered subscriptions. Cadences start disabled unless requested; a
    /// request also switches on the registry cadences of pipelines that already exist, keeping any row they hold (a
    /// tuned interval, or the old fixed six hours) and adding the rows they lack. The capture cadence comes from the
    /// channel's profile, four daily windows on a cron by default, and the check runs every 24 hours. A source with no publisher joins
    /// its post publisher, keyed and named as the registry has the publisher, and a source with no display name gets one;
    /// a publisher or name an operator set is kept. With <c>selector</c> it also provisions Ocharo's one selector
    /// subscription, <c>ocharo-events</c> (<see cref="OcharoSelector"/>).</summary>
    /// <remarks>Repeat calls reuse identities. Call setup through one operator host at a time; the registry rejects conflicting creates.
    /// <paramref name="tenantSlug"/> names the owning tenant, <c>ocharo</c> by default; another slug gives that tenant its own
    /// subscriptions over the same shared pool, such as an isolation probe.
    /// <paramref name="modelProcessing"/> sets the mode of every selected source: a new source is declared with it and an existing one
    /// is updated. Without it a new source is declared <see cref="ModelProcessingModeType.Off"/> and an existing source keeps the mode it
    /// has, so a source an operator switched to <c>manual</c> or <c>auto</c> never makes a later setup refuse.
    /// <paramref name="selector"/> binds the shipped selector file to the instance's post publishers and creates the tenant's
    /// <c>ocharo-events</c> subscription over it, live from now on; one that already exists, whatever its state short of
    /// archived, is kept as it is so a client's edits survive. A file that lists its publishers needs every one to have a
    /// post publisher, so a selected setup that skips one refuses before the subscription is touched; a file
    /// that follows the registry binds every provisioned publisher and refuses only when there is none.
    /// <paramref name="selectorReset"/> puts the file's selector back on an existing subscription as a selector change by
    /// <c>ocharo setup</c> and requires <paramref name="selector"/>. An equal selector keeps the current version.
    /// With the instance's catalog records (<see cref="IPostSourceCatalogRecords"/>) every publisher entry it sets up is stamped on its
    /// sources and turned on (<c>setup</c>). A setup that names no publisher skips the entries the instance turned off, lists their keys
    /// in <see cref="OcharoSetup.Skipped"/> and leaves them off; naming a publisher (<paramref name="postPublisherIds"/>) turns that entry on even when
    /// it was off. <paramref name="recordCatalog"/> false leaves the stamping and the record to the caller, as the catalog's own
    /// set-up does.</remarks>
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
            return Invalid("Select one or more distinct publisher IDs from the Ocharo source registry.");

        var routes = catalog.Routes(includeInstagram || instagramHourly.HasValue, selection)
            .Where(route => instagramHourly is null || route.Profile.Family == PostSourceFamily.Instagram).ToArray();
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
                bool instagram = profile.Family == PostSourceFamily.Instagram;
                bool telegram = profile.Family == PostSourceFamily.Telegram;

                if (!OcharoPostSourceRegistry.TryReadHandle(profile.Family, seed, out string handle))
                    return Invalid(instagram ? "An Instagram registry channel needs a public publisher profile URL."
                        : "A Telegram registry channel needs the public preview URL of one channel, https://t.me/s/{username}.");

                var storedFamily = FamilyOf(
                    publisher,
                    channel,
                    profile,
                    handle);
                PostSourceModel? source = sources.SingleOrDefault(item => IsSourceOf(item, storedFamily, handle));
                PostPublisherModel? stored = null;
                if (source is null || source.Name is null)
                {
                    publishers ??= Value(await registry.ListPostPublishersAsync(cancellationToken)).ToList();
                    stored = publishers.FirstOrDefault(item => item.Key == publisher.Id);
                    if (stored is null)
                        publishers.Add(stored = Value(await declarations.DeclarePostPublisherAsync(new()
                        {
                            Key = publisher.Id,
                            Name = publisher.Name,
                            Description = publisher.Description,
                            Logo = PostPublisherLogoResources.Load(publisher.Id),
                        }, cancellationToken)));
                }
                if (source is null)
                {
                    source = Value(await declarations.DeclarePostSourceAsync(new()
                    {
                        Spec = SpecOf(publisher, channel, profile, handle),
                        PostPublisherId = stored!.Id,
                        ModelProcessingModeType = modelProcessing ?? ModelProcessingModeType.Off,
                        RobotsPolicyType = RobotsPolicyType.Obey,
                        Authority = profile.Authority,
                        CheckPolicy = profile.CheckPolicy,
                    }, cancellationToken));
                    sources.Add(source);
                    // The registry may have declared the adapter's passive sections with the source.
                    pipelines = Value(await registry.ListPipelinesAsync(cancellationToken)).ToList();
                }

                if (source.RobotsPolicyType != RobotsPolicyType.Obey)
                    return Conflict("An existing source has a different robots posture. Review it before applying this registry.");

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
                        Name = channel.DisplayName ?? DisplayName(profile.Family, source.Handle),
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
                            : telegram ? " · @" + handle[PostSourceConstants.TelegramHandlePrefix.Length..] : "") + " · Ocharo",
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

    /// <summary>Binds the shipped selector to the instance's post publishers, then creates the tenant's selector subscription
    /// or, on a reset, puts the file's selector on the one that exists.</summary>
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

    /// <summary>Reads what setup owns on this target, writing nothing: the tenant and each selected channel's
    /// pipeline with its schedules.</summary>
    /// <remarks>A tenant setup has not created answers <c>NotFound</c>; a channel without a pipeline reads
    /// as a row with no pipeline. With no publishers selected it lists every default channel and every other channel a
    /// selected setup provisioned, such as CAEx's calendar.</remarks>
    public async Task<Result<OcharoStatus>> ReadAsync(IReadOnlyList<string>? postPublisherIds = null, string tenantSlug = DefaultTenantSlug,
        CancellationToken cancellationToken = default)
    {
        OcharoPostSourceRegistry catalog = OcharoPostSourceRegistry.Current;
        var selection = postPublisherIds?.ToHashSet(StringComparer.Ordinal);

        if (selection is not null && (selection.Count == 0 || selection.Count != postPublisherIds!.Count
            || selection.Any(id => !catalog.PostPublishers.Any(publisher => publisher.Id == id))))
            return Result<OcharoStatus>.Fail(AppErrorFactory.Validation("Select one or more distinct publisher IDs from the Ocharo source registry."));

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
                    string handle = OcharoPostSourceRegistry.TryReadHandle(route.Profile.Family, seed, out string named)
                        ? named : new Uri(seed).IdnHost;
                    var family = FamilyOf(
                        route.PostPublisher,
                        route.Channel,
                        route.Profile,
                        handle);
                    PostSourceModel? source = sources.SingleOrDefault(item => IsSourceOf(item, family, handle));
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

    /// <summary>Names a source as the console shows it: a site by its host without <c>www.</c>, a Telegram channel by its
    /// <c>@username</c>, any other family by its handle.</summary>
    private static string DisplayName(PostSourceFamily family, string handle) =>
        family == PostSourceFamily.Site && handle.StartsWith("www.", StringComparison.OrdinalIgnoreCase)
            ? handle[4..]
            : family == PostSourceFamily.Telegram && handle.StartsWith(PostSourceConstants.TelegramHandlePrefix, StringComparison.Ordinal)
                ? "@" + handle[PostSourceConstants.TelegramHandlePrefix.Length..] : handle;

    /// <summary>Builds the declaration specification of a channel's source from its profile's legacy family: a site is a
    /// web source read by the method of the reader that serves it, a structured or plain page is read as a page, a feed
    /// as a feed, a Telegram channel as its public page and an Instagram account through its API; the URL is the
    /// site's root, the channel's or the account's address.</summary>
    /// <param name="publisher">The channel's publisher.</param>
    /// <param name="channel">The channel.</param>
    /// <param name="profile">The channel's collection profile.</param>
    /// <param name="handle">The handle the channel's source carries.</param>
    /// <exception cref="InvalidOperationException">Thrown when the profile's family is none a registry declares.</exception>
    internal static PostSourceSpec SpecOf(OcharoPostPublisher publisher, OcharoPostSourceChannel channel,
        OcharoPostSourceRegistry.CollectionProfile profile, string handle)
    {
        var (type, readMethod) = profile.Family switch
        {
            PostSourceFamily.Site => (PostSourceType.Web, SiteReadMethodOf(profile)),
            PostSourceFamily.Structured or PostSourceFamily.Page => (PostSourceType.Web, PostSourceReadMethod.Page),
            PostSourceFamily.Feed => (PostSourceType.Web, PostSourceReadMethod.Feed),
            PostSourceFamily.Api => (PostSourceType.Web, PostSourceReadMethod.Api),
            PostSourceFamily.Telegram => (PostSourceType.Telegram, PostSourceReadMethod.Page),
            PostSourceFamily.Instagram => (PostSourceType.Instagram, PostSourceReadMethod.Api),
            _ => throw new InvalidOperationException($"A registry does not declare a {profile.Family} source."),
        };

        return new()
        {
            Key = $"{publisher.Id}_{channel.Id.Replace('-', '_')}",
            PostPublisherKey = publisher.Id,
            Name = channel.DisplayName ?? DisplayName(profile.Family, handle),
            Type = type,
            Url = type switch
            {
                PostSourceType.Telegram => new Uri($"https://t.me/{handle[PostSourceConstants.TelegramHandlePrefix.Length..]}"),
                PostSourceType.Instagram => new Uri($"https://www.instagram.com/{handle}/"),
                _ => new Uri($"https://{handle}/"),
            },
            ReadMethod = readMethod,
        };
    }

    /// <summary>Gets the family a channel's source is stored under: the family its specification maps to.</summary>
    /// <param name="publisher">The channel's publisher.</param>
    /// <param name="channel">The channel.</param>
    /// <param name="profile">The channel's collection profile.</param>
    /// <param name="handle">The handle the channel's source carries.</param>
    internal static PostSourceFamily FamilyOf(OcharoPostPublisher publisher, OcharoPostSourceChannel channel,
        OcharoPostSourceRegistry.CollectionProfile profile, string handle)
    {
        var spec = SpecOf(
            publisher,
            channel,
            profile,
            handle);

        return PostSourceSpecLegacy.FamilyOf(spec, PostSourcePermission.Open);
    }

    /// <summary>Gets the read method of a site profile: a sitemap for the generic site reader, else the page reading of
    /// the named reader that serves the profile.</summary>
    private static PostSourceReadMethod SiteReadMethodOf(OcharoPostSourceRegistry.CollectionProfile profile)
    {
        return profile.Key == GenericSiteKey ? PostSourceReadMethod.Sitemap : PostSourceReadMethod.Page;
    }

    /// <summary>Tells whether a stored source is the one a channel's stored family and handle name.</summary>
    private static bool IsSourceOf(PostSourceModel source, PostSourceFamily family, string handle) =>
        source.Handle == handle && source.Family == family;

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
