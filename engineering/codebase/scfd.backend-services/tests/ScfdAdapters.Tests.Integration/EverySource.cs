using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;
using WoD.Sdk.Beta.Be.Eca.SocialMedia.PostSources.Enums;

namespace ScfdAdapters.Tests.Integration;

/// <summary>Gives a test host every source's provisioners, for sources the instance does not register.</summary>
internal static class EverySource
{
    private static readonly OcharoRegisteredSources Ocharo = new(
        OcharoPostSourceRegistry.Current.PostPublishers.Select(publisher => publisher.Id).ToHashSet(StringComparer.Ordinal),
        Enum.GetValues<PostSourceType>().ToHashSet());

    private static readonly MarketplaceRegisteredSites Marketplace = new(
        MarketplaceProfiles.All.SelectMany(profile => profile.Searches).Select(search => search.Site.Key).ToHashSet(StringComparer.Ordinal));

    /// <summary>Replaces the Ocharo provisioner with one that sets up every publisher and channel type.</summary>
    /// <param name="services">The host's services.</param>
    internal static IServiceCollection UseEveryOcharoSource(this IServiceCollection services) =>
        services.Replace(ServiceDescriptor.Scoped(provider => new OcharoPostSourceProvisioner(provider.GetRequiredService<IRegistrationBroker>(),
            provider.GetRequiredService<IPostSourceDeclarations>(), provider.GetRequiredService<IDeliveryBroker>(),
            provider.GetService<IPostSourceCatalogRecords>(), Ocharo)));

    /// <summary>Replaces the marketplace provisioner with one that sets up every site the profiles declare.</summary>
    /// <param name="services">The host's services.</param>
    internal static IServiceCollection UseEveryMarketplaceSite(this IServiceCollection services) =>
        services.Replace(ServiceDescriptor.Scoped(provider => new MarketplaceProvisioner(provider.GetRequiredService<IRegistrationBroker>(),
            provider.GetRequiredService<IPostSourceDeclarations>(), provider.GetRequiredService<IDeliveryBroker>(),
            provider.GetService<IPostSourceCatalogRecords>(), Marketplace)));
}
