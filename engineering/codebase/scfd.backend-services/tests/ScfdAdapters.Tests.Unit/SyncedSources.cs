using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;
using WoD.Sdk.Beta.Be.ScfdAdapters.Olx;

namespace ScfdAdapters.Tests.Unit;

/// <summary>Holds a fake registry's sources as the startup sync leaves them, and the host that accepted them.</summary>
/// <param name="registry">The fake registry the provisioners write to.</param>
internal sealed class SyncedSources(FakeRegistrationBroker registry)
{
    /// <summary>Gets the sources this host accepted; empty until a sync.</summary>
    internal EligibleContentSources Eligible { get; } = new();

    /// <summary>Gets the operator's mode change, written into the fake registry.</summary>
    internal IContentSourceModeService Modes { get; } = new FakeModes(registry);

    /// <summary>Gets the setups' switch of schedules, written into the fake registry.</summary>
    internal IPipelineScheduleService Schedules { get; } = new FakeSchedules(registry);

    /// <summary>Syncs the registered Ocharo sources and composes the provisioner over them.</summary>
    /// <param name="registry">The fake registry.</param>
    /// <param name="delivery">The delivery broker subscriptions are made in.</param>
    /// <param name="records">The instance's catalog records, or none.</param>
    /// <param name="registered">The sources to provision, or none for the instance's set.</param>
    /// <param name="publisherIds">The publishers whose packages this host loads, or none for every registered one.</param>
    /// <param name="includeInstagram">Whether the loaded packages carry the publishers' Instagram sources.</param>
    internal static async Task<OcharoContentSourceProvisioner> OcharoAsync(FakeRegistrationBroker registry, IDeliveryBroker delivery,
        IContentSourceCatalogRecords? records = null, OcharoRegisteredSources? registered = null, IReadOnlyCollection<string>? publisherIds = null,
        bool includeInstagram = false)
    {
        var synced = new SyncedSources(registry);
        await synced.SyncOcharoAsync(registered ?? OcharoRegisteredSources.Current, publisherIds, includeInstagram);

        return synced.Ocharo(delivery, records, registered);
    }

    /// <summary>Syncs the registered marketplace sources and composes the provisioner over them.</summary>
    /// <param name="registry">The fake registry.</param>
    /// <param name="delivery">The delivery broker subscriptions are made in.</param>
    /// <param name="records">The instance's catalog records, or none.</param>
    /// <param name="registered">The sites to provision, or none for the instance's set.</param>
    internal static async Task<MarketplaceProvisioner> MarketplaceAsync(FakeRegistrationBroker registry, IDeliveryBroker delivery,
        IContentSourceCatalogRecords? records = null, MarketplaceRegisteredSites? registered = null)
    {
        var synced = new SyncedSources(registry);
        await synced.SyncMarketplaceAsync(registered ?? MarketplaceRegisteredSites.Current);

        return synced.Marketplace(delivery, records, registered);
    }

    /// <summary>Composes the Ocharo provisioner over what this host accepted so far.</summary>
    /// <param name="delivery">The delivery broker subscriptions are made in.</param>
    /// <param name="records">The instance's catalog records, or none.</param>
    /// <param name="registered">The sources to provision, or none for the instance's set.</param>
    internal OcharoContentSourceProvisioner Ocharo(IDeliveryBroker delivery, IContentSourceCatalogRecords? records = null,
        OcharoRegisteredSources? registered = null) => new(registry, Eligible, Modes, Schedules, delivery, records, registered);

    /// <summary>Composes the marketplace provisioner over what this host accepted so far.</summary>
    /// <param name="delivery">The delivery broker subscriptions are made in.</param>
    /// <param name="records">The instance's catalog records, or none.</param>
    /// <param name="registered">The sites to provision, or none for the instance's set.</param>
    internal MarketplaceProvisioner Marketplace(IDeliveryBroker delivery, IContentSourceCatalogRecords? records = null,
        MarketplaceRegisteredSites? registered = null) => new(registry, Eligible, Modes, Schedules, delivery, records, registered);

    /// <summary>Stores and accepts every source of the registered Ocharo routes, each under its publisher.</summary>
    /// <param name="registered">The sources to store.</param>
    /// <param name="publisherIds">The publishers whose packages this host loads, or none for every registered one.</param>
    /// <param name="includeInstagram">Whether the loaded packages carry the publishers' Instagram sources.</param>
    internal async Task SyncOcharoAsync(OcharoRegisteredSources registered, IReadOnlyCollection<string>? publisherIds = null,
        bool includeInstagram = false)
    {
        var catalog = OcharoContentSourceRegistry.Current;
        var loaded = (publisherIds ?? [.. catalog.ContentPublishers.Select(publisher => publisher.Id)]).ToHashSet(StringComparer.Ordinal);
        var routes = catalog.RegisteredRoutes(includeInstagram, loaded, registered);

        foreach (var route in routes)
            if (OcharoContentSourceProvisioner.SpecOf(route) is { } spec)
                await StoreAsync(route.ContentPublisher.Id, route.ContentPublisher.Name, route.ContentPublisher.Description, spec);

        await PlanAsync(AfishaPipelinePlan.Declaration);
        await AcceptAsync();
    }

    /// <summary>Stores and accepts the source of every registered marketplace site, each under its publisher.</summary>
    /// <param name="registered">The sites to store.</param>
    internal async Task SyncMarketplaceAsync(MarketplaceRegisteredSites registered)
    {
        var sites = MarketplaceProfiles.All.SelectMany(profile => profile.Searches).Select(search => search.Site)
            .Where(site => registered.SiteKeys.Contains(site.Key)).Distinct();

        foreach (var site in sites)
            await StoreAsync(site.Key, site.ContentPublisher, site.Description, MarketplaceProvisioner.SpecOf(site));

        await PlanAsync(OlxPipelinePlan.Declaration);
        await AcceptAsync();
    }

    /// <summary>Makes every stored source eligible, as a committed sync does.</summary>
    internal async Task AcceptAsync() =>
        Eligible.Publish(Value(await registry.ListContentSourcesAsync()).Select(source => source.Id));

    /// <summary>Applies a source's pipeline plan when this host loads the source.</summary>
    private async Task PlanAsync(PipelinePlanDeclaration plan)
    {
        if (Value(await registry.ListContentSourcesAsync()).Any(source => source.Key == plan.ContentSourceKey.Value))
            registry.ApplyPlan(plan);
    }

    private async Task StoreAsync(string publisherKey, string publisherName, string description, ContentSourceSpec spec)
    {
        Value(await registry.DeclareContentPublisherAsync(new ContentPublisherSpec
        {
            Key = new OrganizationKey(publisherKey), Name = publisherName, Description = description, Logo = ContentPublisherTestLogo.Svg,
        }));
        Value(await registry.DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = spec with { ContentPublisherKey = new OrganizationKey(publisherKey) },
            ModelProcessingModeType = ModelProcessingModeType.Off,
        }));
    }

    private static T Value<T>(Result<T> result) where T : notnull => result is Result<T>.Success success
        ? success.Value : throw new Xunit.Sdk.XunitException(((Result<T>.Failure)result).Error.Message);

    /// <summary>Turns the rows the store's rule allows on in the fake registry and keeps every other value.</summary>
    private sealed class FakeSchedules(FakeRegistrationBroker registry) : IPipelineScheduleService
    {
        public async Task<Result> TurnOnAsync(Guid pipelineId, IReadOnlyList<ScheduleDeclaration> schedules, CancellationToken cancellationToken = default)
        {
            if (await registry.GetPipelineAsync(pipelineId, cancellationToken) is not Result<PipelineModel>.Success { Value: var pipeline })
                return Result.Fail(RegistrationErrors.PipelineNotFound(pipelineId));

            var turnedOn = ScheduleSwitchRules.ToTurnOn(pipeline, schedules);
            if (turnedOn.Count == 0)
                return Result.Ok();

            var written = await registry.UpdatePipelineAsync(pipelineId, new PipelineUpdate
            {
                Name = pipeline.Name, Scope = pipeline.Scope,
                Schedules =
                [
                    .. pipeline.Schedules.Select(row => new ScheduleDeclaration
                    {
                        Type = row.Type, ModeType = row.ModeType, Every = row.Every, MaxEvery = row.MaxEvery, Cron = row.Cron, TimeZone = row.TimeZone,
                        Window = row.Window, IsEnabled = row.IsEnabled || turnedOn.Any(item => item.Type == row.Type), Stage = row.Stage,
                    }),
                    .. turnedOn.Where(item => pipeline.Schedules.All(row => row.Type != item.Type)),
                ],
            }, cancellationToken);

            return written is Result<PipelineModel>.Failure failure ? Result.Fail(failure.Error) : Result.Ok();
        }

        public Task<Result> ChangeAsync(Guid pipelineId, WorkType type, Func<ScheduleDeclaration, ScheduleDeclaration> change,
            CancellationToken cancellationToken = default) => throw new NotSupportedException("No setup changes a schedule's cadence.");
    }

    /// <summary>Writes the mode into the fake registry and keeps every other column of the source.</summary>
    private sealed class FakeModes(FakeRegistrationBroker registry) : IContentSourceModeService
    {
        public async Task<Result> UpdateModelProcessingModeAsync(Guid contentSourceId, ModelProcessingModeType modelProcessingModeType,
            CancellationToken cancellationToken = default)
        {
            if (await registry.GetContentSourceAsync(contentSourceId, cancellationToken) is not Result<ContentSourceModel>.Success { Value: var source })
                return Result.Fail(RegistrationErrors.ContentSourceNotFound(contentSourceId));

            var publisher = Value(await registry.ListContentPublishersAsync(cancellationToken)).Single(item => item.Id == source.ContentPublisherId);
            var written = await registry.DeclareContentSourceAsync(new ContentSourceRegistration
            {
                Spec = new ContentSourceSpec
                {
                    Key = new ContentSourceKey(source.Key), ContentPublisherKey = new OrganizationKey(publisher.Key), Name = source.Name,
                    PlatformInstanceType = source.PlatformInstanceType, Url = source.Url, ReadMethod = source.ReadMethod,
                },
                IsPaused = source.Status == ContentSourceStatus.Paused,
                ModelProcessingModeType = modelProcessingModeType,
                RobotsPolicyType = source.RobotsPolicyType,
                RetentionClass = source.RetentionClass,
                CapabilityPolicy = source.CapabilityPolicy,
            }, cancellationToken);

            return written is Result<ContentSourceModel>.Failure failure ? Result.Fail(failure.Error) : Result.Ok();
        }
    }
}
