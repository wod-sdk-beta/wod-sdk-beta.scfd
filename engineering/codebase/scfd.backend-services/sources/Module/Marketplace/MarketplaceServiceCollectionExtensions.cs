using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Readers;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Olx;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

/// <summary>Composes private marketplace sources over SCFD without subscribing them to the Ocharo event feed.</summary>
public static class MarketplaceServiceCollectionExtensions
{
    /// <summary>Registers OLX's website broker, the listing filter, the provisioner and the site catalog.</summary>
    /// <remarks>Register a <see cref="MarketplaceRegisteredSites"/> singleton to compose another set.</remarks>
    public static IServiceCollection AddScfdListingPostSources(this IServiceCollection services)
    {
        services.AddScfdWebBroker<OlxSourceAdapter, OlxCaptureReader>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IDeliveryPostFilter, MarketplaceListingFilter>());
        services.TryAddKeyedScoped<ICaptureProcessor, RentalTermsProcessor>(RentalTermsProcessor.ProcessorKey);
        services.AddOptions<RentalTermsOptions>();
        services.TryAddKeyedScoped<ICaptureProcessor, RentalTermsV2Processor>(RentalTermsDefinition.ProcessorKey);
        services.TryAddScoped(provider => new MarketplaceProvisioner(provider.GetRequiredService<IRegistrationBroker>(),
            provider.GetRequiredService<IPostSourceDeclarations>(), provider.GetRequiredService<IDeliveryBroker>(),
            provider.GetService<IPostSourceCatalogRecords>(), provider.GetService<MarketplaceRegisteredSites>()));
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IPostSourceCatalog, MarketplacePostSourceCatalog>());
        services.TryAddScoped<MarketplaceListingImporter>();
        return services;
    }
}
