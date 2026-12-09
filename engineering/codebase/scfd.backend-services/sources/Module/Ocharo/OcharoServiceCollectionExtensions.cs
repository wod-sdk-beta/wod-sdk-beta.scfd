using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Readers;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Afisha;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

/// <summary>Composes private source parsers over the public SCFD engine.</summary>
public static class OcharoServiceCollectionExtensions
{
    /// <summary>Registers Afisha's website broker, the only Ocharo source the instance registers until it and OLX's website run cleanly
    /// for a week (<see cref="OcharoRegisteredSources"/>; another reader is registered again by adding its broker here and its publisher
    /// to that set), and the Ocharo delivery filters, <c>ocharo-fashion-v1</c> (rules) and
    /// <c>ocharo-relevance-v1</c> (rules plus the model's <c>type:event</c> and <c>domain:style-fashion</c> tags),
    /// the provisioner and the publisher catalog (<see cref="OcharoPostSourceCatalog"/>); registration performs no
    /// I/O. A host that composes another set registers an <see cref="OcharoRegisteredSources"/> singleton, as the host tests do; the deployed
    /// host registers none and gets <see cref="OcharoRegisteredSources.Current"/>.</summary>
    public static IServiceCollection AddOcharoEventPostSources(this IServiceCollection services)
    {
        services.AddScfdWebBroker<AfishaSourceAdapter, AfishaCaptureReader>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IDeliveryPostFilter, OcharoFashionFilter>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IDeliveryPostFilter, OcharoRelevanceFilter>());
        services.TryAddScoped(provider => new OcharoPostSourceProvisioner(provider.GetRequiredService<IRegistrationBroker>(),
            provider.GetRequiredService<IPostSourceDeclarations>(), provider.GetRequiredService<IDeliveryBroker>(),
            provider.GetService<IPostSourceCatalogRecords>(), provider.GetService<OcharoRegisteredSources>()));
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IPostSourceCatalog, OcharoPostSourceCatalog>());
        return services;
    }
}
