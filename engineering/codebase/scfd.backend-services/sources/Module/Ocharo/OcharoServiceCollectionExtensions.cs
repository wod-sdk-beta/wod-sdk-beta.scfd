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
    /// <summary>Registers Afisha's website broker, the Ocharo filters, the provisioner and the catalog.</summary>
    /// <remarks>Performs no I/O. Register an <see cref="OcharoRegisteredSources"/> singleton for another set.</remarks>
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
