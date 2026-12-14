using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.ScfdAdapters.Olx;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

/// <summary>Composes private marketplace sources over SCFD without subscribing them to the Ocharo event feed.</summary>
public static class MarketplaceServiceCollectionExtensions
{
    /// <summary>Registers OLX's website broker, listing filter, provisioner, site catalog and category entity.</summary>
    /// <remarks>Register a <see cref="MarketplaceRegisteredSites"/> singleton to compose another set.</remarks>
    public static IServiceCollection AddScfdListingContentSources(this IServiceCollection services)
    {
        services.AddScfdWebBroker<OlxSourceAdapter, OlxCaptureReader>();
        services.AddScfdContentSourceCategories<OlxExternalCategoryType>(new ContentSourceKey(OlxConstants.SourceKey));
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IDeliveryPostFilter, MarketplaceListingFilter>());
        services.TryAddKeyedScoped<ICaptureProcessor, RentalTermsProcessor>(RentalTermsProcessor.ProcessorKey);
        services.AddOptions<RentalTermsOptions>();
        services.TryAddKeyedScoped<ICaptureProcessor, RentalTermsV2Processor>(RentalTermsDefinition.ProcessorKey);
        services.TryAddScoped(provider => new MarketplaceProvisioner(provider.GetRequiredService<IRegistrationBroker>(),
            provider.GetRequiredService<IContentSourceDeclarations>(), provider.GetRequiredService<IDeliveryBroker>(),
            provider.GetService<IContentSourceCatalogRecords>(), provider.GetService<MarketplaceRegisteredSites>()));
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IContentSourceCatalog, MarketplaceContentSourceCatalog>());
        services.TryAddScoped<MarketplaceListingImporter>();
        return services;
    }
}
