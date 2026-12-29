using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Ocharo.Models;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha.Declarations;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;
using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace ScfdAdapters.Tests.Integration;

/// <summary>Gives a test host every source's provisioners, and a package and a reader for each source with none.</summary>
internal static class EverySource
{
    private static readonly OcharoRegisteredSources Ocharo = new(
        OcharoContentSourceRegistry.Current.ContentPublishers.Select(publisher => publisher.Id).ToHashSet(StringComparer.Ordinal),
        Enum.GetValues<PlatformInstanceType>().ToHashSet());

    private static readonly MarketplaceRegisteredSites Marketplace = new(
        MarketplaceProfiles.All.SelectMany(profile => profile.Searches).Select(search => search.Site.Key).ToHashSet(StringComparer.Ordinal));

    /// <summary>Replaces the Ocharo provisioner with one for every publisher and channel type; loads the packages.</summary>
    /// <remarks>The packages stand in for Afisha's too, so its real package leaves the host; its plan stays.</remarks>
    /// <param name="services">The host's services.</param>
    internal static IServiceCollection UseEveryOcharoSource(this IServiceCollection services)
    {
        services.Remove(services.Single(item => ReferenceEquals(item.ImplementationInstance, AfishaContentPackage.Declaration)));
        foreach (var (key, name, specs) in OcharoPackages())
            services.AddTestContentPackage(key, name, specs);

        return services.BindEveryGenericReader().Replace(ServiceDescriptor.Scoped(provider => new OcharoContentSourceProvisioner(provider.GetRequiredService<IRegistrationBroker>(),
            provider.GetRequiredService<EligibleContentSources>(), provider.GetRequiredService<IContentSourceModeService>(),
            provider.GetRequiredService<IPipelineScheduleService>(), provider.GetRequiredService<IDeliveryBroker>(),
            provider.GetServices<PipelinePlanDeclaration>(), provider.GetRequiredService<IValidator<OcharoSetupRequest>>(),
            provider.GetService<IContentSourceCatalogRecords>(), Ocharo)));
    }

    /// <summary>Replaces the marketplace provisioner with one for every site of the profiles; loads the packages.</summary>
    /// <remarks>OLX comes from its real package, which <c>AddScfdListingContentSources</c> loads.</remarks>
    /// <param name="services">The host's services.</param>
    internal static IServiceCollection UseEveryMarketplaceSite(this IServiceCollection services)
    {
        foreach (var (key, name, specs) in MarketplacePackages())
            services.AddTestContentPackage(key, name, specs);

        return services.BindEveryGenericReader().Replace(ServiceDescriptor.Scoped(provider => new MarketplaceProvisioner(provider.GetRequiredService<IRegistrationBroker>(),
            provider.GetRequiredService<EligibleContentSources>(), provider.GetRequiredService<IContentSourceModeService>(),
            provider.GetRequiredService<IPipelineScheduleService>(), provider.GetRequiredService<IDeliveryBroker>(),
            provider.GetServices<PipelinePlanDeclaration>(),
            provider.GetService<IContentSourceCatalogRecords>(), Marketplace)));
    }

    /// <summary>Builds one package per Ocharo publisher from the specs setup builds for its channels.</summary>
    private static IEnumerable<(string Key, string Name, IReadOnlyList<ContentSourceSpec> Specs)> OcharoPackages() =>
        OcharoContentSourceRegistry.Current.Routes(includeInstagram: true, Ocharo.ContentPublisherIds)
            .Select(route => (route.ContentPublisher, Spec: OcharoContentSourceProvisioner.SpecOf(route)))
            .Where(item => item.Spec is not null)
            .GroupBy(item => item.ContentPublisher.Id, StringComparer.Ordinal)
            .Select(publisher => (publisher.Key, publisher.First().ContentPublisher.Name,
                (IReadOnlyList<ContentSourceSpec>)[.. publisher.Select(item => item.Spec!).DistinctBy(spec => spec.Key)]));

    /// <summary>Builds one package per marketplace publisher from the specs setup builds for its sites, bar OLX.</summary>
    private static IEnumerable<(string Key, string Name, IReadOnlyList<ContentSourceSpec> Specs)> MarketplacePackages() =>
        MarketplaceProfiles.All.SelectMany(profile => profile.Searches).Select(search => search.Site).Distinct()
            .Where(site => site.Key != MarketplaceSite.Olx.Key)
            .GroupBy(site => site.Key, StringComparer.Ordinal)
            .Select(publisher => (publisher.Key, publisher.First().ContentPublisher,
                (IReadOnlyList<ContentSourceSpec>)[.. publisher.Select(MarketplaceProvisioner.SpecOf)]));
}
