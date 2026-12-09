using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;
using WoW.Two.Sdk.Beta.Be.SocialMedia.PostSources.Enums;

namespace ScfdAdapters.Tests.Integration;

/// <summary>Gives a test host the provisioners of every source, for the tests that exercise setup of a source the instance does not
/// register today: the instance registers Afisha's and OLX's websites only, and a test registers the reader it needs itself.</summary>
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
